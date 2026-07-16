using System.ComponentModel.DataAnnotations;

namespace StockPilot.Application.PurchaseOrders.Dtos;

public class UpdatePurchaseOrderDto : IValidatableObject
{
    [Required]
    public int Id { get; set; }

    public byte[] RowVersion { get; set; } = [];

    [Range(1, int.MaxValue, ErrorMessage = "Tedarikci secimi zorunludur.")]
    public int SupplierId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Depo secimi zorunludur.")]
    public int WarehouseId { get; set; }

    [Required(ErrorMessage = "Siparis tarihi zorunludur.")]
    public DateTime OrderDate { get; set; }

    public DateTime? ExpectedDeliveryDate { get; set; }

    [StringLength(1000, ErrorMessage = "Notlar en fazla 1000 karakter olabilir.")]
    public string? Notes { get; set; }

    public List<UpdatePurchaseOrderItemDto> Items { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (ExpectedDeliveryDate.HasValue && ExpectedDeliveryDate.Value.Date < OrderDate.Date)
        {
            yield return new ValidationResult(
                "Beklenen teslim tarihi siparis tarihinden once olamaz.",
                [nameof(ExpectedDeliveryDate)]);
        }

        if (Items.Count == 0)
        {
            yield return new ValidationResult(
                "Satin alma siparisinde en az 1 urun kalemi bulunmalidir.",
                [nameof(Items)]);
        }
    }
}
