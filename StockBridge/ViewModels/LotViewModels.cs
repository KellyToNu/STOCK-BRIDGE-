using System.ComponentModel.DataAnnotations;
using StockBridge.Models;

namespace StockBridge.ViewModels;

public class LotFilter
{
    public string? Q { get; set; }
    public int? CategoryId { get; set; }
    public string? Region { get; set; }
    public LotCondition? Condition { get; set; }
    public long? MinPrice { get; set; }
    public long? MaxPrice { get; set; }
    public int? MinQty { get; set; }
    public string Sort { get; set; } = "newest";
    public int Page { get; set; } = 1;
}

public class LotListViewModel
{
    public LotFilter Filter { get; set; } = new();
    public List<Lot> Lots { get; set; } = new();
    public List<Category> Categories { get; set; } = new();
    public List<string> Regions { get; set; } = new();
    public int Total { get; set; }
    public int PageSize { get; set; } = 20;
    public int TotalPages => (int)Math.Ceiling(Total / (double)PageSize);
}

public class LotFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Nhập tên lô hàng"), StringLength(200), Display(Name = "Tên lô hàng")]
    public string Title { get; set; } = "";

    [Required(ErrorMessage = "Chọn ngành hàng"), Display(Name = "Ngành hàng")]
    public int CategoryId { get; set; }

    [Required(ErrorMessage = "Nhập mô tả"), Display(Name = "Mô tả chi tiết (quy cách, lý do tồn, tình trạng)")]
    public string Description { get; set; } = "";

    [Range(1, 100_000_000, ErrorMessage = "Số lượng phải lớn hơn 0"), Display(Name = "Tổng số lượng")]
    public int Quantity { get; set; }

    [Required, StringLength(30), Display(Name = "Đơn vị tính")]
    public string Unit { get; set; } = "cái";

    [Range(1, 100_000_000, ErrorMessage = "MOQ phải lớn hơn 0"), Display(Name = "Mua tối thiểu (MOQ)")]
    public int MinOrderQuantity { get; set; } = 1;

    [Range(1, 10_000_000_000, ErrorMessage = "Giá phải lớn hơn 0"), Display(Name = "Giá mong muốn / đơn vị (đ)")]
    public long UnitPrice { get; set; }

    [Display(Name = "Tình trạng hàng")]
    public LotCondition Condition { get; set; }

    [DataType(DataType.Date), Display(Name = "Hạn sử dụng (nếu có)")]
    public DateTime? ExpiryDate { get; set; }

    [Required, Display(Name = "Xuất xứ")]
    public string Origin { get; set; } = "Việt Nam";

    [Required(ErrorMessage = "Nhập nơi lưu kho"), Display(Name = "Nơi lưu kho")]
    public string WarehouseLocation { get; set; } = "";

    [Required, Display(Name = "Khu vực")]
    public string Region { get; set; } = "TP.HCM";

    [Display(Name = "Điều kiện giao nhận")]
    public string? DeliveryTerms { get; set; }

    [Display(Name = "Ảnh thực tế của lô hàng")]
    public List<IFormFile>? Images { get; set; }

    [Display(Name = "Chứng từ (hóa đơn, CO/CQ, phiếu kho…)")]
    public List<IFormFile>? Documents { get; set; }

    /// <summary>true = lưu nháp; false = gửi duyệt luôn.</summary>
    public bool SaveAsDraft { get; set; }

    public List<LotImage> ExistingImages { get; set; } = new();
    public List<LotDocument> ExistingDocuments { get; set; } = new();
}
