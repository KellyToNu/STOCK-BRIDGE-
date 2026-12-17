using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;
using StockBridge.Services;

namespace StockBridge.Areas.Admin.Controllers;

/// <summary>
/// Đối soát tiền cọc: duyệt minh chứng cọc của bên mua, duyệt hóa đơn điện tử của nhà cung cấp,
/// hoàn cọc cho nhà cung cấp sau khi trừ phí sàn 7%.
/// </summary>
public class SettlementController : AdminControllerBase
{
    private readonly OrderService _orders;
    private readonly FileStorage _files;

    public SettlementController(AppDbContext db, OrderService orders, FileStorage files) : base(db)
    {
        _orders = orders;
        _files = files;
    }

    private IQueryable<Order> Orders() => Db.Orders
        .Include(o => o.Lot).Include(o => o.BuyerCompany).Include(o => o.SellerCompany)
        .Include(o => o.DepositProofs).AsSplitQuery();

    // ---------------- Duyệt cọc ----------------
    public async Task<IActionResult> Deposits()
    {
        ViewBag.Recent = await Orders().Where(o => o.History.Any(h => h.Status == OrderStatus.DepositApproved))
            .OrderByDescending(o => o.History.Where(h => h.Status == OrderStatus.DepositApproved).Max(h => h.ChangedAt))
            .Take(10).ToListAsync();
        return View(await Orders().Where(o => o.Status == OrderStatus.DepositSubmitted).OrderBy(o => o.CreatedAt).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveDeposit(int id, string? returnUrl)
    {
        var o = await Db.Orders.FirstOrDefaultAsync(x => x.Id == id);
        if (o == null) return NotFound();
        if (o.Status != OrderStatus.DepositSubmitted) return Stale(returnUrl);
        o.RejectReason = null;
        _orders.ChangeStatus(o, OrderStatus.DepositApproved, Me,
            $"StockBridge đã nhận đủ cọc {Format.Vnd(o.DepositAmount)}. Thông tin hai bên được mở, nhà cung cấp chuẩn bị hàng.");
        await Db.SaveChangesAsync();
        Flash($"Đã duyệt cọc đơn {o.Code}.");
        return Back(returnUrl, nameof(Deposits));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectDeposit(int id, string? reason, string? returnUrl)
    {
        var o = await Db.Orders.FirstOrDefaultAsync(x => x.Id == id);
        if (o == null) return NotFound();
        if (o.Status != OrderStatus.DepositSubmitted) return Stale(returnUrl);
        o.RejectReason = string.IsNullOrWhiteSpace(reason) ? "Chưa nhận được tiền cọc hoặc minh chứng chưa hợp lệ" : reason.Trim();
        _orders.ChangeStatus(o, OrderStatus.AwaitingDeposit, Me, "Từ chối minh chứng cọc: " + o.RejectReason);
        await Db.SaveChangesAsync();
        Flash($"Đã trả đơn {o.Code} về bước chờ đặt cọc.");
        return Back(returnUrl, nameof(Deposits));
    }

    // ---------------- Duyệt hóa đơn ----------------
    public async Task<IActionResult> Invoices()
        => View(await Orders().Where(o => o.Status == OrderStatus.InvoiceSubmitted).OrderBy(o => o.CreatedAt).ToListAsync());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveInvoice(int id, string? returnUrl)
    {
        var o = await Db.Orders.FirstOrDefaultAsync(x => x.Id == id);
        if (o == null) return NotFound();
        if (o.Status != OrderStatus.InvoiceSubmitted) return Stale(returnUrl);
        o.RejectReason = null;
        _orders.ChangeStatus(o, OrderStatus.InvoiceApproved, Me, $"Hóa đơn {o.InvoiceNo} hợp lệ. Chờ hoàn cọc cho nhà cung cấp.");
        await Db.SaveChangesAsync();
        Flash($"Đã duyệt hóa đơn đơn {o.Code}. Bước tiếp theo: hoàn cọc cho nhà cung cấp.");
        return Back(returnUrl, nameof(Invoices));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectInvoice(int id, string? reason, string? returnUrl)
    {
        var o = await Db.Orders.FirstOrDefaultAsync(x => x.Id == id);
        if (o == null) return NotFound();
        if (o.Status != OrderStatus.InvoiceSubmitted) return Stale(returnUrl);
        o.RejectReason = string.IsNullOrWhiteSpace(reason) ? "Hóa đơn chưa hợp lệ, vui lòng xuất lại" : reason.Trim();
        _orders.ChangeStatus(o, OrderStatus.Delivered, Me, "Từ chối hóa đơn: " + o.RejectReason);
        await Db.SaveChangesAsync();
        Flash($"Đã yêu cầu nhà cung cấp tải lại hóa đơn cho đơn {o.Code}.");
        return Back(returnUrl, nameof(Invoices));
    }

    // ---------------- Hoàn cọc cho nhà cung cấp ----------------
    public async Task<IActionResult> Payouts()
    {
        ViewBag.Done = await Orders().Where(o => o.Status == OrderStatus.Completed && o.PayoutAt != null)
            .OrderByDescending(o => o.PayoutAt).Take(15).ToListAsync();
        return View(await Orders().Where(o => o.Status == OrderStatus.InvoiceApproved).OrderBy(o => o.CreatedAt).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Payout(int id, string? reference, IFormFile? file, string? returnUrl)
    {
        var o = await Db.Orders.Include(x => x.SellerCompany).FirstOrDefaultAsync(x => x.Id == id);
        if (o == null) return NotFound();
        if (o.Status != OrderStatus.InvoiceApproved) return Stale(returnUrl);
        if (FileStorage.Validate(file) is { } err)
        {
            FlashError("Minh chứng hoàn cọc: " + err);
            return Back(returnUrl, nameof(Payouts));
        }
        o.PayoutProofPath = await _files.SaveAsync(file!, "payouts");
        o.PayoutReference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
        o.PayoutAt = DateTime.Now;
        _orders.ChangeStatus(o, OrderStatus.Completed, Me,
            $"Đã hoàn cọc {Format.Vnd(o.PayoutAmount)} cho nhà cung cấp (cọc {Format.Vnd(o.DepositAmount)} − phí sàn 7% {Format.Vnd(o.PlatformFee)}). Giao dịch hoàn tất.");
        await Db.SaveChangesAsync();
        Flash($"Đã hoàn cọc đơn {o.Code}. Giao dịch hoàn tất.");
        return Back(returnUrl, nameof(Payouts));
    }

    private IActionResult Stale(string? returnUrl)
    {
        FlashError("Trạng thái đơn đã thay đổi, vui lòng tải lại trang.");
        return Back(returnUrl, nameof(Deposits));
    }

    private IActionResult Back(string? returnUrl, string action) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(action);
}
