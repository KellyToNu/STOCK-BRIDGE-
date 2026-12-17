using System.ComponentModel.DataAnnotations;
using StockBridge.Models;

namespace StockBridge.ViewModels;

public class RfqFormViewModel
{
    public int LotId { get; set; }
    public Lot? Lot { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Số lượng phải lớn hơn 0"), Display(Name = "Số lượng cần mua")]
    public int Quantity { get; set; }

    [Display(Name = "Giá đề xuất / đơn vị (đ) - không bắt buộc")]
    public long? ProposedPrice { get; set; }

    [DataType(DataType.Date), Display(Name = "Cần hàng trước ngày")]
    public DateTime? NeedBy { get; set; }

    [Required(ErrorMessage = "Nhập khu vực giao hàng"), Display(Name = "Khu vực giao hàng")]
    public string DeliveryRegion { get; set; } = "TP.HCM";

    [StringLength(1000), Display(Name = "Ghi chú, yêu cầu kiểm hàng, chứng từ cần có")]
    public string? Note { get; set; }
}

public class OfferFormViewModel
{
    public int RfqId { get; set; }

    [Range(1, 10_000_000_000, ErrorMessage = "Đơn giá phải lớn hơn 0"), Display(Name = "Đơn giá (đ)")]
    public long UnitPrice { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Số lượng phải lớn hơn 0"), Display(Name = "Số lượng")]
    public int Quantity { get; set; }

    [DataType(DataType.Date), Display(Name = "Hiệu lực đến")]
    public DateTime? ValidUntil { get; set; }

    [StringLength(1000), Display(Name = "Lời nhắn / điều kiện kèm theo")]
    public string? Message { get; set; }
}

public class DepositFormViewModel
{
    public int OrderId { get; set; }

    [Range(1, long.MaxValue, ErrorMessage = "Nhập số tiền"), Display(Name = "Số tiền đã chuyển (đ)")]
    public long Amount { get; set; }

    [DataType(DataType.Date), Display(Name = "Ngày chuyển khoản")]
    public DateTime TransferDate { get; set; } = DateTime.Today;

    [Required(ErrorMessage = "Tải lên ảnh hoặc PDF chứng từ chuyển khoản"), Display(Name = "Ảnh / PDF chứng từ")]
    public IFormFile? File { get; set; }

    [Display(Name = "Ghi chú")]
    public string? Note { get; set; }
}

public class InvoiceFormViewModel
{
    public int OrderId { get; set; }

    [Required(ErrorMessage = "Nhập số hóa đơn"), StringLength(50), Display(Name = "Số hóa đơn")]
    public string InvoiceNo { get; set; } = "";

    [DataType(DataType.Date), Display(Name = "Ngày hóa đơn")]
    public DateTime InvoiceDate { get; set; } = DateTime.Today;

    [Required(ErrorMessage = "Tải lên file hóa đơn điện tử"), Display(Name = "File hóa đơn (PDF/ảnh)")]
    public IFormFile? File { get; set; }
}

public class ComplaintFormViewModel
{
    public int OrderId { get; set; }
    public Order? Order { get; set; }

    [Required(ErrorMessage = "Chọn lý do"), Display(Name = "Lý do")]
    public string Reason { get; set; } = "";

    [Required(ErrorMessage = "Mô tả sự việc"), StringLength(2000), Display(Name = "Mô tả chi tiết")]
    public string Detail { get; set; } = "";

    [Display(Name = "Ảnh / PDF minh chứng")]
    public IFormFile? Evidence { get; set; }

    public static readonly string[] Reasons =
    {
        "Hàng không đúng mô tả", "Thiếu số lượng", "Hàng hư hỏng", "Giao trễ hạn",
        "Không nhận được hàng sau khi cọc", "Bên mua không thanh toán phần còn lại", "Khác"
    };
}

public class DashboardViewModel
{
    public int Companies { get; set; }
    public int PendingCompanies { get; set; }
    public int PublishedLots { get; set; }
    public int PendingLots { get; set; }
    public int Rfqs { get; set; }
    public int Orders { get; set; }
    public int CompletedOrders { get; set; }
    public int OpenComplaints { get; set; }
    public int PendingDeposits { get; set; }
    public int PendingInvoices { get; set; }
    public int PendingPayouts { get; set; }
    public int InDelivery { get; set; }
    public int Customers { get; set; }
    public long DepositsHeld { get; set; }
    public long PayoutsDone { get; set; }
    public List<(string Title, int Orders, long Gmv)> TopLots { get; set; } = new();
    public long Gmv { get; set; }
    public long Fees { get; set; }
    public double RfqConversion { get; set; }
    public List<(string Label, int Orders, long Gmv)> ByMonth { get; set; } = new();
    public List<(string Category, int Lots)> ByCategory { get; set; } = new();
    public List<Order> RecentOrders { get; set; } = new();
}
