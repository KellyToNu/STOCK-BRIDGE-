using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;
using StockBridge.ViewModels;

namespace StockBridge.Areas.Admin.Controllers;

public class DashboardController : AdminControllerBase
{
    public DashboardController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index()
    {
        var vm = new DashboardViewModel
        {
            Companies = await Db.Companies.CountAsync(),
            PendingCompanies = await Db.Companies.CountAsync(c => c.Status == CompanyStatus.Pending),
            PublishedLots = await Db.Lots.CountAsync(l => l.Status == LotStatus.Published),
            PendingLots = await Db.Lots.CountAsync(l => l.Status == LotStatus.PendingReview),
            Rfqs = await Db.Rfqs.CountAsync(),
            Orders = await Db.Orders.CountAsync(o => o.Status != OrderStatus.Cancelled),
            CompletedOrders = await Db.Orders.CountAsync(o => o.Status == OrderStatus.Completed),
            OpenComplaints = await Db.Complaints.CountAsync(c => c.Status == ComplaintStatus.Open),
            PendingDeposits = await Db.Orders.CountAsync(o => o.Status == OrderStatus.DepositSubmitted),
            PendingInvoices = await Db.Orders.CountAsync(o => o.Status == OrderStatus.InvoiceSubmitted),
            PendingPayouts = await Db.Orders.CountAsync(o => o.Status == OrderStatus.InvoiceApproved),
            InDelivery = await Db.Orders.CountAsync(o => o.Status == OrderStatus.DepositApproved
                || o.Status == OrderStatus.Preparing || o.Status == OrderStatus.Shipping),
            Customers = await Db.Orders.Select(o => o.BuyerCompanyId).Distinct().CountAsync()
        };

        // Tiền cọc sàn đang giữ: đơn đã duyệt cọc nhưng chưa hoàn cho nhà cung cấp
        var held = await Db.Orders.Where(o => o.Status != OrderStatus.AwaitingDeposit && o.Status != OrderStatus.DepositSubmitted
                && o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Completed)
            .Select(o => o.DepositAmount).ToListAsync();
        vm.DepositsHeld = held.Sum();

        // Lấy về bộ nhớ rồi tính tổng (SQLite không cộng dồn tốt kiểu dữ liệu lớn qua LINQ phức tạp)
        var completed = await Db.Orders.Where(o => o.Status == OrderStatus.Completed)
            .Select(o => new { o.Total, o.PlatformFee, o.DepositAmount }).ToListAsync();
        vm.Gmv = completed.Sum(o => o.Total);
        vm.Fees = completed.Sum(o => o.PlatformFee);
        vm.PayoutsDone = completed.Sum(o => Math.Max(0, o.DepositAmount - o.PlatformFee));

        vm.TopLots = (await Db.Orders.Where(o => o.Status != OrderStatus.Cancelled)
                .Select(o => new { o.Lot!.Title, o.Total }).ToListAsync())
            .GroupBy(x => x.Title).Select(g => (g.Key, g.Count(), g.Sum(x => x.Total)))
            .OrderByDescending(x => x.Item3).Take(5).ToList();

        var rfqWithOrder = await Db.Rfqs.CountAsync(r => r.Status == RfqStatus.Accepted);
        vm.RfqConversion = vm.Rfqs == 0 ? 0 : rfqWithOrder / (double)vm.Rfqs;

        var since = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-5);
        var orders = await Db.Orders.Where(o => o.CreatedAt >= since && o.Status != OrderStatus.Cancelled)
            .Select(o => new { o.CreatedAt, o.Total }).ToListAsync();
        for (var m = since; m <= DateTime.Today; m = m.AddMonths(1))
        {
            var inMonth = orders.Where(o => o.CreatedAt.Year == m.Year && o.CreatedAt.Month == m.Month).ToList();
            vm.ByMonth.Add(($"{m:MM/yyyy}", inMonth.Count, inMonth.Sum(o => o.Total)));
        }

        vm.ByCategory = (await Db.Categories
                .Select(c => new { c.Name, Count = c.Lots.Count(l => l.Status == LotStatus.Published) })
                .ToListAsync())
            .Select(x => (x.Name, x.Count)).ToList();

        vm.RecentOrders = await Db.Orders.Include(o => o.Lot)
            .Include(o => o.BuyerCompany).Include(o => o.SellerCompany)
            .OrderByDescending(o => o.CreatedAt).Take(8).ToListAsync();
        return View(vm);
    }
}
