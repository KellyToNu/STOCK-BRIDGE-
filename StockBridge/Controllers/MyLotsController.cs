using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;
using StockBridge.Services;
using StockBridge.ViewModels;

namespace StockBridge.Controllers;

/// <summary>Bên bán: đăng và quản lý lô hàng của mình.</summary>
public class MyLotsController : BusinessControllerBase
{
    private readonly FileStorage _files;

    public MyLotsController(AppDbContext db, UserManager<ApplicationUser> users, FileStorage files) : base(db, users)
        => _files = files;

    public async Task<IActionResult> Index(LotStatus? status)
    {
        var c = await CurrentCompanyAsync();
        var q = Db.Lots.Include(l => l.Category).Include(l => l.Images).Where(l => l.CompanyId == c.Id);
        if (status.HasValue) q = q.Where(l => l.Status == status);
        ViewBag.Status = status;
        ViewBag.Company = c;
        ViewBag.RfqCounts = await Db.Rfqs.Where(r => r.Lot!.CompanyId == c.Id)
            .GroupBy(r => r.LotId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count);
        return View(await q.OrderByDescending(l => l.UpdatedAt).ToListAsync());
    }

    /// <summary>Nhà cung cấp phải khai báo tài khoản ngân hàng để nhận lại tiền cọc trước khi đăng / gửi duyệt lô.</summary>
    private IActionResult? RequirePayoutAccount(Company c)
    {
        if (c.HasPayoutAccount) return null;
        FlashError("Vui lòng khai báo tài khoản ngân hàng nhận lại tiền cọc (ngân hàng, số tài khoản, chủ tài khoản) trước khi đăng lô hàng.");
        return Redirect(Url.Action("Profile", "Company") + "#payout");
    }

