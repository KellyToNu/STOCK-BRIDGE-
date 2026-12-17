using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;

namespace StockBridge.Services;

/// <summary>Một thông báo hiển thị ở chuông trên header.</summary>
public record NotificationItem(string Icon, string Tone, string Text, DateTime At, string Url);

/// <summary>
/// Thông báo được suy ra từ dữ liệu sẵn có (RFQ, báo giá, lịch sử trạng thái đơn, đánh giá, khiếu nại, duyệt lô...),
/// không cần bảng riêng. Trạng thái "đã xem" lưu trong cookie <see cref="SeenCookie"/>.
/// </summary>
public class NotificationService
{
    public const string SeenCookie = "sb_notif_seen";
    public const int WindowDays = 90;

    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;

    public NotificationService(AppDbContext db, UserManager<ApplicationUser> users)
    {
        _db = db;
        _users = users;
    }

    /// <summary>Thời điểm người dùng mở chuông lần cuối (giờ máy chủ), đọc từ cookie.</summary>
    public static DateTime LastSeen(HttpRequest req) =>
        long.TryParse(req.Cookies[SeenCookie], out var ticks) && ticks > 0 && ticks < DateTime.MaxValue.Ticks
            ? new DateTime(ticks) : DateTime.MinValue;

    public async Task<List<NotificationItem>> GetAsync(ClaimsPrincipal user, int take = 20)
    {
        if (user.Identity?.IsAuthenticated != true) return new();
        var since = DateTime.Now.AddDays(-WindowDays);
        var items = new List<NotificationItem>();

        if (user.IsInRole(AppRoles.Admin))
        {
            await AddAdminAsync(items, since);
        }
        else
        {
            var userId = _users.GetUserId(user);
            var company = await _db.Users.Where(u => u.Id == userId).Select(u => u.Company).FirstOrDefaultAsync();
            if (company == null) return new();
            await AddSellerAsync(items, company, since);
            await AddBuyerAsync(items, company, since);
            AddCompany(items, company, since);
        }

        return items.Where(i => i.At >= since)
            .OrderByDescending(i => i.At).Take(take).ToList();
    }

    public async Task<int> UnreadCountAsync(ClaimsPrincipal user, DateTime lastSeen) =>
        (await GetAsync(user)).Count(i => i.At > lastSeen);

