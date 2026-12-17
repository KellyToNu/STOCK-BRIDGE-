using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;
using StockBridge.Services;
using StockBridge.ViewModels;

namespace StockBridge.Controllers;

public class ComplaintsController : BusinessControllerBase
{
    private readonly FileStorage _files;
    private readonly OrderService _orders;

    public ComplaintsController(AppDbContext db, UserManager<ApplicationUser> users, FileStorage files, OrderService orders)
        : base(db, users)
    {
        _files = files;
        _orders = orders;
    }

    public async Task<IActionResult> Index()
    {
        var c = await CurrentCompanyAsync();
        var list = await Db.Complaints.Include(x => x.Order).ThenInclude(o => o!.Lot)
            .Where(x => x.Order!.BuyerCompanyId == c.Id || x.Order!.SellerCompanyId == c.Id)
            .OrderByDescending(x => x.CreatedAt).ToListAsync();
        ViewBag.Company = c;
        return View(list);
    }

    public async Task<IActionResult> Create(int orderId)
    {
        var order = await FindOrder(orderId);
        if (order == null) return NotFound();
        return View(new ComplaintFormViewModel { OrderId = orderId, Order = order });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ComplaintFormViewModel vm)
    {
        var order = await FindOrder(vm.OrderId);
        if (order == null) return NotFound();
        if (vm.Evidence != null && FileStorage.Validate(vm.Evidence) is { } err)
            ModelState.AddModelError(nameof(vm.Evidence), err);
        if (!ModelState.IsValid)
        {
            vm.Order = order;
            return View(vm);
        }

        var c = await CurrentCompanyAsync();
        Db.Complaints.Add(new Complaint
        {
            OrderId = order.Id, CompanyId = c.Id, Reason = vm.Reason, Detail = vm.Detail,
            EvidencePath = vm.Evidence != null ? await _files.SaveAsync(vm.Evidence, "complaints") : null
        });
        if (OrderService.CanComplain(order))
            _orders.ChangeStatus(order, OrderStatus.Disputed, CurrentUserName, "Mở khiếu nại: " + vm.Reason);
        await Db.SaveChangesAsync();
        Flash("Đã gửi khiếu nại. Quản trị viên sẽ liên hệ hai bên để đối chiếu.");
        return RedirectToAction("Details", "Orders", new { id = order.Id });
    }

    private async Task<Order?> FindOrder(int id)
    {
        var c = await CurrentCompanyAsync();
        return await Db.Orders.Include(o => o.Lot)
            .FirstOrDefaultAsync(o => o.Id == id && (o.BuyerCompanyId == c.Id || o.SellerCompanyId == c.Id)
                                      && o.Status != OrderStatus.Cancelled);
    }
}