    public async Task<IActionResult> Create()
    {
        var c = await CurrentCompanyAsync();
        if (RequireVerified(c) is { } r) return r;
        if (!c.CanSell)
        {
            FlashError("Hãy bật vai trò \"Đăng bán hàng tồn\" trong hồ sơ doanh nghiệp.");
            return RedirectToAction("Profile", "Company");
        }
        if (RequirePayoutAccount(c) is { } p) return p;
        await LoadCategories();
        return View("Form", new LotFormViewModel { Region = c.Region });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(LotFormViewModel vm)
    {
        var c = await CurrentCompanyAsync();
        if (RequireVerified(c) is { } r) return r;
        if (!vm.SaveAsDraft && RequirePayoutAccount(c) is { } p) return p;
        Validate(vm, isNew: true);
        if (!ModelState.IsValid)
        {
            await LoadCategories();
            return View("Form", vm);
        }

        var lot = new Lot
        {
            Code = OrderService.NewCode("LH"),
            CompanyId = c.Id,
            RemainingQuantity = vm.Quantity,
            Status = vm.SaveAsDraft ? LotStatus.Draft : LotStatus.PendingReview
        };
        Map(vm, lot);
        Db.Lots.Add(lot);
        await SaveFiles(vm, lot);
        await Db.SaveChangesAsync();

        Flash(vm.SaveAsDraft ? "Đã lưu nháp lô hàng." : "Đã gửi lô hàng để quản trị viên kiểm duyệt.");
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var lot = await FindMine(id);
        if (lot == null) return NotFound();
        if (!CanEdit(lot))
        {
            FlashError("Lô đang có giao dịch hoặc đã bán hết, không thể sửa. Hãy ẩn lô nếu cần.");
            return RedirectToAction(nameof(Index));
        }

        await LoadCategories();
        var vm = new LotFormViewModel
        {
            Id = lot.Id, Title = lot.Title, CategoryId = lot.CategoryId, Description = lot.Description,
            Quantity = lot.Quantity, Unit = lot.Unit, MinOrderQuantity = lot.MinOrderQuantity, UnitPrice = lot.UnitPrice,
            Condition = lot.Condition, ExpiryDate = lot.ExpiryDate, Origin = lot.Origin,
            WarehouseLocation = lot.WarehouseLocation, Region = lot.Region, DeliveryTerms = lot.DeliveryTerms,
            ExistingImages = lot.Images.ToList(), ExistingDocuments = lot.Documents.ToList()
        };
        return View("Form", vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, LotFormViewModel vm)
    {
        var lot = await FindMine(id);
        if (lot == null) return NotFound();
        if (!CanEdit(lot)) return RedirectToAction(nameof(Index));
        if (!vm.SaveAsDraft && RequirePayoutAccount(await CurrentCompanyAsync()) is { } p) return p;

        Validate(vm, isNew: false, existingImages: lot.Images.Count);
        if (!ModelState.IsValid)
        {
            await LoadCategories();
            vm.Id = id;
            vm.ExistingImages = lot.Images.ToList();
            vm.ExistingDocuments = lot.Documents.ToList();
            return View("Form", vm);
        }

        Map(vm, lot);
        lot.RemainingQuantity = vm.Quantity;
        // Sửa lô đã công khai thì phải duyệt lại
        lot.Status = vm.SaveAsDraft ? LotStatus.Draft : LotStatus.PendingReview;
        lot.ReviewNote = null;
        await SaveFiles(vm, lot);
        await Db.SaveChangesAsync();
        Flash(vm.SaveAsDraft ? "Đã lưu nháp." : "Đã cập nhật và gửi duyệt lại.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Submit(int id)
    {
        var lot = await FindMine(id);
        if (lot == null) return NotFound();
        if (lot.Status is LotStatus.Draft or LotStatus.Rejected)
        {
            if (RequirePayoutAccount(await CurrentCompanyAsync()) is { } p) return p;
            if (!lot.Images.Any())
            {
                FlashError("Cần ít nhất 1 ảnh thực tế trước khi gửi duyệt.");
                return RedirectToAction(nameof(Edit), new { id });
            }
            lot.Status = LotStatus.PendingReview;
            await Db.SaveChangesAsync();
            Flash("Đã gửi duyệt.");
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleHidden(int id)
    {
        var lot = await FindMine(id);
        if (lot == null) return NotFound();
        if (lot.Status == LotStatus.Published) lot.Status = LotStatus.Hidden;
        else if (lot.Status == LotStatus.Hidden) lot.Status = LotStatus.Published;
        lot.UpdatedAt = DateTime.Now;
        await Db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var lot = await FindMine(id);
        if (lot == null) return NotFound();
        if (await Db.Rfqs.AnyAsync(r => r.LotId == id) || await Db.Orders.AnyAsync(o => o.LotId == id))
        {
            FlashError("Lô đã có RFQ hoặc giao dịch nên không thể xóa. Hãy ẩn lô thay vì xóa.");
            return RedirectToAction(nameof(Index));
        }
        Db.LotImages.RemoveRange(lot.Images);
        Db.LotDocuments.RemoveRange(lot.Documents);
        Db.Lots.Remove(lot);
        await Db.SaveChangesAsync();
        Flash("Đã xóa lô hàng.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteImage(int id, int imageId)
    {
        var lot = await FindMine(id);
        var img = lot?.Images.FirstOrDefault(i => i.Id == imageId);
        if (img != null && CanEdit(lot!))
        {
            Db.LotImages.Remove(img);
            await Db.SaveChangesAsync();
        }
        return RedirectToAction(nameof(Edit), new { id });
    }

    // ---------- helpers ----------

    private async Task<Lot?> FindMine(int id)
    {
        var c = await CurrentCompanyAsync();
        return await Db.Lots.Include(l => l.Images).Include(l => l.Documents)
            .FirstOrDefaultAsync(l => l.Id == id && l.CompanyId == c.Id);
    }

    private bool CanEdit(Lot lot) =>
        lot.Status is LotStatus.Draft or LotStatus.PendingReview or LotStatus.Rejected or LotStatus.Hidden or LotStatus.Published
        && !Db.Orders.Any(o => o.LotId == lot.Id && o.Status != OrderStatus.Cancelled);

    private void Validate(LotFormViewModel vm, bool isNew, int existingImages = 0)
    {
        if (vm.MinOrderQuantity > vm.Quantity)
            ModelState.AddModelError(nameof(vm.MinOrderQuantity), "MOQ không được lớn hơn tổng số lượng.");
        if (vm.Condition == LotCondition.NearExpiry && vm.ExpiryDate == null)
            ModelState.AddModelError(nameof(vm.ExpiryDate), "Hàng cận hạn phải nhập hạn sử dụng.");
        if (vm.ExpiryDate.HasValue && vm.ExpiryDate.Value.Date <= DateTime.Today)
            ModelState.AddModelError(nameof(vm.ExpiryDate), "Hàng đã hết hạn sử dụng không được đăng bán.");
        var newImages = vm.Images?.Count(f => f.Length > 0) ?? 0;
        if (!vm.SaveAsDraft && existingImages + newImages == 0)
            ModelState.AddModelError(nameof(vm.Images), "Cần ít nhất 1 ảnh thực tế của lô hàng.");
        foreach (var f in (vm.Images ?? new()).Concat(vm.Documents ?? new()))
            if (FileStorage.Validate(f) is { } err && f.Length > 0)
                ModelState.AddModelError(nameof(vm.Images), $"{f.FileName}: {err}");
    }

    private static void Map(LotFormViewModel vm, Lot lot)
    {
        lot.Title = vm.Title.Trim();
        lot.CategoryId = vm.CategoryId;
        lot.Description = vm.Description;
        lot.Quantity = vm.Quantity;
        lot.Unit = vm.Unit.Trim();
        lot.MinOrderQuantity = vm.MinOrderQuantity;
        lot.UnitPrice = vm.UnitPrice;
        lot.Condition = vm.Condition;
        lot.ExpiryDate = vm.ExpiryDate;
        lot.Origin = vm.Origin;
        lot.WarehouseLocation = vm.WarehouseLocation;
        lot.Region = vm.Region;
        lot.DeliveryTerms = vm.DeliveryTerms;
        lot.UpdatedAt = DateTime.Now;
    }

    private async Task SaveFiles(LotFormViewModel vm, Lot lot)
    {
        foreach (var f in vm.Images ?? new())
            if (f.Length > 0) lot.Images.Add(new LotImage { FilePath = await _files.SaveAsync(f, "lots") });
        foreach (var f in vm.Documents ?? new())
            if (f.Length > 0)
                lot.Documents.Add(new LotDocument
                {
                    Title = Path.GetFileNameWithoutExtension(f.FileName), FilePath = await _files.SaveAsync(f, "lot-docs")
                });
    }

    private async Task LoadCategories() =>
        ViewBag.Categories = new SelectList(await Db.Categories.OrderBy(c => c.Name).ToListAsync(), "Id", "Name");
}
