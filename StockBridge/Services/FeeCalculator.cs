namespace StockBridge.Services;

/// <summary>
/// Phí sàn cố định 7% trên giá trị giao dịch. Sàn thu phí bằng cách trừ vào tiền cọc
/// khi hoàn cọc cho nhà cung cấp: tiền hoàn = tiền cọc − phí sàn.
/// </summary>
public static class FeeCalculator
{
    public const double Rate = 0.07;
    public const int DepositPercent = 30;

    public static double RateFor(long total) => Rate;
    public static long FeeFor(long total) => (long)Math.Round(total * Rate);
    public static long DepositFor(long total) => (long)Math.Round(total * DepositPercent / 100.0);
}
