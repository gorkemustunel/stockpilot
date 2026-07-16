namespace StockPilot.Application.Returns.Dtos;

public class ReturnListDto
{
    public int Id { get; set; }
    public string ReturnNo { get; set; } = string.Empty;
    public string OrderNo { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int ItemCount { get; set; }
    public int TotalQuantity { get; set; }
    public DateTime CreatedDate { get; set; }
}
