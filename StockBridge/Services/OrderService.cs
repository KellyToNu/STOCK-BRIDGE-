using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;

namespace StockBridge.Services;

/// <summary>Nghiệp vụ tạo đơn, chuyển trạng thái và hoàn trả số lượng lô.</summary>
public class OrderService
{
    private readonly AppDbContext _db;
    public OrderService(AppDbContext db) => _db = db;

    /// <summary>Tạo đơn và trừ số lượng còn lại của lô. Gọi SaveChanges ở bên ngoài.</summary>
    public Order Create(Lot lot, Company buyer, int quantity, long unitPrice, int? rfqId, string changedBy)
    {
        if (lot.Status != LotStatus.Published)
            throw new InvalidOperationException("Lô hàng không còn mở bán.");
        if (lot.CompanyId == buyer.Id)
            throw new InvalidOperationException("Không thể mua lô hàng của chính doanh nghiệp mình.");
        if (quantity < lot.MinOrderQuantity && quantity != lot.RemainingQuantity)
            throw new InvalidOperationException($"Số lượng tối thiểu là {lot.MinOrderQuantity} {lot.Unit}.");
        if (quantity > lot.RemainingQuantity)
            throw new InvalidOperationException($"Lô chỉ còn {lot.RemainingQuantity} {lot.Unit}.");

        var total = unitPrice * quantity;
        var order = new Order
        {
            Code = NewCode("GD"),
            LotId = lot.Id,
            BuyerCompanyId = buyer.Id,
            SellerCompanyId = lot.CompanyId,
            RfqId = rfqId,
            Quantity = quantity,
            UnitPrice = unitPrice,
            Total = total,
            DepositPercent = FeeCalculator.DepositPercent,
            DepositAmount = FeeCalculator.DepositFor(total),
            FeeRate = FeeCalculator.RateFor(total),
            PlatformFee = FeeCalculator.FeeFor(total),
            Status = OrderStatus.AwaitingDeposit
        };
        order.History.Add(new OrderStatusHistory
        {
            Status = OrderStatus.AwaitingDeposit,
            Note = rfqId.HasValue ? "Tạo đơn từ RFQ đã chốt" : "Tạo đơn từ Mua ngay",
            ChangedBy = changedBy
        });

        lot.RemainingQuantity -= quantity;
        if (lot.RemainingQuantity == 0) lot.Status = LotStatus.SoldOut;
        lot.UpdatedAt = DateTime.Now;

        _db.Orders.Add(order);
        return order;
    }

    public void ChangeStatus(Order order, OrderStatus status, string changedBy, string? note = null)
    {
        order.Status = status;
        if (status == OrderStatus.Completed) order.CompletedAt = DateTime.Now;
        _db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = order.Id, Status = status, Note = note, ChangedBy = changedBy
        });
    }

    /// <summary>Hủy đơn và trả số lượng về lô.</summary>
    public async Task CancelAsync(Order order, string changedBy, string? note)
    {
        var lot = order.Lot ?? await _db.Lots.FirstAsync(l => l.Id == order.LotId);
        lot.RemainingQuantity += order.Quantity;
        if (lot.Status == LotStatus.SoldOut) lot.Status = LotStatus.Published;
        ChangeStatus(order, OrderStatus.Cancelled, changedBy, note);
    }

    /// <summary>Trạng thái của đơn ngay trước khi bị khiếu nại (để tiếp tục quy trình sau khi xử lý xong).</summary>
    public static OrderStatus StatusBeforeDispute(Order order) =>
        order.History.Where(h => h.Status != OrderStatus.Disputed)
            .OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id)
            .Select(h => h.Status).FirstOrDefault(OrderStatus.DepositApproved);

    /// <summary>Có thể gửi khiếu nại: từ khi Admin duyệt cọc trở đi (trừ đơn đã hủy / đang khiếu nại).</summary>
    public static bool CanComplain(Order order) => order.IdentityRevealed && order.Status != OrderStatus.Disputed;

    public static string NewCode(string prefix) =>
        $"{prefix}{DateTime.Now:yyMMdd}-{Random.Shared.Next(1000, 9999)}";
}
