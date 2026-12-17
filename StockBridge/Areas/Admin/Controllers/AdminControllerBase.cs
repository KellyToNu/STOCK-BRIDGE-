using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockBridge.Data;
using StockBridge.Services;

namespace StockBridge.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = AppRoles.Admin)]
public abstract class AdminControllerBase : Controller
{
    protected readonly AppDbContext Db;
    protected AdminControllerBase(AppDbContext db) => Db = db;
    protected string Me => User.Identity?.Name ?? "admin";
    protected void Flash(string m) => TempData["Success"] = m;
    protected void FlashError(string m) => TempData["Error"] = m;
}
