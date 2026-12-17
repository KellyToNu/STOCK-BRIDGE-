using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;
using StockBridge.Services;
using StockBridge.ViewModels;

namespace StockBridge.Controllers;

/// <summary>Yêu cầu báo giá (RFQ) và thương lượng giữa bên mua và bên bán.</summary>
public class RfqsController : BusinessControllerBase
{
    private readonly OrderService _orders;

    public RfqsController(AppDbContext db, UserManager<ApplicationUser> users, OrderService orders) : base(db, users)
        => _orders = orders;

    /// <param name="box">sent = RFQ tôi đã gửi (bên mua); received = RFQ gửi tới lô của tôi (bên bán)</param>
    public async Task<IActionResult> Index(string box = "sent")
    {
        var c = await CurrentCompanyAsync();
        var q = Db.Rfqs.Include(r => r.Lot).ThenInclude(l => l!.Images)
            .Include(r => r.Offers).Include(r => r.BuyerCompany).AsQueryable();
        q = box == "received" ? q.Where(r => r.Lot!.CompanyId == c.Id) : q.Where(r => r.BuyerCompanyId == c.Id);
        ViewBag.Box = box;
        ViewBag.Company = c;
        return View(await q.OrderByDescending(r => r.CreatedAt).ToListAsync());
    }

