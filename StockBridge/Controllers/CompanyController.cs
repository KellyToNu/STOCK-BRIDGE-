using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;
using StockBridge.Services;

namespace StockBridge.Controllers;

/// <summary>Hồ sơ doanh nghiệp và giấy tờ xác minh.</summary>
public class CompanyController : BusinessControllerBase
{
    private readonly FileStorage _files;

    public CompanyController(AppDbContext db, UserManager<ApplicationUser> users, FileStorage files) : base(db, users)
        => _files = files;

    public async Task<IActionResult> Profile()
    {
        var c = await CurrentCompanyAsync();
        await Db.Entry(c).Collection(x => x.Documents).LoadAsync();
        ViewBag.Rating = await Db.Reviews.Where(r => r.TargetCompanyId == c.Id).Select(r => (double?)r.Rating).AverageAsync();
        ViewBag.Reviews = await Db.Reviews.Include(r => r.ReviewerCompany).Where(r => r.TargetCompanyId == c.Id)
            .OrderByDescending(r => r.CreatedAt).Take(10).ToListAsync();
        return View(c);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Profile(Company form)
    {
        var c = await CurrentCompanyAsync();
        // Tên và mã số thuế đã xác minh thì không cho sửa
        if (c.Status != CompanyStatus.Verified)
        {
            c.Name = form.Name;
            c.TaxCode = form.TaxCode;
        }
        c.Representative = form.Representative;
        c.Phone = form.Phone;
        c.Email = form.Email;
        c.Address = form.Address;
        c.Region = form.Region;
        c.Industry = form.Industry;
        c.CanSell = form.CanSell;
        c.CanBuy = form.CanBuy;
        c.BankName = form.BankName?.Trim();
        c.BankAccountNo = form.BankAccountNo?.Replace(" ", "").Trim();
        c.BankAccountName = form.BankAccountName?.Trim().ToUpperInvariant();
        if (c.BankAccountNo is { Length: > 0 } no && !no.All(char.IsAsciiDigit))
        {
            FlashError("Số tài khoản chỉ gồm chữ số.");
            return RedirectToAction(nameof(Profile));
        }
        if (c.CanSell && !c.HasPayoutAccount)
            TempData["Error"] = "Đã lưu. Lưu ý: nhà cung cấp cần khai báo đủ tài khoản nhận lại tiền cọc trước khi đăng lô.";
        if (c.Status == CompanyStatus.Rejected) c.Status = CompanyStatus.Pending; // gửi xét lại
        await Db.SaveChangesAsync();
        if (TempData["Error"] == null) Flash("Đã cập nhật hồ sơ doanh nghiệp.");
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UploadDocument(string title, IFormFile? file)
    {
        var c = await CurrentCompanyAsync();
        var error = FileStorage.Validate(file);
        if (string.IsNullOrWhiteSpace(title)) error = "Nhập tên giấy tờ.";
        if (error != null)
        {
            FlashError(error);
            return RedirectToAction(nameof(Profile));
        }

        var path = await _files.SaveAsync(file!, "company");
        Db.CompanyDocuments.Add(new CompanyDocument { CompanyId = c.Id, Title = title.Trim(), FilePath = path });
        if (c.Status == CompanyStatus.Rejected) c.Status = CompanyStatus.Pending;
        await Db.SaveChangesAsync();
        Flash("Đã tải giấy tờ. Quản trị viên sẽ xem xét trong 1–2 ngày làm việc.");
        return RedirectToAction(nameof(Profile));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteDocument(int id)
    {
        var c = await CurrentCompanyAsync();
        var doc = await Db.CompanyDocuments.FirstOrDefaultAsync(d => d.Id == id && d.CompanyId == c.Id);
        if (doc != null)
        {
            Db.CompanyDocuments.Remove(doc);
            await Db.SaveChangesAsync();
            Flash("Đã xóa giấy tờ.");
        }
        return RedirectToAction(nameof(Profile));
    }
}
