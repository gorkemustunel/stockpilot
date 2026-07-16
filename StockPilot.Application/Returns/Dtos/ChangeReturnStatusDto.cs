using System.ComponentModel.DataAnnotations;
using StockPilot.Domain.Enums;

namespace StockPilot.Application.Returns.Dtos;

public class ChangeReturnStatusDto
{
    [Required]
    public int ReturnHeaderId { get; set; }

    public byte[] RowVersion { get; set; } = [];

    [Required]
    public ReturnStatus NewStatus { get; set; }

    [MaxLength(500)]
    public string? Note { get; set; }
}
