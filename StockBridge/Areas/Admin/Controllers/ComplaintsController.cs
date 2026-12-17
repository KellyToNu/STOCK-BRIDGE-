using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;
using StockBridge.Services;

namespace StockBridge.Areas.Admin.Controllers;

/// <summary>Tiếp nhận và kết luận khiếu nại dựa trên lịch sử giao dịch đã lưu.</summary>
public class ComplaintsController : AdminControllerBase
{
    private readonly OrderService _orders;
    public ComplaintsController(AppDbContext db, OrderService orders) : base(db) => _orders = orders;

    public async Task<IActionResult> Index(string? status = "Open")
    {
        ComplaintStatus? filter = Enum.TryParse<ComplaintStatus>(status, out var parsed) ? parsed : null;
        var q = Db.Complaints.Include(c => c.Company).Include(c => c.Order).ThenInclude(o => o!.Lot).AsQueryable();
        if (filter.HasValue) q = q.Where(c => c.Status == filter);
        ViewBag.Status = filter;
        return View(await q.OrderByDescending(c => c.CreatedAt).ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var c = await Db.Complaints.Include(x => x.Company)
            .Include(x => x.Order).ThenInclude(o => o!.Lot)
            .Include(x => x.Order).ThenInclude(o => o!.BuyerCompany)
            .Include(x => x.Order).ThenInclude(o => o!.SellerCompany)
            .Include(x => x.Order).ThenInclude(o => o!.History)
            .Include(x => x.Order).ThenInclude(o => o!.DepositProofs)
            .AsSplitQuery().FirstOrDefaultAsync(x => x.Id == id);
        return c == null ? NotFound() : View(c);
    }

    /// <param name="outcome">resume = tiếp tục quy trình từ bước trước khi khiếu nại; cancel = hủy đơn; keep = giữ nguyên trạng thái đơn</param>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Resolve(int id, ComplaintStatus status, string adminNote, string outcome = "keep")
    {
        var c = await Db.Complaints.Include(x => x.Order).ThenInclude(o => o!.Lot)
            .Include(x => x.Order).ThenInclude(o => o!.History).FirstOrDefaultAsync(x => x.Id == id);
        if (c == null) return NotFound();
        if (string.IsNullOrWhiteSpace(adminNote))
        {
            FlashError("Vui lòng ghi kết luận xử lý.");
            return RedirectToAction(nameof(Details), new { id });
        }

        c.Status = status;
        c.AdminNote = adminNote;
        c.ResolvedAt = DateTime.Now;
        var order = c.Order!;
        if (outcome == "resume" && order.Status == OrderStatus.Disputed)
            _orders.ChangeStatus(order, OrderService.StatusBeforeDispute(order), Me, "Admin kết luận khiếu nại, tiếp tục giao dịch: " + adminNote);
        else if (outcome == "cancel" && order.Status != OrderStatus.Cancelled)
            await _orders.CancelAsync(order, Me, "Admin hủy đơn sau khiếu nại: " + adminNote);

        await Db.SaveChangesAsync();
        Flash("Đã cập nhật kết quả khiếu nại.");
        return RedirectToAction(nameof(Index));
    }
}
