namespace StockBridge.Services;

/// <summary>Tài khoản nhận tiền cọc của sàn (cấu hình trong appsettings.json, mục "Payment").</summary>
public class PaymentOptions
{
    public string BankName { get; set; } = "";
    /// <summary>Mã BIN ngân hàng theo chuẩn VietQR (Techcombank: 970407).</summary>
    public string BankBin { get; set; } = "";
    public string AccountNo { get; set; } = "";
    public string AccountName { get; set; } = "";

    /// <summary>Số tài khoản hiển thị theo nhóm 4 số: 6789 2011 9999.</summary>
    public string AccountNoDisplay => string.Join(" ",
        Enumerable.Range(0, (AccountNo.Length + 3) / 4).Select(i => AccountNo.Substring(i * 4, Math.Min(4, AccountNo.Length - i * 4))));

    /// <summary>Nội dung chuyển khoản cho đơn: "DH-26121201 COC".</summary>
    public static string TransferContent(string orderCode) => $"{orderCode} COC";
}
