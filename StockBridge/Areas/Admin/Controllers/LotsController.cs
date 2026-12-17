using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;

namespace StockBridge.Areas.Admin.Controllers;

/// <summary>Kiểm duyệt lô hàng trước khi công khai.</summary>
public class LotsController : AdminControllerBase
{
    public LotsController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index(string? status = "PendingReview", string? q = null)
    {
        // status = "all" để xem tất cả
        LotStatus? filter = Enum.TryParse<LotStatus>(status, out var parsed) ? parsed : null;
        var query = Db.Lots.Include(l => l.Company).Include(l => l.Category).Include(l => l.Images).AsQueryable();
        if (filter.HasValue) query = query.Where(l => l.Status == filter);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(l => l.Title.Contains(q) || l.Code.Contains(q));
        ViewBag.Status = filter;
        ViewBag.Q = q;
        ViewBag.Counts = await Db.Lots.GroupBy(l => l.Status).Select(g => new { g.Key, C = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.C);
        return View(await query.OrderBy(l => l.UpdatedAt).ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var lot = await Db.Lots.Include(l => l.Company).ThenInclude(c => c!.Documents)
            .Include(l => l.Category).Include(l => l.Images).Include(l => l.Documents)
            .FirstOrDefaultAsync(l => l.Id == id);
        return lot == null ? NotFound() : View(lot);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(int id, string decision, string? note)
    {
        var lot = await Db.Lots.Include(l => l.Company).FirstOrDefaultAsync(l => l.Id == id);
        if (lot == null) return NotFound();

        switch (decision)
        {
            case "approve":
                if (lot.Company!.Status != CompanyStatus.Verified)
                {
                    FlashError("Doanh nghiệp đăng lô chưa được xác minh.");
                    return RedirectToAction(nameof(Details), new { id });
                }
                lot.Status = LotStatus.Published;
                lot.PublishedAt ??= DateTime.Now;
                lot.ReviewNote = note;
                Flash($"Đã duyệt và công khai lô {lot.Code}.");
                break;
            case "reject":
            case "hide":
                if (string.IsNullOrWhiteSpace(note))
                {
                    FlashError("Vui lòng ghi lý do để bên bán biết cần sửa gì.");
                    return RedirectToAction(nameof(Details), new { id });
                }
                lot.Status = decision == "reject" ? LotStatus.Rejected : LotStatus.Hidden;
                lot.ReviewNote = note;
                Flash(decision == "reject" ? $"Đã từ chối lô {lot.Code}." : $"Đã ẩn lô {lot.Code}.");
                break;
            default:
                return BadRequest();
        }
        lot.UpdatedAt = DateTime.Now;
        await Db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}
