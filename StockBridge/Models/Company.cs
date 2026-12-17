using System.ComponentModel.DataAnnotations;

namespace StockBridge.Models;

/// <summary>Hồ sơ doanh nghiệp. Một doanh nghiệp có thể vừa bán vừa mua.</summary>
public class Company
{
    public int Id { get; set; }

    [Required, StringLength(200), Display(Name = "Tên doanh nghiệp")]
    public string Name { get; set; } = "";

    [Required, StringLength(20), Display(Name = "Mã số thuế")]
    public string TaxCode { get; set; } = "";

    [Required, StringLength(100), Display(Name = "Người đại diện")]
    public string Representative { get; set; } = "";

    [Required, Phone, Display(Name = "Số điện thoại")]
    public string Phone { get; set; } = "";

    [Required, EmailAddress, Display(Name = "Email liên hệ")]
    public string Email { get; set; } = "";

    [Required, StringLength(300), Display(Name = "Địa chỉ")]
    public string Address { get; set; } = "";

    [Required, StringLength(50), Display(Name = "Khu vực")]
    public string Region { get; set; } = "TP.HCM";

    [StringLength(200), Display(Name = "Ngành nghề kinh doanh")]
    public string? Industry { get; set; }

    [Display(Name = "Đăng bán hàng tồn")]
    public bool CanSell { get; set; }

    [Display(Name = "Tìm nguồn hàng")]
    public bool CanBuy { get; set; }

    [Display(Name = "Trạng thái xác minh")]
    public CompanyStatus Status { get; set; } = CompanyStatus.Pending;

    /// <summary>Mã ẩn danh hiển thị cho đối tác trước khi cọc được xác nhận, VD: DN-0007.</summary>
    [StringLength(20), Display(Name = "Mã ẩn danh")]
    public string AnonCode { get; set; } = "";

    // ---- Tài khoản nhận lại tiền cọc (bắt buộc với doanh nghiệp đăng bán) ----
    [StringLength(100), Display(Name = "Ngân hàng nhận tiền")]
    public string? BankName { get; set; }

    [StringLength(30), RegularExpression(@"^[0-9 ]{6,30}$", ErrorMessage = "Số tài khoản chỉ gồm chữ số."), Display(Name = "Số tài khoản")]
    public string? BankAccountNo { get; set; }

    [StringLength(100), Display(Name = "Tên chủ tài khoản")]
    public string? BankAccountName { get; set; }

    public bool HasPayoutAccount => !string.IsNullOrWhiteSpace(BankName)
        && !string.IsNullOrWhiteSpace(BankAccountNo) && !string.IsNullOrWhiteSpace(BankAccountName);

    [Display(Name = "Lý do từ chối / khóa")]
    public string? AdminNote { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? VerifiedAt { get; set; }

    public ICollection<CompanyDocument> Documents { get; set; } = new List<CompanyDocument>();
    public ICollection<Lot> Lots { get; set; } = new List<Lot>();
    public ICollection<ApplicationUser> Users { get; set; } = new List<ApplicationUser>();
}

public class CompanyDocument
{
    public int Id { get; set; }
    public int CompanyId { get; set; }
    public Company? Company { get; set; }

    [Required, StringLength(150), Display(Name = "Tên giấy tờ")]
    public string Title { get; set; } = "";

    public string FilePath { get; set; } = "";
    public DateTime UploadedAt { get; set; } = DateTime.Now;
}
