using System.ComponentModel.DataAnnotations;
using StockPilot.Domain.Enums;

namespace StockPilot.Application.Returns.Dtos;

public class UpdateReturnItemConditionDto
{
    [Required]
    public int ReturnItemId { get; set; }

    [Required]
    public ProductCondition ProductCondition { get; set; }
}
