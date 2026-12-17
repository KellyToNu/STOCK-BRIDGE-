using System.ComponentModel.DataAnnotations;

namespace StockBridge.Models;

/// <summary>Cuộc trò chuyện giữa một doanh nghiệp mua và nhà cung cấp về một lô hàng.</summary>
public class ChatThread
{
    public int Id { get; set; }

    public int LotId { get; set; }
    public Lot? Lot { get; set; }

    public int BuyerCompanyId { get; set; }
    public Company? BuyerCompany { get; set; }

    public int SellerCompanyId { get; set; }
    public Company? SellerCompany { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime LastMessageAt { get; set; } = DateTime.Now;
    public DateTime BuyerReadAt { get; set; } = DateTime.MinValue;
    public DateTime SellerReadAt { get; set; } = DateTime.MinValue;

    public ICollection<ChatMessage> Messages { get; set; } = new List<ChatMessage>();
}

public class ChatMessage
{
    public int Id { get; set; }
    public int ThreadId { get; set; }
    public ChatThread? Thread { get; set; }

    public int SenderCompanyId { get; set; }

    [Required, StringLength(2000)]
    public string Body { get; set; } = "";

    /// <summary>Tin nhắn có chứa số điện thoại / email trước khi cọc được duyệt (đã được che).</summary>
    public bool Masked { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Thông tin hệ thống dạng khóa – giá trị (VD: phiên bản cấu trúc CSDL).</summary>
public class AppMeta
{
    [Key, StringLength(50)]
    public string Key { get; set; } = "";
    [StringLength(200)]
    public string Value { get; set; } = "";
}
