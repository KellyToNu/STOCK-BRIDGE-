using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;
using StockBridge.Services;

namespace StockBridge.Controllers;

/// <summary>Lớp cha cho các trang dành cho doanh nghiệp: lấy doanh nghiệp của người đang đăng nhập.</summary>
[Authorize(Roles = AppRoles.Business)]
public abstract class BusinessControllerBase : Controller
{
    protected readonly AppDbContext Db;
    protected readonly UserManager<ApplicationUser> Users;

    protected BusinessControllerBase(AppDbContext db, UserManager<ApplicationUser> users)
    {
        Db = db;
        Users = users;
    }

    protected async Task<Company> CurrentCompanyAsync()
    {
        var userId = Users.GetUserId(User);
        var user = await Db.Users.Include(u => u.Company).FirstAsync(u => u.Id == userId);
        return user.Company ?? throw new InvalidOperationException("Tài khoản chưa gắn với doanh nghiệp.");
    }

    protected string CurrentUserName => User.Identity?.Name ?? "";

    /// <summary>Trả về null nếu doanh nghiệp đã xác minh, ngược lại trả về redirect kèm thông báo.</summary>
    protected IActionResult? RequireVerified(Company c)
    {
        if (c.Status == CompanyStatus.Verified) return null;
        TempData["Error"] = c.Status == CompanyStatus.Locked
            ? "Tài khoản doanh nghiệp đang bị khóa. Vui lòng liên hệ quản trị viên."
            : "Doanh nghiệp cần được xác minh trước khi giao dịch. Hãy hoàn thiện hồ sơ và tải giấy tờ.";
        return RedirectToAction("Profile", "Company");
    }

    protected void Flash(string message) => TempData["Success"] = message;
    protected void FlashError(string message) => TempData["Error"] = message;
}
