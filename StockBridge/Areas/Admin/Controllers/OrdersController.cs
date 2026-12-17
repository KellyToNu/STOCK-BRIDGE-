using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;

namespace StockBridge.Areas.Admin.Controllers;

/// <summary>Theo dõi toàn bộ giao dịch; các bước duyệt cọc / hóa đơn / hoàn cọc nằm ở SettlementController.</summary>
public class OrdersController : AdminControllerBase
{
    public OrdersController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index(OrderStatus? status)
    {
        var q = Db.Orders.Include(o => o.Lot).Include(o => o.BuyerCompany).Include(o => o.SellerCompany).AsQueryable();
        if (status.HasValue) q = q.Where(o => o.Status == status);
        ViewBag.Status = status;
        return View(await q.OrderByDescending(o => o.CreatedAt).ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var o = await Db.Orders.Include(x => x.Lot).Include(x => x.BuyerCompany).Include(x => x.SellerCompany)
            .Include(x => x.History).Include(x => x.DepositProofs).Include(x => x.Complaints).Include(x => x.Reviews)
            .AsSplitQuery().FirstOrDefaultAsync(x => x.Id == id);
        return o == null ? NotFound() : View(o);
    }
}
