using System.ComponentModel.DataAnnotations;

namespace StockBridge.Models;

/// <summary>Yêu cầu báo giá (Request for Quotation) bên mua gửi cho một lô hàng.</summary>
public class Rfq
{
    public int Id { get; set; }

    public int LotId { get; set; }
    public Lot? Lot { get; set; }

    public int BuyerCompanyId { get; set; }
    public Company? BuyerCompany { get; set; }

    [Range(1, int.MaxValue), Display(Name = "Số lượng cần mua")]
    public int Quantity { get; set; }

    [Display(Name = "Giá đề xuất / đơn vị (đ)")]
    public long? ProposedPrice { get; set; }

    [DataType(DataType.Date), Display(Name = "Cần hàng trước ngày")]
    public DateTime? NeedBy { get; set; }

    [Required, StringLength(100), Display(Name = "Khu vực giao hàng")]
    public string DeliveryRegion { get; set; } = "TP.HCM";

    [StringLength(1000), Display(Name = "Ghi chú / yêu cầu kiểm hàng")]
    public string? Note { get; set; }

    public RfqStatus Status { get; set; } = RfqStatus.Open;
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public ICollection<Offer> Offers { get; set; } = new List<Offer>();
}

/// <summary>Một lượt báo giá hoặc trả giá trong quá trình thương lượng.</summary>
public class Offer
{
    public int Id { get; set; }
    public int RfqId { get; set; }
    public Rfq? Rfq { get; set; }

    public OfferBy By { get; set; }

    [Range(1, long.MaxValue), Display(Name = "Đơn giá (đ)")]
    public long UnitPrice { get; set; }

    [Range(1, int.MaxValue), Display(Name = "Số lượng")]
    public int Quantity { get; set; }

    [DataType(DataType.Date), Display(Name = "Hiệu lực đến")]
    public DateTime? ValidUntil { get; set; }

    [StringLength(1000), Display(Name = "Lời nhắn / điều kiện")]
    public string? Message { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
