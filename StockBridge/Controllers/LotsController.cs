using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;
using StockBridge.ViewModels;

namespace StockBridge.Controllers;

/// <summary>Trang công khai: danh sách và chi tiết lô hàng.</summary>
public class LotsController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;

    public LotsController(AppDbContext db, UserManager<ApplicationUser> users)
    {
        _db = db;
        _users = users;
    }

    public async Task<IActionResult> Index([FromQuery] LotFilter f)
    {
        var q = _db.Lots.Include(l => l.Category).Include(l => l.Images).Include(l => l.Company)
            .Where(l => l.Status == LotStatus.Published);

        if (!string.IsNullOrWhiteSpace(f.Q))
        {
            var kw = f.Q.Trim().ToLower();
            q = q.Where(l => l.Title.ToLower().Contains(kw) || l.Description.ToLower().Contains(kw) || l.Code.ToLower().Contains(kw));
        }
        if (f.CategoryId.HasValue) q = q.Where(l => l.CategoryId == f.CategoryId);
        if (!string.IsNullOrEmpty(f.Region)) q = q.Where(l => l.Region == f.Region);
        if (f.Condition.HasValue) q = q.Where(l => l.Condition == f.Condition);
        if (f.MinPrice.HasValue) q = q.Where(l => l.UnitPrice >= f.MinPrice);
        if (f.MaxPrice.HasValue) q = q.Where(l => l.UnitPrice <= f.MaxPrice);
        if (f.MinQty.HasValue) q = q.Where(l => l.RemainingQuantity >= f.MinQty);

        q = f.Sort switch
        {
            "price_asc" => q.OrderBy(l => l.UnitPrice),
            "price_desc" => q.OrderByDescending(l => l.UnitPrice),
            "qty_desc" => q.OrderByDescending(l => l.RemainingQuantity),
            "popular" => q.OrderByDescending(l => l.ViewCount),
            _ => q.OrderByDescending(l => l.PublishedAt)
        };

        var vm = new LotListViewModel { Filter = f };
        if (f.Page < 1) f.Page = 1;
        vm.Total = await q.CountAsync();
        vm.Lots = await q.Skip((f.Page - 1) * vm.PageSize).Take(vm.PageSize).ToListAsync();
        vm.Categories = await _db.Categories.OrderBy(c => c.Name).ToListAsync();
        vm.Regions = await _db.Lots.Where(l => l.Status == LotStatus.Published)
            .Select(l => l.Region).Distinct().OrderBy(r => r).ToListAsync();
        return View(vm);
    }

    public async Task<IActionResult> Details(int id)
    {
        var lot = await _db.Lots
            .Include(l => l.Category).Include(l => l.Images).Include(l => l.Documents).Include(l => l.Company)
            .FirstOrDefaultAsync(l => l.Id == id);
        if (lot == null) return NotFound();

        Company? me = null;
        if (User.Identity?.IsAuthenticated == true)
        {
            var userId = _users.GetUserId(User);
            me = await _db.Users.Where(u => u.Id == userId).Select(u => u.Company).FirstOrDefaultAsync();
        }

        var isOwner = me != null && me.Id == lot.CompanyId;
        var isAdmin = User.IsInRole(Services.AppRoles.Admin);
        // Lô chưa công khai chỉ chủ lô và admin được xem
        if (lot.Status != LotStatus.Published && lot.Status != LotStatus.SoldOut && !isOwner && !isAdmin)
            return NotFound();

        if (!isOwner)
        {
            lot.ViewCount++;
            await _db.SaveChangesAsync();
        }

        ViewBag.Me = me;
        ViewBag.IsOwner = isOwner;
        ViewBag.SellerRating = await _db.Reviews.Where(r => r.TargetCompanyId == lot.CompanyId)
            .Select(r => (double?)r.Rating).AverageAsync();
        ViewBag.SellerCompleted = await _db.Orders.CountAsync(o => o.SellerCompanyId == lot.CompanyId && o.Status == OrderStatus.Completed);
        // Lô tương tự: cùng ngành trước, sau đó các lô khác
        var related = await _db.Lots.Include(l => l.Images).Include(l => l.Category).Include(l => l.Company)
            .Where(l => l.Status == LotStatus.Published && l.Id != lot.Id)
            .OrderByDescending(l => l.CategoryId == lot.CategoryId).ThenByDescending(l => l.PublishedAt)
            .Take(10).ToListAsync();
        ViewBag.Related = related;
        ViewBag.SellerReviews = await _db.Reviews.Include(r => r.ReviewerCompany)
            .Where(r => r.TargetCompanyId == lot.CompanyId)
            .OrderByDescending(r => r.CreatedAt).Take(10).ToListAsync();
        ViewBag.SellerLotCount = await _db.Lots.CountAsync(l => l.CompanyId == lot.CompanyId && l.Status == LotStatus.Published);
        return View(lot);
    }
}
