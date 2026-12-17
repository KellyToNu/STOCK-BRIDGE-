using System.ComponentModel.DataAnnotations;

namespace StockBridge.Models;

/// <summary>Lô hàng tồn do bên bán đăng. Tiền dùng kiểu long (đơn vị: đồng).</summary>
public class Lot
{
    public int Id { get; set; }

    [StringLength(20), Display(Name = "Mã lô")]
    public string Code { get; set; } = "";

    [Required, StringLength(200), Display(Name = "Tên lô hàng")]
    public string Title { get; set; } = "";

    [Display(Name = "Ngành hàng")]
    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    public int CompanyId { get; set; }
    public Company? Company { get; set; }

    [Required, Display(Name = "Mô tả chi tiết")]
    public string Description { get; set; } = "";

    [Range(1, int.MaxValue), Display(Name = "Tổng số lượng")]
    public int Quantity { get; set; }

    [Display(Name = "Số lượng còn lại")]
    public int RemainingQuantity { get; set; }

    [Required, StringLength(30), Display(Name = "Đơn vị tính")]
    public string Unit { get; set; } = "cái";

    [Range(1, int.MaxValue), Display(Name = "Mua tối thiểu (MOQ)")]
    public int MinOrderQuantity { get; set; } = 1;

    [Range(1, long.MaxValue), Display(Name = "Giá mong muốn / đơn vị (đ)")]
    public long UnitPrice { get; set; }

    [Display(Name = "Tình trạng hàng")]
    public LotCondition Condition { get; set; }

    [DataType(DataType.Date), Display(Name = "Hạn sử dụng")]
    public DateTime? ExpiryDate { get; set; }

    [Required, StringLength(100), Display(Name = "Xuất xứ")]
    public string Origin { get; set; } = "Việt Nam";

    [Required, StringLength(200), Display(Name = "Nơi lưu kho")]
    public string WarehouseLocation { get; set; } = "";

    [Required, StringLength(50), Display(Name = "Khu vực")]
    public string Region { get; set; } = "TP.HCM";

    [StringLength(300), Display(Name = "Điều kiện giao nhận")]
    public string? DeliveryTerms { get; set; }

    [Display(Name = "Trạng thái")]
    public LotStatus Status { get; set; } = LotStatus.Draft;

    [Display(Name = "Ghi chú kiểm duyệt")]
    public string? ReviewNote { get; set; }

    public int ViewCount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
    public DateTime? PublishedAt { get; set; }

    public ICollection<LotImage> Images { get; set; } = new List<LotImage>();
    public ICollection<LotDocument> Documents { get; set; } = new List<LotDocument>();
    public ICollection<Rfq> Rfqs { get; set; } = new List<Rfq>();

    public long TotalValue => UnitPrice * Quantity;
    public string CoverImage => Images.OrderBy(i => i.Id).FirstOrDefault()?.FilePath ?? "/img/placeholder.svg";
}

public class LotImage
{
    public int Id { get; set; }
    public int LotId { get; set; }
    public Lot? Lot { get; set; }
    public string FilePath { get; set; } = "";
}

public class LotDocument
{
    public int Id { get; set; }
    public int LotId { get; set; }
    public Lot? Lot { get; set; }

    [Required, StringLength(150)]
    public string Title { get; set; } = "";
    public string FilePath { get; set; } = "";
}
