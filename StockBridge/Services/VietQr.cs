using System.Text;
using QRCoder;

namespace StockBridge.Services;

/// <summary>
/// Tạo mã VietQR (chuẩn EMVCo – NAPAS) ngay trên máy chủ, không gửi dữ liệu cho dịch vụ bên ngoài.
/// Ứng dụng ngân hàng quét mã sẽ điền sẵn ngân hàng, số tài khoản, số tiền và nội dung chuyển khoản.
/// </summary>
public static class VietQr
{
    private const string NapasGuid = "A000000727";
    private const string ServiceToAccount = "QRIBFTTA";

    public static string Payload(string bankBin, string accountNo, long amount, string content)
    {
        var consumer = Tlv("00", bankBin) + Tlv("01", accountNo);
        var merchant = Tlv("00", NapasGuid) + Tlv("01", consumer) + Tlv("02", ServiceToAccount);
        var sb = new StringBuilder()
            .Append(Tlv("00", "01"))
            .Append(Tlv("01", amount > 0 ? "12" : "11"))   // 12: mã động (có số tiền)
            .Append(Tlv("38", merchant))
            .Append(Tlv("53", "704"));                      // VND
        if (amount > 0) sb.Append(Tlv("54", amount.ToString()));
        sb.Append(Tlv("58", "VN"));
        if (!string.IsNullOrWhiteSpace(content)) sb.Append(Tlv("62", Tlv("08", Ascii(content))));
        sb.Append("6304");
        return sb + Crc16(sb.ToString()).ToString("X4");
    }

    /// <summary>Ảnh PNG của mã QR, dạng data URI để nhúng thẳng vào thẻ &lt;img&gt;.</summary>
    public static string PngDataUri(string payload, int pixelsPerModule = 8)
    {
        using var gen = new QRCodeGenerator();
        using var data = gen.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
        var png = new PngByteQRCode(data).GetGraphic(pixelsPerModule, new byte[] { 0x0f, 0x1f, 0x4d }, new byte[] { 255, 255, 255 }, true);
        return "data:image/png;base64," + Convert.ToBase64String(png);
    }

    private static string Tlv(string id, string value) => id + value.Length.ToString("00") + value;

    /// <summary>Nội dung chuyển khoản chỉ nên dùng chữ không dấu, số, khoảng trắng và gạch nối.</summary>
    private static string Ascii(string s)
    {
        var norm = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in norm)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
            var c = ch is 'đ' ? 'd' : ch is 'Đ' ? 'D' : ch;
            if (char.IsAsciiLetterOrDigit(c) || c is ' ' or '-') sb.Append(c);
        }
        var r = sb.ToString().Trim();
        return r.Length > 25 ? r[..25] : r;
    }

    /// <summary>CRC-16/CCITT-FALSE (đa thức 0x1021, giá trị đầu 0xFFFF) theo chuẩn EMVCo.</summary>
    public static ushort Crc16(string s)
    {
        ushort crc = 0xFFFF;
        foreach (var b in Encoding.ASCII.GetBytes(s))
        {
            crc ^= (ushort)(b << 8);
            for (var i = 0; i < 8; i++)
                crc = (crc & 0x8000) != 0 ? (ushort)((crc << 1) ^ 0x1021) : (ushort)(crc << 1);
        }
        return crc;
    }
}
