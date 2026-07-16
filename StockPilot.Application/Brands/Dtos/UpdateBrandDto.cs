using System.ComponentModel.DataAnnotations;

namespace StockPilot.Application.Brands.Dtos;

public class UpdateBrandDto
{
    [Required(ErrorMessage = "Marka kimligi zorunludur.")]
    public int Id { get; set; }

    [Required(ErrorMessage = "Marka adi zorunludur.")]
    [StringLength(100, ErrorMessage = "Marka adi en fazla 100 karakter olabilir.")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Aciklama en fazla 500 karakter olabilir.")]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;
}
