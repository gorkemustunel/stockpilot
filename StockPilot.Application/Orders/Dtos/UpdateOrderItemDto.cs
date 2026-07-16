using System.ComponentModel.DataAnnotations;

namespace StockPilot.Application.Orders.Dtos;

public class UpdateOrderItemDto
{
    public int? Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Urun secimi zorunludur.")]
    public int ProductId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Miktar 0'dan buyuk olmalidir.")]
    public int Quantity { get; set; }

    [Range(typeof(decimal), "0", "79228162514264337593543950335", ErrorMessage = "Birim fiyat 0 veya daha buyuk olmalidir.")]
    public decimal UnitPrice { get; set; }

    public string ProductDisplayName { get; set; } = string.Empty;
    public bool IsProductSelectable { get; set; } = true;
}
