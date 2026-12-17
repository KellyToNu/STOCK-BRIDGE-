using System.ComponentModel.DataAnnotations;

namespace StockBridge.Models;

/// <summary>
/// Đơn giao dịch. Tạo ra từ "Mua ngay" hoặc khi một RFQ được chốt.
/// Quy trình: bên mua chuyển cọc vào tài khoản của sàn và tải minh chứng → Admin duyệt cọc →
/// nhà cung cấp chuẩn bị / giao / đã giao hàng → nhà cung cấp tải hóa đơn điện tử → Admin duyệt hóa đơn →
/// Admin hoàn cọc cho nhà cung cấp (đã trừ phí sàn 7%) kèm minh chứng → Hoàn tất.
/// </summary>
public class Order
{
    public int Id { get; set; }

    [StringLength(20), Display(Name = "Mã giao dịch")]
    public string Code { get; set; } = "";

    public int LotId { get; set; }
    public Lot? Lot { get; set; }

    public int BuyerCompanyId { get; set; }
    public Company? BuyerCompany { get; set; }

    public int SellerCompanyId { get; set; }
    public Company? SellerCompany { get; set; }

    public int? RfqId { get; set; }
    public Rfq? Rfq { get; set; }

    [Display(Name = "Số lượng")]
    public int Quantity { get; set; }

    [Display(Name = "Đơn giá chốt (đ)")]
    public long UnitPrice { get; set; }

    [Display(Name = "Giá trị giao dịch (đ)")]
    public long Total { get; set; }

    [Display(Name = "Tỷ lệ cọc (%)")]
    public int DepositPercent { get; set; } = 30;

    [Display(Name = "Tiền cọc (đ)")]
    public long DepositAmount { get; set; }

    [Display(Name = "Tỷ lệ phí sàn")]
    public double FeeRate { get; set; }

    [Display(Name = "Phí sàn (đ)")]
    public long PlatformFee { get; set; }

    /// <summary>Số tiền sàn hoàn lại cho nhà cung cấp = tiền cọc − phí sàn.</summary>
    [Display(Name = "Tiền hoàn cọc cho NCC (đ)")]
    public long PayoutAmount => Math.Max(0, DepositAmount - PlatformFee);

    // ---- Hóa đơn điện tử do nhà cung cấp tải lên sau khi giao hàng ----
    [StringLength(50), Display(Name = "Số hóa đơn")]
    public string? InvoiceNo { get; set; }

    [DataType(DataType.Date), Display(Name = "Ngày hóa đơn")]
    public DateTime? InvoiceDate { get; set; }

    [Display(Name = "File hóa đơn")]
    public string? InvoicePath { get; set; }

    // ---- Hoàn cọc cho nhà cung cấp ----
    [Display(Name = "Minh chứng hoàn cọc")]
    public string? PayoutProofPath { get; set; }

    [StringLength(100), Display(Name = "Mã giao dịch hoàn cọc")]
    public string? PayoutReference { get; set; }

    public DateTime? PayoutAt { get; set; }

    /// <summary>Lý do Admin từ chối chứng từ gần nhất (cọc hoặc hóa đơn); xóa khi bên liên quan gửi lại.</summary>
    [StringLength(500), Display(Name = "Lý do từ chối")]
    public string? RejectReason { get; set; }

    [Display(Name = "Trạng thái")]
    public OrderStatus Status { get; set; } = OrderStatus.AwaitingDeposit;

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? CompletedAt { get; set; }

    public ICollection<OrderStatusHistory> History { get; set; } = new List<OrderStatusHistory>();
    public ICollection<DepositProof> DepositProofs { get; set; } = new List<DepositProof>();
    public ICollection<Complaint> Complaints { get; set; } = new List<Complaint>();
    public ICollection<Review> Reviews { get; set; } = new List<Review>();

    /// <summary>Danh tính hai bên chỉ được mở sau khi Admin duyệt cọc.</summary>
    public bool IdentityRevealed => Status is not (OrderStatus.AwaitingDeposit or OrderStatus.DepositSubmitted or OrderStatus.Cancelled);

    /// <summary>Đã qua bước Admin duyệt cọc (dùng cho khiếu nại, hiển thị).</summary>
    public bool DepositApproved => IdentityRevealed;
}

public class OrderStatusHistory
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order? Order { get; set; }
    public OrderStatus Status { get; set; }
    public string? Note { get; set; }
    public string ChangedBy { get; set; } = "";
    public DateTime ChangedAt { get; set; } = DateTime.Now;
}

public class DepositProof
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order? Order { get; set; }

    [Display(Name = "Số tiền đã chuyển (đ)")]
    public long Amount { get; set; }

    [DataType(DataType.Date), Display(Name = "Ngày chuyển")]
    public DateTime TransferDate { get; set; } = DateTime.Today;

    [Display(Name = "Ảnh / file chứng từ")]
    public string FilePath { get; set; } = "";

    [StringLength(500), Display(Name = "Ghi chú")]
    public string? Note { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class Complaint
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order? Order { get; set; }

    /// <summary>Doanh nghiệp tạo khiếu nại.</summary>
    public int CompanyId { get; set; }
    public Company? Company { get; set; }

    [Required, StringLength(150), Display(Name = "Lý do")]
    public string Reason { get; set; } = "";

    [Required, StringLength(2000), Display(Name = "Mô tả chi tiết")]
    public string Detail { get; set; } = "";

    [Display(Name = "Minh chứng")]
    public string? EvidencePath { get; set; }

    public ComplaintStatus Status { get; set; } = ComplaintStatus.Open;

    [Display(Name = "Kết luận của quản trị viên")]
    public string? AdminNote { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ResolvedAt { get; set; }
}

public class Review
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order? Order { get; set; }

    public int ReviewerCompanyId { get; set; }
    public Company? ReviewerCompany { get; set; }

    public int TargetCompanyId { get; set; }
    public Company? TargetCompany { get; set; }

    [Range(1, 5), Display(Name = "Số sao")]
    public int Rating { get; set; } = 5;

    [StringLength(1000), Display(Name = "Nhận xét")]
    public string? Comment { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