    // ---------------- Bên bán ----------------
    private async Task AddSellerAsync(List<NotificationItem> items, Company c, DateTime since)
    {
        // RFQ mới và trả giá của bên mua trên lô của tôi
        var rfqs = await _db.Rfqs.Include(r => r.Lot).Include(r => r.BuyerCompany).Include(r => r.Offers)
            .Where(r => r.Lot!.CompanyId == c.Id && (r.CreatedAt >= since || r.Offers.Any(o => o.CreatedAt >= since)))
            .ToListAsync();
        foreach (var r in rfqs)
        {
            var url = $"/Rfqs/Details/{r.Id}";
            var buyer = r.BuyerCompany?.AnonCode ?? "Bên mua";
            items.Add(new("bi-chat-square-quote", "primary",
                $"{buyer} gửi yêu cầu báo giá {Format.Num(r.Quantity)} {r.Lot!.Unit} cho lô “{r.Lot.Title}”", r.CreatedAt, url));
            foreach (var o in r.Offers.Where(o => o.By == OfferBy.Buyer && o.CreatedAt > r.CreatedAt.AddMinutes(1)))
                items.Add(new("bi-arrow-left-right", "info",
                    $"{buyer} trả giá {Format.Vnd(o.UnitPrice)}/{r.Lot.Unit} cho RFQ lô “{r.Lot.Title}”", o.CreatedAt, url));
        }

        // Diễn biến đơn bán
        var history = await _db.OrderStatusHistories.Include(h => h.Order).ThenInclude(o => o!.Lot)
            .Where(h => h.Order!.SellerCompanyId == c.Id && h.ChangedAt >= since)
            .OrderBy(h => h.ChangedAt).ToListAsync();
        foreach (var g in history.GroupBy(h => h.OrderId))
        {
            var first = true;
            foreach (var h in g)
            {
                var o = h.Order!;
                var url = $"/Orders/Details/{o.Id}";
                var lot = o.Lot?.Title ?? "lô hàng";
                switch (h.Status)
                {
                    case OrderStatus.AwaitingDeposit when first && o.CreatedAt >= since && h.ChangedAt <= o.CreatedAt.AddMinutes(1):
                        items.Add(new("bi-bag-plus", "success",
                            $"Đơn mới {o.Code}: {Format.Num(o.Quantity)} {o.Lot?.Unit} “{lot}”, trị giá {Format.Vnd(o.Total)}", h.ChangedAt, url));
                        break;
                    case OrderStatus.DepositSubmitted:
                        items.Add(new("bi-cash-coin", "info",
                            $"Đơn {o.Code}: bên mua đã gửi minh chứng cọc {Format.Vnd(o.DepositAmount)}, StockBridge đang duyệt", h.ChangedAt, url));
                        break;
                    case OrderStatus.DepositApproved:
                        items.Add(new("bi-box-seam", "success",
                            $"Cọc đơn {o.Code} đã được duyệt. Hãy chuẩn bị hàng và cập nhật trạng thái giao", h.ChangedAt, url));
                        break;
                    case OrderStatus.Delivered when h.Note != null && h.Note.StartsWith("Từ chối hóa đơn"):
                        items.Add(new("bi-file-earmark-x", "danger", $"Hóa đơn đơn {o.Code} bị từ chối: {h.Note[(h.Note.IndexOf(':') + 1)..].Trim()}. Vui lòng tải lại", h.ChangedAt, url));
                        break;
                    case OrderStatus.Delivered:
                        items.Add(new("bi-file-earmark-arrow-up", "warning", $"Đơn {o.Code} đã giao xong. Hãy xuất hóa đơn điện tử cho bên mua và tải lên", h.ChangedAt, url));
                        break;
                    case OrderStatus.InvoiceApproved:
                        items.Add(new("bi-file-earmark-check", "success", $"Hóa đơn đơn {o.Code} đã được duyệt, StockBridge đang hoàn cọc cho bạn", h.ChangedAt, url));
                        break;
                    case OrderStatus.Completed:
                        items.Add(new("bi-bank", "success",
                            $"Đã hoàn cọc {Format.Vnd(o.PayoutAmount)} cho đơn {o.Code} (đã trừ phí sàn 7%). Giao dịch hoàn tất", h.ChangedAt, url));
                        break;
                    case OrderStatus.Disputed:
                        items.Add(new("bi-flag", "danger",
                            $"Đơn {o.Code} có khiếu nại mới từ bên mua", h.ChangedAt, url));
                        break;
                    case OrderStatus.Cancelled:
                        items.Add(new("bi-x-circle", "secondary", $"Đơn {o.Code} đã bị hủy", h.ChangedAt, url));
                        break;
                }
                first = false;
            }
        }

        // Duyệt lô
        var lots = await _db.Lots.Where(l => l.CompanyId == c.Id &&
                ((l.PublishedAt != null && l.PublishedAt >= since) || (l.Status == LotStatus.Rejected && l.UpdatedAt >= since)))
            .ToListAsync();
        foreach (var l in lots)
        {
            if (l.Status == LotStatus.Rejected)
                items.Add(new("bi-x-octagon", "danger",
                    $"Lô “{l.Title}” bị từ chối{(string.IsNullOrEmpty(l.ReviewNote) ? "" : ": " + l.ReviewNote)}", l.UpdatedAt, "/MyLots"));
            else if (l.PublishedAt.HasValue)
                items.Add(new("bi-patch-check", "success", $"Lô “{l.Title}” đã được duyệt và công khai", l.PublishedAt.Value, $"/Lots/Details/{l.Id}"));
        }
    }

