using System.ComponentModel.DataAnnotations;

namespace StockPilot.Application.Orders.Dtos;

public class ChangeOrderStatusDto
{
    [Required]
    public int OrderId { get; set; }

    [Required(ErrorMessage = "Yeni siparis durumu zorunludur.")]
    public string NewStatus { get; set; } = string.Empty;

    public byte[] RowVersion { get; set; } = [];

    [StringLength(500, ErrorMessage = "Not alani en fazla 500 karakter olabilir.")]
    public string? Note { get; set; }
}
