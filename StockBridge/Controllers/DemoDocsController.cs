using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using StockBridge.Data;
using StockBridge.Models;
using StockBridge.Services;

namespace StockBridge.Controllers;

/// <summary>
/// Chứng từ MẪU cho các đơn demo (mã DH-...): minh chứng chuyển cọc, hóa đơn bán hàng, minh chứng hoàn cọc.
/// Dựng từ dữ liệu đơn nên luôn khớp số tiền / ngày; có watermark "MẪU – DỮ LIỆU DEMO". Chỉ hai bên của đơn và Admin xem được.
/// </summary>
[Authorize]
public class DemoDocsController : Controller
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly PaymentOptions _pay;

    public DemoDocsController(AppDbContext db, UserManager<ApplicationUser> users, IOptions<PaymentOptions> pay)
    {
        _db = db;
        _users = users;
        _pay = pay.Value;
    }

    public Task<IActionResult> Deposit(string id) => Render(id, "Deposit");
    public Task<IActionResult> Invoice(string id) => Render(id, "Invoice");
    public Task<IActionResult> Payout(string id) => Render(id, "Payout");

    private async Task<IActionResult> Render(string code, string kind)
    {
        if (string.IsNullOrEmpty(code) || !code.StartsWith("DH-")) return NotFound();
        var o = await _db.Orders.Include(x => x.Lot).Include(x => x.BuyerCompany).Include(x => x.SellerCompany)
            .Include(x => x.DepositProofs).Include(x => x.History)
            .AsSplitQuery().FirstOrDefaultAsync(x => x.Code == code);
        if (o == null) return NotFound();
        if (!User.IsInRole(AppRoles.Admin))
        {
            var uid = _users.GetUserId(User);
            var companyId = await _db.Users.Where(u => u.Id == uid).Select(u => u.CompanyId).FirstOrDefaultAsync();
            if (companyId != o.BuyerCompanyId && companyId != o.SellerCompanyId) return NotFound();
        }
        if (kind == "Invoice" && o.InvoiceNo == null) return NotFound();
        if (kind == "Payout" && o.PayoutAt == null) return NotFound();
        ViewBag.Kind = kind;
        ViewBag.Payment = _pay;
        return View("Doc", o);
    }
}
