using System.ComponentModel.DataAnnotations;

namespace StockBridge.Models;

public class Category
{
    public int Id { get; set; }

    [Required, StringLength(100), Display(Name = "Tên ngành hàng")]
    public string Name { get; set; } = "";

    [StringLength(300), Display(Name = "Mô tả")]
    public string? Description { get; set; }

    /// <summary>Tên icon Bootstrap Icons, VD: bi-box-seam.</summary>
    [StringLength(50), Display(Name = "Icon")]
    public string Icon { get; set; } = "bi-box-seam";

    public ICollection<Lot> Lots { get; set; } = new List<Lot>();
}
