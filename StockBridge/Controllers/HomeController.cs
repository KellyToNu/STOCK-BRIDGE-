using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;

namespace StockBridge.Controllers;

public class HomeController : Controller
{
    private readonly AppDbContext _db;
    public HomeController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var published = await _db.Lots
            .Include(l => l.Category).Include(l => l.Images).Include(l => l.Company)
            .Where(l => l.Status == LotStatus.Published)
            .OrderByDescending(l => l.PublishedAt).Take(60).ToListAsync();

        // "Lô xả kho giá tốt": ưu tiên hàng cận hạn / lỗi bao bì / đổi mẫu, rồi lô còn ít hàng.
        ViewBag.Deals = published
            .OrderByDescending(l => l.Condition is LotCondition.NearExpiry or LotCondition.NewDamagedPackaging or LotCondition.OldModel)
            .ThenBy(l => l.Quantity == 0 ? 1 : (double)l.RemainingQuantity / l.Quantity)
            .Take(10).ToList();
        // "Gợi ý hôm nay": lô mới + xem nhiều
        ViewBag.Featured = published
            .OrderByDescending(l => l.ViewCount + (l.PublishedAt > DateTime.Now.AddDays(-14) ? 50 : 0))
            .Take(18).ToList();

        ViewBag.Categories = await _db.Categories
            .Select(c => new CategoryCount(c.Id, c.Name, c.Icon, c.Lots.Count(l => l.Status == LotStatus.Published)))
            .ToListAsync();

        ViewBag.LotCount = await _db.Lots.CountAsync(l => l.Status == LotStatus.Published);
        ViewBag.CompanyCount = await _db.Companies.CountAsync(c => c.Status == CompanyStatus.Verified);
        ViewBag.OrderCount = await _db.Orders.CountAsync(o => o.Status != OrderStatus.Cancelled);
        return View();
    }

    public IActionResult HowItWorks() => View();

    public IActionResult Terms() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View(model: Activity.Current?.Id ?? HttpContext.TraceIdentifier);
}

public record CategoryCount(int Id, string Name, string Icon, int Count);
