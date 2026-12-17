using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;
using StockBridge.Services;
using StockBridge.ViewModels;

namespace StockBridge.Controllers;

/// <summary>
/// Đơn giao dịch phía doanh nghiệp: Mua ngay, đặt cọc vào tài khoản sàn (tải minh chứng),
/// nhà cung cấp cập nhật giao hàng và tải hóa đơn điện tử, đánh giá. Các bước duyệt do Admin thực hiện.
/// </summary>
public class OrdersController : BusinessControllerBase
{
    private readonly OrderService _orders;
    private readonly FileStorage _files;

    private readonly PaymentOptions _payment;

    public OrdersController(AppDbContext db, UserManager<ApplicationUser> users, OrderService orders, FileStorage files,
        Microsoft.Extensions.Options.IOptions<PaymentOptions> payment)
        : base(db, users)
    {
        _orders = orders;
        _files = files;
        _payment = payment.Value;
    }

    /// <param name="role">buy = đơn tôi mua; sell = đơn tôi bán</param>
    public async Task<IActionResult> Index(string role = "buy")
    {
        var c = await CurrentCompanyAsync();
        var q = Db.Orders.Include(o => o.Lot).ThenInclude(l => l!.Images).AsQueryable();
        q = role == "sell" ? q.Where(o => o.SellerCompanyId == c.Id) : q.Where(o => o.BuyerCompanyId == c.Id);
        ViewBag.Role = role;
        ViewBag.Company = c;
        return View(await q.OrderByDescending(o => o.CreatedAt).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> BuyNow(int lotId, int quantity)
    {
        var c = await CurrentCompanyAsync();
        if (RequireVerified(c) is { } r) return r;
        if (!c.CanBuy)
        {
            FlashError("Hãy bật vai trò \"Tìm nguồn hàng\" trong hồ sơ doanh nghiệp.");
            return RedirectToAction("Profile", "Company");
        }
        var lot = await Db.Lots.FirstOrDefaultAsync(l => l.Id == lotId);
        if (lot == null) return NotFound();
        try
        {
            var order = _orders.Create(lot, c, quantity, lot.UnitPrice, null, CurrentUserName);
            await Db.SaveChangesAsync();
            Flash("Đã tạo đơn. Vui lòng chuyển cọc vào tài khoản StockBridge (quét mã QR bên dưới) rồi tải minh chứng lên.");
            return RedirectToAction(nameof(Details), new { id = order.Id });
        }
        catch (InvalidOperationException ex)
        {
            FlashError(ex.Message);
            return RedirectToAction("Details", "Lots", new { id = lotId });
        }
    }

    public async Task<IActionResult> Details(int id)
    {
        var (order, isBuyer) = await LoadForParty(id);
        if (order == null) return NotFound();
        var c = await CurrentCompanyAsync();
        ViewBag.IsBuyer = isBuyer;
        ViewBag.MyReview = order.Reviews.FirstOrDefault(r => r.ReviewerCompanyId == c.Id);
        ViewBag.Payment = _payment;
        if (isBuyer && order.Status is OrderStatus.AwaitingDeposit or OrderStatus.DepositSubmitted)
        {
            var payload = VietQr.Payload(_payment.BankBin, _payment.AccountNo, order.DepositAmount, PaymentOptions.TransferContent(order.Code));
            ViewBag.QrPayload = payload;
            ViewBag.QrImage = VietQr.PngDataUri(payload);
        }
        return View(order);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadDeposit(DepositFormViewModel vm)
    {
        var (order, isBuyer) = await LoadForParty(vm.OrderId);
        if (order == null || !isBuyer) return NotFound();
        if (order.Status is not (OrderStatus.AwaitingDeposit or OrderStatus.DepositSubmitted))
            return RedirectToAction(nameof(Details), new { id = vm.OrderId });

        var error = FileStorage.Validate(vm.File);
        if (error != null || vm.Amount <= 0)
        {
            FlashError(error ?? "Nhập số tiền đã chuyển.");
            return RedirectToAction(nameof(Details), new { id = vm.OrderId });
        }

        Db.DepositProofs.Add(new DepositProof
        {
            OrderId = order.Id, Amount = vm.Amount, TransferDate = vm.TransferDate, Note = vm.Note,
            FilePath = await _files.SaveAsync(vm.File!, "deposits")
        });
        order.RejectReason = null;
        _orders.ChangeStatus(order, OrderStatus.DepositSubmitted, CurrentUserName,
            $"Bên mua tải minh chứng đã chuyển cọc {Format.Vnd(vm.Amount)} vào tài khoản sàn");
        await Db.SaveChangesAsync();
        Flash("Đã gửi minh chứng đặt cọc. StockBridge sẽ đối soát và duyệt cọc trong giờ làm việc.");
        return RedirectToAction(nameof(Details), new { id = vm.OrderId });
    }

    // ---------- Nhà cung cấp cập nhật giao hàng ----------

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkPreparing(int id, string? note)
        => await SellerStep(id, OrderStatus.DepositApproved, OrderStatus.Preparing,
            string.IsNullOrWhiteSpace(note) ? "Nhà cung cấp đang chuẩn bị hàng" : note.Trim(), "Đã cập nhật: đang chuẩn bị hàng.");

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkShipping(int id, string? note)
        => await SellerStep(id, OrderStatus.Preparing, OrderStatus.Shipping,
            string.IsNullOrWhiteSpace(note) ? "Nhà cung cấp đã bàn giao hàng cho đơn vị vận chuyển" : note.Trim(), "Đã cập nhật: đang giao hàng.");

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkDelivered(int id, string? note)
        => await SellerStep(id, OrderStatus.Shipping, OrderStatus.Delivered,
            string.IsNullOrWhiteSpace(note) ? "Nhà cung cấp xác nhận đã giao hàng cho bên mua" : note.Trim(),
            "Đã cập nhật: đã giao hàng. Bước tiếp theo: xuất hóa đơn điện tử cho bên mua và tải lên.");

    /// <summary>Sau khi giao hàng, nhà cung cấp xuất hóa đơn điện tử cho bên mua và tải lên để Admin duyệt.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadInvoice(InvoiceFormViewModel vm)
    {
        var (order, isBuyer) = await LoadForParty(vm.OrderId);
        if (order == null || isBuyer) return NotFound();
        if (order.Status is not (OrderStatus.Delivered or OrderStatus.InvoiceSubmitted))
        {
            FlashError("Chỉ tải hóa đơn sau khi đã giao hàng.");
            return RedirectToAction(nameof(Details), new { id = vm.OrderId });
        }
        var error = FileStorage.Validate(vm.File);
        if (string.IsNullOrWhiteSpace(vm.InvoiceNo)) error = "Nhập số hóa đơn.";
        if (error != null)
        {
            FlashError(error);
            return RedirectToAction(nameof(Details), new { id = vm.OrderId });
        }

        order.InvoiceNo = vm.InvoiceNo.Trim();
        order.InvoiceDate = vm.InvoiceDate;
        order.InvoicePath = await _files.SaveAsync(vm.File!, "invoices");
        order.RejectReason = null;
        _orders.ChangeStatus(order, OrderStatus.InvoiceSubmitted, CurrentUserName,
            $"Nhà cung cấp tải hóa đơn điện tử số {order.InvoiceNo} ngày {Format.Date(order.InvoiceDate)}");
        await Db.SaveChangesAsync();
        Flash("Đã gửi hóa đơn điện tử. StockBridge sẽ duyệt hóa đơn rồi hoàn cọc cho bạn.");
        return RedirectToAction(nameof(Details), new { id = vm.OrderId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, string? reason)
    {
        var (order, _) = await LoadForParty(id);
        if (order == null) return NotFound();
        if (order.Status is not (OrderStatus.AwaitingDeposit or OrderStatus.DepositSubmitted))
        {
            FlashError("Chỉ hủy được đơn khi cọc chưa được duyệt. Nếu có vấn đề, hãy gửi khiếu nại.");
            return RedirectToAction(nameof(Details), new { id });
        }
        var refundNote = order.Status == OrderStatus.DepositSubmitted ? " (sàn sẽ hoàn lại tiền cọc đã chuyển cho bên mua)" : "";
        await _orders.CancelAsync(order, CurrentUserName, (string.IsNullOrWhiteSpace(reason) ? "Hủy đơn" : reason) + refundNote);
        await Db.SaveChangesAsync();
        Flash("Đã hủy đơn và trả số lượng về lô hàng." + refundNote);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(int id, int rating, string? comment)
    {
        var (order, isBuyer) = await LoadForParty(id);
        if (order == null) return NotFound();
        var c = await CurrentCompanyAsync();
        if (order.Status != OrderStatus.Completed || order.Reviews.Any(r => r.ReviewerCompanyId == c.Id))
            return RedirectToAction(nameof(Details), new { id });

        Db.Reviews.Add(new Review
        {
            OrderId = order.Id, ReviewerCompanyId = c.Id,
            TargetCompanyId = isBuyer ? order.SellerCompanyId : order.BuyerCompanyId,
            Rating = Math.Clamp(rating, 1, 5), Comment = comment
        });
        await Db.SaveChangesAsync();
        Flash("Cảm ơn bạn đã đánh giá.");
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---------- helpers ----------

    private async Task<IActionResult> SellerStep(int id, OrderStatus from, OrderStatus to, string note, string message)
    {
        var (order, isBuyer) = await LoadForParty(id);
        if (order == null || isBuyer) return NotFound();
        if (order.Status != from)
        {
            FlashError("Trạng thái đơn đã thay đổi, vui lòng tải lại trang.");
            return RedirectToAction(nameof(Details), new { id });
        }
        _orders.ChangeStatus(order, to, CurrentUserName, note);
        await Db.SaveChangesAsync();
        Flash(message);
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<(Order? order, bool isBuyer)> LoadForParty(int id)
    {
        var c = await CurrentCompanyAsync();
        var order = await Db.Orders
            .Include(o => o.Lot).ThenInclude(l => l!.Images)
            .Include(o => o.BuyerCompany).Include(o => o.SellerCompany)
            .Include(o => o.History).Include(o => o.DepositProofs)
            .Include(o => o.Complaints).Include(o => o.Reviews)
            .AsSplitQuery()
            .FirstOrDefaultAsync(o => o.Id == id);
        if (order == null) return (null, false);
        if (order.BuyerCompanyId == c.Id) return (order, true);
        if (order.SellerCompanyId == c.Id) return (order, false);
        return (null, false);
    }
}
