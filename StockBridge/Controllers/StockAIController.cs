using Microsoft.AspNetCore.Mvc;
using StockBridge.Services;

namespace StockBridge.Controllers;

/// <summary>Điểm cuối của khung chat StockAI (góc phải mọi trang).</summary>
public class StockAIController : Controller
{
    private readonly IChatAssistant _assistant;
    public StockAIController(IChatAssistant assistant) => _assistant = assistant;

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Ask(string? message, CancellationToken ct)
    {
        message = (message ?? "").Trim();
        if (message.Length > 300) message = message[..300];
        var r = await _assistant.ReplyAsync(message, ct);
        return Json(new { text = r.Text, lots = r.Lots, chips = r.Chips });
    }
}
