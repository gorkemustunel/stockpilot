using System.ComponentModel.DataAnnotations;

namespace StockPilot.Application.Orders.Dtos;

public class UpdateOrderDto
{
    [Required]
    public int Id { get; set; }

    public byte[] RowVersion { get; set; } = [];

    [Required(ErrorMessage = "Musteri adi zorunludur.")]
    [StringLength(100, ErrorMessage = "Musteri adi en fazla 100 karakter olabilir.")]
    public string CustomerName { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Aciklama en fazla 500 karakter olabilir.")]
    public string? Description { get; set; }

    public List<UpdateOrderItemDto> Items { get; set; } = [];
}
