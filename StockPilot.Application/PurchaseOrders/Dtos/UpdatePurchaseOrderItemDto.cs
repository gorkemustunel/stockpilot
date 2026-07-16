using System.ComponentModel.DataAnnotations;

namespace StockPilot.Application.PurchaseOrders.Dtos;

public class UpdatePurchaseOrderItemDto : IValidatableObject
{
    private const decimal MaxUnitPrice = 9999999999999999.99m;

    public int? Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Urun secimi zorunludur.")]
    public int ProductId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Miktar 0'dan buyuk olmalidir.")]
    public int Quantity { get; set; }

    public decimal UnitPrice { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (UnitPrice < 0)
        {
            yield return new ValidationResult("Birim fiyat 0 veya daha buyuk olmalidir.", [nameof(UnitPrice)]);
        }

        if (UnitPrice > MaxUnitPrice)
        {
            yield return new ValidationResult("Birim fiyat decimal sinirini asiyor.", [nameof(UnitPrice)]);
        }
    }
}
