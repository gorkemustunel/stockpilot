using StockPilot.Domain.Enums;

namespace StockPilot.Application.StockMovements;

public static class StockMovementTypeDisplayHelper
{
    public static string GetDisplayName(StockMovementType movementType)
    {
        return movementType switch
        {
            StockMovementType.In => "Stok Girisi",
            StockMovementType.Out => "Stok Cikisi",
            StockMovementType.Adjustment => "Duzeltme",
            StockMovementType.ReturnIn => "Iade Girisi",
            StockMovementType.DamageOut => "Hasar Cikisi",
            _ => movementType.ToString()
        };
    }

    public static int? GetSignedQuantity(StockMovementType movementType, int quantity)
    {
        return movementType switch
        {
            StockMovementType.In or StockMovementType.ReturnIn => quantity,
            StockMovementType.Out or StockMovementType.DamageOut => -quantity,
            _ => null
        };
    }
}
