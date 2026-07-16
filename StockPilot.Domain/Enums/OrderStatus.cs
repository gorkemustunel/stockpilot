namespace StockPilot.Domain.Enums;

public enum OrderStatus
{
    New = 1,
    Preparing = 2,
    Packed = 3,
    Shipped = 4,
    Delivered = 5,
    Cancelled = 6,
    Returned = 7
}
