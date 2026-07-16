using System.ComponentModel.DataAnnotations;
using StockPilot.Domain.Enums;

namespace StockPilot.Application.Workflows.Dtos;

public class StockAdjustmentWorkflowPayloadDto
{
    [Range(1, int.MaxValue)]
    public int ProductId { get; set; }

    [Range(1, int.MaxValue)]
    public int WarehouseId { get; set; }

    [Range(0, int.MaxValue)]
    public int? TargetQuantity { get; set; }

    public StockMovementType MovementType { get; set; } = StockMovementType.Adjustment;

    [StringLength(500)]
    public string? Description { get; set; }

    [StringLength(100)]
    public string? ReferenceNo { get; set; }

    public DateTime MovementDate { get; set; }
}
