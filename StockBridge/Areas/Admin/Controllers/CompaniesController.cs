using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;

namespace StockBridge.Areas.Admin.Controllers;

/// <summary>Duyệt hồ sơ doanh nghiệp, khóa / mở khóa tài khoản.</summary>
public class CompaniesController : AdminControllerBase
{
    public CompaniesController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index(CompanyStatus? status, string? q)
    {
        var query = Db.Companies.Include(c => c.Documents).Include(c => c.Users).AsQueryable();
        if (status.HasValue) query = query.Where(c => c.Status == status);
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(c => c.Name.Contains(q) || c.TaxCode.Contains(q) || c.AnonCode.Contains(q));
        ViewBag.Status = status;
        ViewBag.Q = q;
        return View(await query.OrderBy(c => c.Status).ThenByDescending(c => c.CreatedAt).ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var c = await Db.Companies.Include(x => x.Documents).Include(x => x.Users).Include(x => x.Lots)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (c == null) return NotFound();
        ViewBag.OrderCount = await Db.Orders.CountAsync(o => o.BuyerCompanyId == id || o.SellerCompanyId == id);
        ViewBag.ComplaintCount = await Db.Complaints.CountAsync(x => x.Order!.BuyerCompanyId == id || x.Order!.SellerCompanyId == id);
        return View(c);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int id, CompanyStatus status, string? note)
    {
        var c = await Db.Companies.FindAsync(id);
        if (c == null) return NotFound();
        if (status is CompanyStatus.Rejected or CompanyStatus.Locked && string.IsNullOrWhiteSpace(note))
        {
            FlashError("Vui lòng ghi lý do khi từ chối hoặc khóa doanh nghiệp.");
            return RedirectToAction(nameof(Details), new { id });
        }
        c.Status = status;
        c.AdminNote = note;
        if (status == CompanyStatus.Verified) c.VerifiedAt = DateTime.Now;

        // Khóa doanh nghiệp thì ẩn toàn bộ lô đang công khai
        if (status == CompanyStatus.Locked)
            await Db.Lots.Where(l => l.CompanyId == id && l.Status == LotStatus.Published)
                .ForEachAsync(l => l.Status = LotStatus.Hidden);

        await Db.SaveChangesAsync();
        Flash($"Đã cập nhật trạng thái {c.Name}.");
        return RedirectToAction(nameof(Details), new { id });
    }
}
