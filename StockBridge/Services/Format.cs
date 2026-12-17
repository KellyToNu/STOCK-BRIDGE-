using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;

namespace StockBridge.Services;

public static class Format
{
    private static readonly CultureInfo Vi = new("vi-VN");

    public static string Vnd(long amount) => amount.ToString("N0", Vi) + " đ";
    public static string Vnd(long? amount) => amount.HasValue ? Vnd(amount.Value) : "—";
    public static string Num(int n) => n.ToString("N0", Vi);
    public static string Percent(double rate) => (rate * 100).ToString("0.#", Vi) + "%";
    public static string Date(System.DateTime? d) => d?.ToString("dd/MM/yyyy") ?? "—";
    public static string Stamp(System.DateTime d) => d.ToString("dd/MM/yyyy HH:mm");

    /// <summary>Thời gian tương đối: "vừa xong", "5 phút trước", "3 ngày trước"...</summary>
    public static string Ago(System.DateTime d)
    {
        var s = System.DateTime.Now - d;
        if (s.TotalMinutes < 1) return "vừa xong";
        if (s.TotalHours < 1) return $"{(int)s.TotalMinutes} phút trước";
        if (s.TotalDays < 1) return $"{(int)s.TotalHours} giờ trước";
        if (s.TotalDays < 30) return $"{(int)s.TotalDays} ngày trước";
        if (s.TotalDays < 365) return $"{(int)(s.TotalDays / 30)} tháng trước";
        return Date(d);
    }

    /// <summary>Lấy tên hiển thị tiếng Việt từ [Display(Name=...)] của enum.</summary>
    public static string Name(this Enum value)
    {
        var member = value.GetType().GetMember(value.ToString()).FirstOrDefault();
        return member?.GetCustomAttribute<DisplayAttribute>()?.GetName() ?? value.ToString();
    }
}
