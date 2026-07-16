using System.ComponentModel.DataAnnotations;
using StockPilot.Domain.Enums;

namespace StockPilot.Application.StockMovements.Dtos;

public class CreateStockMovementDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Urun secimi zorunludur.")]
    public int ProductId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Depo secimi zorunludur.")]
    public int WarehouseId { get; set; }

    [Required(ErrorMessage = "Hareket turu secimi zorunludur.")]
    public StockMovementType? MovementType { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Miktar 0 veya daha buyuk olmalidir.")]
    public int Quantity { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Hedef stok miktari 0 veya daha buyuk olmalidir.")]
    public int? TargetQuantity { get; set; }

    [StringLength(500, ErrorMessage = "Aciklama en fazla 500 karakter olabilir.")]
    public string? Description { get; set; }

    [StringLength(100, ErrorMessage = "Referans no en fazla 100 karakter olabilir.")]
    public string? ReferenceNo { get; set; }

    [Required(ErrorMessage = "Hareket tarihi zorunludur.")]
    public DateTime? MovementDate { get; set; }
}
