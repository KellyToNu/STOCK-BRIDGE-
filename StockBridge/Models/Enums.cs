using System.ComponentModel.DataAnnotations;

namespace StockBridge.Models;

public enum CompanyStatus
{
    [Display(Name = "Chờ xác minh")] Pending = 0,
    [Display(Name = "Đã xác minh")] Verified = 1,
    [Display(Name = "Bị từ chối")] Rejected = 2,
    [Display(Name = "Bị khóa")] Locked = 3
}

public enum LotStatus
{
    [Display(Name = "Nháp")] Draft = 0,
    [Display(Name = "Chờ duyệt")] PendingReview = 1,
    [Display(Name = "Đang công khai")] Published = 2,
    [Display(Name = "Bị từ chối")] Rejected = 3,
    [Display(Name = "Hết hàng")] SoldOut = 4,
    [Display(Name = "Đã ẩn")] Hidden = 5
}

public enum LotCondition
{
    [Display(Name = "Mới 100%")] New = 0,
    [Display(Name = "Mới, lỗi bao bì")] NewDamagedPackaging = 1,
    [Display(Name = "Đã qua sử dụng")] Used = 2,
    [Display(Name = "Cận hạn sử dụng")] NearExpiry = 3,
    [Display(Name = "Hàng lỗi mẫu / đổi mẫu")] OldModel = 4
}

public enum RfqStatus
{
    [Display(Name = "Chờ báo giá")] Open = 0,
    [Display(Name = "Đang thương lượng")] Negotiating = 1,
    [Display(Name = "Đã chốt")] Accepted = 2,
    [Display(Name = "Bị từ chối")] Rejected = 3,
    [Display(Name = "Đã hủy")] Cancelled = 4
}

public enum OfferBy
{
    [Display(Name = "Bên mua")] Buyer = 0,
    [Display(Name = "Bên bán")] Seller = 1
}

public enum OrderStatus
{
    [Display(Name = "Chờ đặt cọc")] AwaitingDeposit = 0,
    [Display(Name = "Chờ duyệt cọc")] DepositSubmitted = 1,
    [Display(Name = "Cọc đã duyệt")] DepositApproved = 2,
    [Display(Name = "Đang chuẩn bị hàng")] Preparing = 3,
    [Display(Name = "Đang giao hàng")] Shipping = 4,
    [Display(Name = "Đã giao hàng")] Delivered = 5,
    [Display(Name = "Chờ duyệt hóa đơn")] InvoiceSubmitted = 6,
    [Display(Name = "Chờ hoàn cọc cho NCC")] InvoiceApproved = 7,
    [Display(Name = "Hoàn tất")] Completed = 8,
    [Display(Name = "Đang khiếu nại")] Disputed = 9,
    [Display(Name = "Đã hủy")] Cancelled = 10
}

public enum ComplaintStatus
{
    [Display(Name = "Đang xử lý")] Open = 0,
    [Display(Name = "Đã giải quyết")] Resolved = 1,
    [Display(Name = "Không chấp nhận")] Rejected = 2
}
