using System.Text.RegularExpressions;
using StockBridge.Models;

namespace StockBridge.Services;

/// <summary>Quy tắc ẩn danh trong chat: trước khi cọc được duyệt không cho trao đổi số điện thoại / email.</summary>
public static partial class ChatRules
{
    [GeneratedRegex(@"(?<!\d)(\+?84|0)([\s.\-]?\d){8,10}(?!\d)")]
    private static partial Regex PhoneRx();

    [GeneratedRegex(@"[\w.+\-]+@[\w\-]+(\.[\w\-]+)+")]
    private static partial Regex EmailRx();

    [GeneratedRegex(@"\b(zalo|facebook|fb\.com|telegram|viber)\b", RegexOptions.IgnoreCase)]
    private static partial Regex AppRx();

    public const string Hidden = "[đã ẩn – chỉ trao đổi liên hệ sau khi cọc được duyệt]";

    /// <summary>Che số điện thoại, email, tên ứng dụng nhắn tin. Trả về true nếu có che.</summary>
    public static (string Text, bool Masked) Mask(string body)
    {
        var masked = false;
        string Rep(Match _) { masked = true; return Hidden; }
        var t = PhoneRx().Replace(body, Rep);
        t = EmailRx().Replace(t, Rep);
        t = AppRx().Replace(t, Rep);
        return (t, masked);
    }

    public static string SellerName(Company seller, bool revealed) => revealed ? seller.Name : seller.AnonCode;
    public static string BuyerName(Company buyer, bool revealed) => revealed ? buyer.Name : $"Người mua #{buyer.Id}";
}
