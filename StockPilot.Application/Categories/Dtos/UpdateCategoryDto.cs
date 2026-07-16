using System.ComponentModel.DataAnnotations;

namespace StockPilot.Application.Categories.Dtos;

public class UpdateCategoryDto
{
    [Required(ErrorMessage = "Kategori kimligi zorunludur.")]
    public int Id { get; set; }

    [Required(ErrorMessage = "Kategori adi zorunludur.")]
    [StringLength(100, ErrorMessage = "Kategori adi en fazla 100 karakter olabilir.")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Aciklama en fazla 500 karakter olabilir.")]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;
}
