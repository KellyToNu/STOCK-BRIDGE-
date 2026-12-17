using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;
using StockBridge.Services;
using StockBridge.ViewModels;

namespace StockBridge.Controllers;

public class AccountController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;

    public AccountController(AppDbContext db, UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn)
    {
        _db = db;
        _users = users;
        _signIn = signIn;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null) => View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var result = await _signIn.PasswordSignInAsync(vm.Email, vm.Password, vm.RememberMe, lockoutOnFailure: true);
        if (result.IsLockedOut)
        {
            ModelState.AddModelError("", "Đăng nhập sai quá nhiều lần. Vui lòng thử lại sau 5 phút.");
            return View(vm);
        }
        if (!result.Succeeded)
        {
            ModelState.AddModelError("", "Email hoặc mật khẩu không đúng.");
            return View(vm);
        }

        if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl)) return Redirect(vm.ReturnUrl);

        var user = await _users.FindByEmailAsync(vm.Email);
        if (user != null && await _users.IsInRoleAsync(user, AppRoles.Admin))
            return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Register() => View(new RegisterViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel vm)
    {
        if (!vm.AcceptTerms)
            ModelState.AddModelError(nameof(vm.AcceptTerms), "Bạn cần đồng ý điều khoản sử dụng.");
        if (!vm.CanSell && !vm.CanBuy)
            ModelState.AddModelError(nameof(vm.CanSell), "Chọn ít nhất một vai trò: bán hoặc mua.");
        if (await _db.Companies.AnyAsync(c => c.TaxCode == vm.TaxCode))
            ModelState.AddModelError(nameof(vm.TaxCode), "Mã số thuế này đã được đăng ký trên StockBridge.");
        if (!ModelState.IsValid) return View(vm);

        var company = new Company
        {
            Name = vm.CompanyName.Trim(), TaxCode = vm.TaxCode.Trim(), Representative = vm.Representative.Trim(),
            Phone = vm.Phone.Trim(), Email = vm.Email.Trim(), Address = vm.Address.Trim(), Region = vm.Region,
            Industry = vm.Industry, CanSell = vm.CanSell, CanBuy = vm.CanBuy, Status = CompanyStatus.Pending
        };
        _db.Companies.Add(company);
        await _db.SaveChangesAsync();
        company.AnonCode = $"DN-{company.Id:0000}";

        var user = new ApplicationUser
        {
            UserName = vm.Email.Trim(), Email = vm.Email.Trim(), FullName = vm.FullName.Trim(), CompanyId = company.Id
        };
        var result = await _users.CreateAsync(user, vm.Password);
        if (!result.Succeeded)
        {
            _db.Companies.Remove(company);
            await _db.SaveChangesAsync();
            foreach (var e in result.Errors) ModelState.AddModelError("", TranslateIdentityError(e));
            return View(vm);
        }

        await _db.SaveChangesAsync();
        await _users.AddToRoleAsync(user, AppRoles.Business);
        await _signIn.SignInAsync(user, isPersistent: false);

        TempData["Success"] = "Đăng ký thành công! Hãy tải giấy phép kinh doanh để được xác minh và bắt đầu giao dịch.";
        return RedirectToAction("Profile", "Company");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    public IActionResult AccessDenied() => View();

    private static string TranslateIdentityError(IdentityError e) => e.Code switch
    {
        "DuplicateUserName" or "DuplicateEmail" => "Email này đã được sử dụng.",
        "PasswordTooShort" => "Mật khẩu quá ngắn (tối thiểu 6 ký tự).",
        "PasswordRequiresDigit" => "Mật khẩu cần có ít nhất một chữ số.",
        "PasswordRequiresLower" => "Mật khẩu cần có ít nhất một chữ thường.",
        _ => e.Description
    };
}