    public async Task<IActionResult> Create(int lotId)
    {
        var c = await CurrentCompanyAsync();
        if (RequireVerified(c) is { } r) return r;
        var lot = await Db.Lots.Include(l => l.Images).FirstOrDefaultAsync(l => l.Id == lotId && l.Status == LotStatus.Published);
        if (lot == null) return NotFound();
        if (lot.CompanyId == c.Id)
        {
            FlashError("Bạn không thể gửi RFQ cho lô hàng của chính mình.");
            return RedirectToAction("Details", "Lots", new { id = lotId });
        }
        return View(new RfqFormViewModel
        {
            LotId = lot.Id, Lot = lot, Quantity = lot.MinOrderQuantity, ProposedPrice = lot.UnitPrice, DeliveryRegion = c.Region
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RfqFormViewModel vm)
    {
        var c = await CurrentCompanyAsync();
        if (RequireVerified(c) is { } r) return r;
        var lot = await Db.Lots.Include(l => l.Images).FirstOrDefaultAsync(l => l.Id == vm.LotId && l.Status == LotStatus.Published);
        if (lot == null) return NotFound();

        if (lot.CompanyId == c.Id) ModelState.AddModelError("", "Không thể gửi RFQ cho lô của chính mình.");
        if (vm.Quantity > lot.RemainingQuantity)
            ModelState.AddModelError(nameof(vm.Quantity), $"Lô chỉ còn {lot.RemainingQuantity} {lot.Unit}.");
        if (vm.Quantity < lot.MinOrderQuantity && vm.Quantity != lot.RemainingQuantity)
            ModelState.AddModelError(nameof(vm.Quantity), $"Số lượng tối thiểu là {lot.MinOrderQuantity} {lot.Unit}.");
        if (vm.NeedBy.HasValue && vm.NeedBy.Value.Date < DateTime.Today)
            ModelState.AddModelError(nameof(vm.NeedBy), "Ngày cần hàng phải từ hôm nay trở đi.");
        if (!ModelState.IsValid)
        {
            vm.Lot = lot;
            return View(vm);
        }

        var rfq = new Rfq
        {
            LotId = lot.Id, BuyerCompanyId = c.Id, Quantity = vm.Quantity, ProposedPrice = vm.ProposedPrice,
            NeedBy = vm.NeedBy, DeliveryRegion = vm.DeliveryRegion, Note = vm.Note, Status = RfqStatus.Open
        };
        if (vm.ProposedPrice is > 0)
            rfq.Offers.Add(new Offer { By = OfferBy.Buyer, UnitPrice = vm.ProposedPrice.Value, Quantity = vm.Quantity, Message = vm.Note });
        Db.Rfqs.Add(rfq);
        await Db.SaveChangesAsync();
        Flash("Đã gửi yêu cầu báo giá. Bên bán sẽ phản hồi trong mục RFQ.");
        return RedirectToAction(nameof(Details), new { id = rfq.Id });
    }

    public async Task<IActionResult> Details(int id)
    {
        var (rfq, side) = await LoadForParty(id);
        if (rfq == null) return NotFound();
        ViewBag.Side = side;
        ViewBag.Order = await Db.Orders.FirstOrDefaultAsync(o => o.RfqId == id);
        return View(rfq);
    }

    /// <summary>Bên bán báo giá, hoặc một trong hai bên đưa ra đề xuất mới (trả giá).</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Offer(OfferFormViewModel vm)
    {
        var (rfq, side) = await LoadForParty(vm.RfqId);
        if (rfq == null) return NotFound();
        if (rfq.Status is not (RfqStatus.Open or RfqStatus.Negotiating))
        {
            FlashError("RFQ đã đóng, không thể gửi thêm đề xuất.");
            return RedirectToAction(nameof(Details), new { id = vm.RfqId });
        }
        if (!ModelState.IsValid || vm.Quantity > rfq.Lot!.RemainingQuantity)
        {
            FlashError(vm.Quantity > rfq.Lot!.RemainingQuantity
                ? $"Lô chỉ còn {rfq.Lot.RemainingQuantity} {rfq.Lot.Unit}."
                : "Đơn giá và số lượng phải lớn hơn 0.");
            return RedirectToAction(nameof(Details), new { id = vm.RfqId });
        }

        rfq.Offers.Add(new Offer
        {
            By = side, UnitPrice = vm.UnitPrice, Quantity = vm.Quantity, ValidUntil = vm.ValidUntil, Message = vm.Message
        });
        rfq.Status = RfqStatus.Negotiating;
        await Db.SaveChangesAsync();
        Flash(side == OfferBy.Seller ? "Đã gửi báo giá." : "Đã gửi đề xuất giá.");
        return RedirectToAction(nameof(Details), new { id = vm.RfqId });
    }

    /// <summary>Chấp nhận đề xuất mới nhất của BÊN KIA, tạo đơn giao dịch.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Accept(int id)
    {
        var (rfq, side) = await LoadForParty(id);
        if (rfq == null) return NotFound();
        var last = rfq.Offers.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id).FirstOrDefault();
        if (last == null || last.By == side || rfq.Status != RfqStatus.Negotiating)
        {
            FlashError("Chỉ có thể chấp nhận đề xuất mới nhất của bên kia.");
            return RedirectToAction(nameof(Details), new { id });
        }
        if (last.ValidUntil.HasValue && last.ValidUntil.Value.Date < DateTime.Today)
        {
            FlashError("Báo giá đã hết hiệu lực. Hãy đề nghị bên kia gửi lại.");
            return RedirectToAction(nameof(Details), new { id });
        }

        try
        {
            var buyer = rfq.BuyerCompany!;
            var order = _orders.Create(rfq.Lot!, buyer, last.Quantity, last.UnitPrice, rfq.Id, CurrentUserName);
            rfq.Status = RfqStatus.Accepted;
            await Db.SaveChangesAsync();
            Flash("Hai bên đã chốt giao dịch. Bên mua vui lòng đặt cọc theo hướng dẫn.");
            return RedirectToAction("Details", "Orders", new { id = order.Id });
        }
        catch (InvalidOperationException ex)
        {
            FlashError(ex.Message);
            return RedirectToAction(nameof(Details), new { id });
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Close(int id)
    {
        var (rfq, side) = await LoadForParty(id);
        if (rfq == null) return NotFound();
        if (rfq.Status is RfqStatus.Open or RfqStatus.Negotiating)
        {
            rfq.Status = side == OfferBy.Seller ? RfqStatus.Rejected : RfqStatus.Cancelled;
            await Db.SaveChangesAsync();
            Flash(side == OfferBy.Seller ? "Đã từ chối RFQ." : "Đã hủy RFQ.");
        }
        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>Tải RFQ nếu doanh nghiệp hiện tại là bên mua hoặc bên bán của RFQ đó.</summary>
    private async Task<(Rfq? rfq, OfferBy side)> LoadForParty(int id)
    {
        var c = await CurrentCompanyAsync();
        var rfq = await Db.Rfqs
            .Include(r => r.Lot).ThenInclude(l => l!.Images)
            .Include(r => r.Lot).ThenInclude(l => l!.Company)
            .Include(r => r.BuyerCompany)
            .Include(r => r.Offers)
            .FirstOrDefaultAsync(r => r.Id == id);
        if (rfq == null) return (null, OfferBy.Buyer);
        if (rfq.BuyerCompanyId == c.Id) return (rfq, OfferBy.Buyer);
        if (rfq.Lot!.CompanyId == c.Id) return (rfq, OfferBy.Seller);
        return (null, OfferBy.Buyer);
    }
}
