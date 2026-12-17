using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;
using StockBridge.Services;

namespace StockBridge.Controllers;

/// <summary>Chat giữa người mua và nhà cung cấp về một lô hàng (cập nhật bằng polling 5 giây).</summary>
public class ChatController : BusinessControllerBase
{
    public ChatController(AppDbContext db, UserManager<ApplicationUser> users) : base(db, users) { }

    public record ThreadView(int Id, string Partner, string LotTitle, string LotImage, int LotId, string LastText, DateTime LastAt, bool Unread, bool Revealed, bool IAmBuyer);

    public async Task<IActionResult> Index(int? id)
    {
        var c = await CurrentCompanyAsync();
        var threads = await LoadThreadsAsync(c);
        ViewBag.Threads = threads;
        ViewBag.Active = id.HasValue ? threads.FirstOrDefault(t => t.Id == id) : null;
        if (id.HasValue && ViewBag.Active == null) return NotFound();
        return View();
    }

    /// <summary>Mở (hoặc tạo) cuộc trò chuyện về lô <paramref name="lotId"/>. Nhà cung cấp truyền thêm buyerId.</summary>
    public async Task<IActionResult> Start(int lotId, int? buyerId)
    {
        var c = await CurrentCompanyAsync();
        var lot = await Db.Lots.FirstOrDefaultAsync(l => l.Id == lotId);
        if (lot == null) return NotFound();

        int buyer;
        if (lot.CompanyId == c.Id)
        {
            // Nhà cung cấp chỉ chat với doanh nghiệp đã có RFQ / đơn / tin nhắn về lô này
            if (buyerId == null) return RedirectToAction(nameof(Index));
            buyer = buyerId.Value;
            var related = await Db.Orders.AnyAsync(o => o.LotId == lotId && o.BuyerCompanyId == buyer)
                       || await Db.Rfqs.AnyAsync(r => r.LotId == lotId && r.BuyerCompanyId == buyer)
                       || await Db.ChatThreads.AnyAsync(t => t.LotId == lotId && t.BuyerCompanyId == buyer);
            if (!related) return NotFound();
        }
        else
        {
            if (RequireVerified(c) is { } r) return r;
            buyer = c.Id;
            var hasOrder = await Db.Orders.AnyAsync(o => o.LotId == lotId && o.BuyerCompanyId == c.Id);
            if (lot.Status != LotStatus.Published && !hasOrder && !await Db.ChatThreads.AnyAsync(t => t.LotId == lotId && t.BuyerCompanyId == c.Id))
            {
                FlashError("Lô hàng không còn mở bán.");
                return RedirectToAction("Details", "Lots", new { id = lotId });
            }
        }

        var thread = await Db.ChatThreads.FirstOrDefaultAsync(t => t.LotId == lotId && t.BuyerCompanyId == buyer);
        if (thread == null)
        {
            thread = new ChatThread { LotId = lotId, BuyerCompanyId = buyer, SellerCompanyId = lot.CompanyId, LastMessageAt = DateTime.Now };
            Db.ChatThreads.Add(thread);
            await Db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Index), new { id = thread.Id });
    }

    /// <summary>Tin nhắn mới hơn <paramref name="after"/>; đồng thời đánh dấu đã đọc.</summary>
    [HttpGet]
    public async Task<IActionResult> Messages(int id, int after = 0)
    {
        var c = await CurrentCompanyAsync();
        var t = await Db.ChatThreads.FirstOrDefaultAsync(x => x.Id == id && (x.BuyerCompanyId == c.Id || x.SellerCompanyId == c.Id));
        if (t == null) return NotFound();
        var list = await Db.ChatMessages.Where(m => m.ThreadId == id && m.Id > after).OrderBy(m => m.Id).Take(200).ToListAsync();
        if (t.BuyerCompanyId == c.Id) t.BuyerReadAt = DateTime.Now; else t.SellerReadAt = DateTime.Now;
        await Db.SaveChangesAsync();
        return Json(new
        {
            revealed = await RevealedAsync(t),
            messages = list.Select(m => new { m.Id, mine = m.SenderCompanyId == c.Id, m.Body, m.Masked, at = Format.Stamp(m.CreatedAt) })
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(int id, string? body)
    {
        var c = await CurrentCompanyAsync();
        var t = await Db.ChatThreads.FirstOrDefaultAsync(x => x.Id == id && (x.BuyerCompanyId == c.Id || x.SellerCompanyId == c.Id));
        if (t == null) return NotFound();
        body = body?.Trim();
        if (string.IsNullOrEmpty(body)) return BadRequest(new { error = "Tin nhắn trống." });
        if (body.Length > 2000) body = body[..2000];

        var masked = false;
        if (!await RevealedAsync(t)) (body, masked) = ChatRules.Mask(body);
        var m = new ChatMessage { ThreadId = t.Id, SenderCompanyId = c.Id, Body = body, Masked = masked };
        Db.ChatMessages.Add(m);
        t.LastMessageAt = m.CreatedAt;
        if (t.BuyerCompanyId == c.Id) t.BuyerReadAt = m.CreatedAt; else t.SellerReadAt = m.CreatedAt;
        await Db.SaveChangesAsync();
        return Json(new
        {
            message = new { m.Id, mine = true, m.Body, m.Masked, at = Format.Stamp(m.CreatedAt) },
            warning = masked ? "Thông tin liên hệ (SĐT, email, Zalo...) đã được ẩn vì cọc chưa được duyệt. Hãy trao đổi qua StockBridge để được bảo vệ." : null
        });
    }

    /// <summary>Số cuộc trò chuyện có tin nhắn chưa đọc (hiện ở header).</summary>
    [HttpGet]
    public async Task<IActionResult> Unread()
    {
        var c = await CurrentCompanyAsync();
        var n = await Db.ChatThreads.CountAsync(t =>
            (t.BuyerCompanyId == c.Id && t.Messages.Any(m => m.SenderCompanyId != c.Id && m.CreatedAt > t.BuyerReadAt)) ||
            (t.SellerCompanyId == c.Id && t.Messages.Any(m => m.SenderCompanyId != c.Id && m.CreatedAt > t.SellerReadAt)));
        return Json(new { count = n });
    }

    private Task<bool> RevealedAsync(ChatThread t) =>
        Db.Orders.AnyAsync(o => o.LotId == t.LotId && o.BuyerCompanyId == t.BuyerCompanyId
            && o.Status != OrderStatus.AwaitingDeposit && o.Status != OrderStatus.DepositSubmitted && o.Status != OrderStatus.Cancelled);

    private async Task<List<ThreadView>> LoadThreadsAsync(Company c)
    {
        var threads = await Db.ChatThreads
            .Include(t => t.Lot).ThenInclude(l => l!.Images)
            .Include(t => t.BuyerCompany).Include(t => t.SellerCompany)
            .Where(t => t.BuyerCompanyId == c.Id || t.SellerCompanyId == c.Id)
            .OrderByDescending(t => t.LastMessageAt).AsSplitQuery().ToListAsync();
        var ids = threads.Select(t => t.Id).ToList();
        var last = (await Db.ChatMessages.Where(m => ids.Contains(m.ThreadId))
                .GroupBy(m => m.ThreadId).Select(g => g.OrderByDescending(m => m.Id).First()).ToListAsync())
            .ToDictionary(m => m.ThreadId);
        var revealedPairs = (await Db.Orders
                .Where(o => o.Status != OrderStatus.AwaitingDeposit && o.Status != OrderStatus.DepositSubmitted && o.Status != OrderStatus.Cancelled
                    && (o.BuyerCompanyId == c.Id || o.SellerCompanyId == c.Id))
                .Select(o => new { o.LotId, o.BuyerCompanyId }).ToListAsync())
            .Select(x => (x.LotId, x.BuyerCompanyId)).ToHashSet();

        return threads.Select(t =>
        {
            var iAmBuyer = t.BuyerCompanyId == c.Id;
            var revealed = revealedPairs.Contains((t.LotId, t.BuyerCompanyId));
            last.TryGetValue(t.Id, out var m);
            var readAt = iAmBuyer ? t.BuyerReadAt : t.SellerReadAt;
            return new ThreadView(t.Id,
                iAmBuyer ? ChatRules.SellerName(t.SellerCompany!, revealed) : ChatRules.BuyerName(t.BuyerCompany!, revealed),
                t.Lot!.Title, t.Lot.CoverImage, t.LotId,
                m == null ? "Chưa có tin nhắn" : (m.SenderCompanyId == c.Id ? "Bạn: " : "") + m.Body,
                m?.CreatedAt ?? t.CreatedAt,
                m != null && m.SenderCompanyId != c.Id && m.CreatedAt > readAt,
                revealed, iAmBuyer);
        }).ToList();
    }
}
