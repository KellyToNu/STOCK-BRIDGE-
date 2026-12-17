using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StockBridge.Data;
using StockBridge.Models;

namespace StockBridge.Areas.Admin.Controllers;

public class CategoriesController : AdminControllerBase
{
    public CategoriesController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index()
    {
        ViewBag.Counts = await Db.Lots.GroupBy(l => l.CategoryId).Select(g => new { g.Key, C = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.C);
        return View(await Db.Categories.OrderBy(c => c.Name).ToListAsync());
    }

    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return View(new Category());
        var c = await Db.Categories.FindAsync(id);
        return c == null ? NotFound() : View(c);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(Category form)
    {
        ModelState.Remove(nameof(Category.Lots));
        if (!ModelState.IsValid) return View(form);
        if (form.Id == 0) Db.Categories.Add(form);
        else Db.Categories.Update(form);
        await Db.SaveChangesAsync();
        Flash("Đã lưu ngành hàng.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        if (await Db.Lots.AnyAsync(l => l.CategoryId == id))
        {
            FlashError("Ngành hàng đang có lô hàng, không thể xóa.");
            return RedirectToAction(nameof(Index));
        }
        var c = await Db.Categories.FindAsync(id);
        if (c != null)
        {
            Db.Categories.Remove(c);
            await Db.SaveChangesAsync();
            Flash("Đã xóa ngành hàng.");
        }
        return RedirectToAction(nameof(Index));
    }
}
