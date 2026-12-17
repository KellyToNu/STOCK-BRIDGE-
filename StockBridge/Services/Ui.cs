using StockBridge.Models;

namespace StockBridge.Services;

/// <summary>Màu badge Bootstrap theo trạng thái, dùng trong View.</summary>
public static class Ui
{
    public static string Badge(LotStatus s) => s switch
    {
        LotStatus.Published => "text-bg-success",
        LotStatus.PendingReview => "text-bg-warning",
        LotStatus.Rejected => "text-bg-danger",
        LotStatus.SoldOut => "text-bg-dark",
        LotStatus.Hidden => "text-bg-secondary",
        _ => "text-bg-light border"
    };

    public static string Badge(CompanyStatus s) => s switch
    {
        CompanyStatus.Verified => "text-bg-success",
        CompanyStatus.Pending => "text-bg-warning",
        CompanyStatus.Rejected => "text-bg-danger",
        _ => "text-bg-dark"
    };

    public static string Badge(RfqStatus s) => s switch
    {
        RfqStatus.Open => "text-bg-warning",
        RfqStatus.Negotiating => "text-bg-info",
        RfqStatus.Accepted => "text-bg-success",
        _ => "text-bg-secondary"
    };

    public static string Badge(OrderStatus s) => s switch
    {
        OrderStatus.AwaitingDeposit => "text-bg-warning",
        OrderStatus.DepositSubmitted => "text-bg-info",
        OrderStatus.DepositApproved => "text-bg-primary",
        OrderStatus.Preparing => "text-bg-primary",
        OrderStatus.Shipping => "text-bg-primary",
        OrderStatus.Delivered => "text-bg-primary",
        OrderStatus.InvoiceSubmitted => "text-bg-info",
        OrderStatus.InvoiceApproved => "text-bg-info",
        OrderStatus.Completed => "text-bg-success",
        OrderStatus.Disputed => "text-bg-danger",
        _ => "text-bg-secondary"
    };

    public static string Badge(ComplaintStatus s) => s switch
    {
        ComplaintStatus.Open => "text-bg-danger",
        ComplaintStatus.Resolved => "text-bg-success",
        _ => "text-bg-secondary"
    };

    /// <summary>Các bước hiển thị trên thanh tiến trình của đơn.</summary>
    public static readonly (OrderStatus Status, string Label, string Who)[] OrderSteps =
    {
        (OrderStatus.AwaitingDeposit, "Đặt cọc", "Bên mua"),
        (OrderStatus.DepositSubmitted, "Duyệt cọc", "Admin"),
        (OrderStatus.DepositApproved, "Cọc đã duyệt", "Admin"),
        (OrderStatus.Preparing, "Chuẩn bị hàng", "NCC"),
        (OrderStatus.Shipping, "Đang giao", "NCC"),
        (OrderStatus.Delivered, "Đã giao", "NCC"),
        (OrderStatus.InvoiceSubmitted, "Duyệt hóa đơn", "Admin"),
        (OrderStatus.InvoiceApproved, "Hoàn cọc NCC", "Admin"),
        (OrderStatus.Completed, "Hoàn tất", "")
    };

    public static int StepIndex(OrderStatus s) => Array.FindIndex(OrderSteps, x => x.Status == s);

    public static readonly string[] Regions =
    {
        "TP.HCM", "Bình Dương", "Đồng Nai", "Long An", "Hà Nội", "Đà Nẵng", "Cần Thơ", "Khác"
    };
}
