using System.ComponentModel.DataAnnotations;

namespace StockBridge.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập email"), EmailAddress(ErrorMessage = "Email không hợp lệ")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu"), DataType(DataType.Password), Display(Name = "Mật khẩu")]
    public string Password { get; set; } = "";

    [Display(Name = "Ghi nhớ đăng nhập")]
    public bool RememberMe { get; set; }

    public string? ReturnUrl { get; set; }
}

public class RegisterViewModel
{
    // Tài khoản
    [Required(ErrorMessage = "Vui lòng nhập họ tên"), Display(Name = "Họ tên người đăng ký")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập email"), EmailAddress(ErrorMessage = "Email không hợp lệ"), Display(Name = "Email đăng nhập")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu"), StringLength(100, MinimumLength = 6, ErrorMessage = "Mật khẩu tối thiểu 6 ký tự"),
     DataType(DataType.Password), Display(Name = "Mật khẩu")]
    public string Password { get; set; } = "";

    [DataType(DataType.Password), Compare(nameof(Password), ErrorMessage = "Mật khẩu nhập lại không khớp"), Display(Name = "Nhập lại mật khẩu")]
    public string ConfirmPassword { get; set; } = "";

    // Doanh nghiệp
    [Required(ErrorMessage = "Vui lòng nhập tên doanh nghiệp"), Display(Name = "Tên doanh nghiệp / hộ kinh doanh")]
    public string CompanyName { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập mã số thuế"), RegularExpression(@"^\d{10}(-\d{3})?$", ErrorMessage = "Mã số thuế gồm 10 số (hoặc 10 số + -3 số)"),
     Display(Name = "Mã số thuế")]
    public string TaxCode { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập người đại diện"), Display(Name = "Người đại diện pháp luật")]
    public string Representative { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập số điện thoại"), Phone(ErrorMessage = "Số điện thoại không hợp lệ"), Display(Name = "Số điện thoại")]
    public string Phone { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập địa chỉ"), Display(Name = "Địa chỉ trụ sở / kho")]
    public string Address { get; set; } = "";

    [Required, Display(Name = "Khu vực")]
    public string Region { get; set; } = "TP.HCM";

    [Display(Name = "Ngành nghề kinh doanh")]
    public string? Industry { get; set; }

    [Display(Name = "Tôi muốn đăng bán hàng tồn")]
    public bool CanSell { get; set; } = true;

    [Display(Name = "Tôi muốn tìm nguồn hàng")]
    public bool CanBuy { get; set; } = true;

    [Display(Name = "Tôi đồng ý với điều khoản sử dụng và biểu phí của StockBridge")]
    public bool AcceptTerms { get; set; }
}