    // ---------------- Bên mua ----------------
    private async Task AddBuyerAsync(List<NotificationItem> items, Company c, DateTime since)
    {
        var rfqs = await _db.Rfqs.Include(r => r.Lot).Include(r => r.Offers)
            .Where(r => r.BuyerCompanyId == c.Id && (r.CreatedAt >= since || r.Offers.Any(o => o.CreatedAt >= since)))
            .ToListAsync();
        foreach (var r in rfqs)
        {
            var url = $"/Rfqs/Details/{r.Id}";
            var lot = r.Lot?.Title ?? "lô hàng";
            foreach (var o in r.Offers.Where(o => o.By == OfferBy.Seller))
                items.Add(new("bi-chat-left-dots", "primary",
                    $"Bên bán báo giá {Format.Vnd(o.UnitPrice)}/{r.Lot?.Unit} cho RFQ lô “{lot}”", o.CreatedAt, url));
            var last = r.Offers.Select(o => o.CreatedAt).DefaultIfEmpty(r.CreatedAt).Max();
            if (r.Status == RfqStatus.Accepted)
                items.Add(new("bi-hand-thumbs-up", "success", $"RFQ lô “{lot}” đã được chốt, đơn giao dịch đã tạo", last.AddMinutes(1), url));
            else if (r.Status == RfqStatus.Rejected)
                items.Add(new("bi-hand-thumbs-down", "secondary", $"Bên bán từ chối RFQ lô “{lot}”", last.AddMinutes(1), url));
        }

        var history = await _db.OrderStatusHistories.Include(h => h.Order).ThenInclude(o => o!.Lot)
            .Where(h => h.Order!.BuyerCompanyId == c.Id && h.ChangedAt >= since)
            .OrderBy(h => h.ChangedAt).ToListAsync();
        foreach (var g in history.GroupBy(h => h.OrderId))
        {
            var first = true;
            foreach (var h in g)
            {
                var o = h.Order!;
                var url = $"/Orders/Details/{o.Id}";
                switch (h.Status)
                {
                    case OrderStatus.AwaitingDeposit when first:
                        items.Add(new("bi-receipt", "primary",
                            $"Đã tạo đơn {o.Code}. Hãy chuyển cọc {Format.Vnd(o.DepositAmount)} vào tài khoản Techcombank của sàn", h.ChangedAt, url));
                        break;
                    case OrderStatus.AwaitingDeposit:
                        items.Add(new("bi-exclamation-triangle", "danger",
                            $"Minh chứng cọc đơn {o.Code} bị từ chối{(o.RejectReason != null ? ": " + o.RejectReason : "")}. Vui lòng gửi lại", h.ChangedAt, url));
                        break;
                    case OrderStatus.DepositApproved:
                        items.Add(new("bi-unlock", "success",
                            $"Cọc đơn {o.Code} đã được duyệt, thông tin hai bên đã được mở", h.ChangedAt, url));
                        break;
                    case OrderStatus.Preparing:
                        items.Add(new("bi-box-seam", "info", $"Đơn {o.Code}: nhà cung cấp đang chuẩn bị hàng", h.ChangedAt, url));
                        break;
                    case OrderStatus.Shipping:
                        items.Add(new("bi-truck", "info", $"Đơn {o.Code} đang được giao", h.ChangedAt, url));
                        break;
                    case OrderStatus.Delivered when h.Note == null || !h.Note.StartsWith("Từ chối"):
                        items.Add(new("bi-house-check", "primary", $"Đơn {o.Code}: nhà cung cấp báo đã giao hàng", h.ChangedAt, url));
                        break;
                    case OrderStatus.InvoiceSubmitted:
                        items.Add(new("bi-file-earmark-text", "primary", $"Nhà cung cấp đã xuất hóa đơn điện tử cho đơn {o.Code}", h.ChangedAt, url));
                        break;
                    case OrderStatus.Completed:
                        items.Add(new("bi-star", "warning", $"Đơn {o.Code} đã hoàn tất. Hãy đánh giá đối tác", h.ChangedAt, url));
                        break;
                    case OrderStatus.Cancelled:
                        items.Add(new("bi-x-circle", "secondary", $"Đơn {o.Code} đã bị hủy", h.ChangedAt, url));
                        break;
                }
                first = false;
            }
        }

        // Đánh giá nhận được (dù là bên mua hay bên bán)
        var reviews = await _db.Reviews.Include(r => r.Order).Include(r => r.ReviewerCompany)
            .Where(r => r.TargetCompanyId == c.Id && r.CreatedAt >= since).ToListAsync();
        foreach (var r in reviews)
            items.Add(new("bi-star-fill", "warning",
                $"{r.ReviewerCompany?.AnonCode ?? "Đối tác"} đánh giá bạn {r.Rating}★ cho đơn {r.Order?.Code}", r.CreatedAt, $"/Orders/Details/{r.OrderId}"));
    }

