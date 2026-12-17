using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StockBridge.Services;

namespace StockBridge.Controllers;

/// <summary>Chuông thông báo: số chưa đọc, danh sách thả xuống, trang xem tất cả, đánh dấu đã đọc.</summary>
[Authorize]
public class NotificationsController : Controller
{
    private readonly NotificationService _notifications;
    public NotificationsController(NotificationService notifications) => _notifications = notifications;

    public async Task<IActionResult> Index()
    {
        var items = await _notifications.GetAsync(User, 100);
        ViewBag.LastSeen = NotificationService.LastSeen(Request);
        MarkSeen();
        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> Count()
    {
        var count = await _notifications.UnreadCountAsync(User, NotificationService.LastSeen(Request));
        return Json(new { count });
    }

    [HttpGet]
    public async Task<IActionResult> Dropdown()
    {
        var items = await _notifications.GetAsync(User);
        ViewBag.LastSeen = NotificationService.LastSeen(Request);
        return PartialView("_Dropdown", items);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult MarkRead()
    {
        MarkSeen();
        return Json(new { count = 0 });
    }

    private void MarkSeen() =>
        Response.Cookies.Append(NotificationService.SeenCookie, DateTime.Now.Ticks.ToString(), new CookieOptions
        {
            HttpOnly = true, SameSite = SameSiteMode.Lax, Secure = Request.IsHttps, IsEssential = true,
            Expires = DateTimeOffset.UtcNow.AddYears(1)
        });
}
