using System.ComponentModel.DataAnnotations;

namespace StockPilot.Application.Warehouses.Dtos;

public class UpdateWarehouseDto
{
    [Required(ErrorMessage = "Depo kimligi zorunludur.")]
    public int Id { get; set; }

    [Required(ErrorMessage = "Depo adi zorunludur.")]
    [StringLength(100, ErrorMessage = "Depo adi en fazla 100 karakter olabilir.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Depo kodu zorunludur.")]
    [StringLength(50, ErrorMessage = "Depo kodu en fazla 50 karakter olabilir.")]
    public string Code { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Adres en fazla 500 karakter olabilir.")]
    public string? Address { get; set; }

    public bool IsActive { get; set; } = true;
}