    private static void AddCompany(List<NotificationItem> items, Company c, DateTime since)
    {
        if (c.Status == CompanyStatus.Verified && c.VerifiedAt >= since)
            items.Add(new("bi-shield-check", "success", "Doanh nghiệp của bạn đã được xác minh", c.VerifiedAt.Value, "/Company/Profile"));
    }

    // ---------------- Quản trị viên ----------------
    private async Task AddAdminAsync(List<NotificationItem> items, DateTime since)
    {
        foreach (var (status, icon, text, url) in new[]
        {
            (OrderStatus.DepositSubmitted, "bi-cash-coin", "minh chứng cọc chờ duyệt", "/Admin/Settlement/Deposits"),
            (OrderStatus.InvoiceSubmitted, "bi-file-earmark-text", "hóa đơn điện tử chờ duyệt", "/Admin/Settlement/Invoices"),
            (OrderStatus.InvoiceApproved, "bi-arrow-return-right", "đơn chờ hoàn cọc cho nhà cung cấp", "/Admin/Settlement/Payouts")
        })
        {
            var waiting = await _db.Orders.Where(o => o.Status == status)
                .Select(o => new { o.Code, At = o.History.Where(h => h.Status == status).Max(h => (DateTime?)h.ChangedAt) ?? o.CreatedAt })
                .ToListAsync();
            if (waiting.Count > 0)
                items.Add(new(icon, "warning", $"{waiting.Count} {text}: {string.Join(", ", waiting.Select(w => w.Code).Take(3))}{(waiting.Count > 3 ? "…" : "")}",
                    Clamp(waiting.Max(w => w.At), since), url));
        }

        var pendingLots = await _db.Lots.Where(l => l.Status == LotStatus.PendingReview)
            .Select(l => l.UpdatedAt).ToListAsync();
        if (pendingLots.Count > 0)
            items.Add(new("bi-box-seam", "warning", $"{pendingLots.Count} lô hàng đang chờ duyệt",
                Clamp(pendingLots.Max(), since), "/Admin/Lots?status=PendingReview"));

        var pendingCompanies = await _db.Companies.Where(c => c.Status == CompanyStatus.Pending)
            .Select(c => c.CreatedAt).ToListAsync();
        if (pendingCompanies.Count > 0)
            items.Add(new("bi-building-exclamation", "warning", $"{pendingCompanies.Count} doanh nghiệp đang chờ xác minh",
                Clamp(pendingCompanies.Max(), since), "/Admin/Companies?status=Pending"));

        var complaints = await _db.Complaints.Include(x => x.Order).Where(x => x.Status == ComplaintStatus.Open)
            .OrderByDescending(x => x.CreatedAt).ToListAsync();
        if (complaints.Count > 0)
            items.Add(new("bi-flag", "danger", $"{complaints.Count} khiếu nại đang chờ xử lý",
                Clamp(complaints[0].CreatedAt, since), "/Admin/Complaints"));
        foreach (var x in complaints.Where(x => x.CreatedAt >= since).Take(5))
            items.Add(new("bi-flag-fill", "danger", $"Khiếu nại đơn {x.Order?.Code}: {x.Reason}", x.CreatedAt, $"/Admin/Complaints/Details/{x.Id}"));

        var orders = await _db.Orders.Where(o => o.CreatedAt >= since).OrderByDescending(o => o.CreatedAt).Take(8)
            .Select(o => new { o.Id, o.Code, o.Total, o.CreatedAt }).ToListAsync();
        foreach (var o in orders)
            items.Add(new("bi-bag-check", "primary", $"Giao dịch mới {o.Code} trị giá {Format.Vnd(o.Total)}", o.CreatedAt, $"/Admin/Orders/Details/{o.Id}"));
    }

    /// <summary>Việc tồn đọng cũ vẫn phải hiện: đưa mốc thời gian vào trong khung xem.</summary>
    private static DateTime Clamp(DateTime at, DateTime since) => at < since ? since.AddMinutes(1) : at;
}
