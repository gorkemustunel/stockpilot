namespace StockPilot.Application.Reports.Dtos;

public class ReturnReportRowDto
{
    public int ReturnHeaderId { get; set; }
    public string ReturnNo { get; set; } = string.Empty;
    public string OrderNumber { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int ItemCount { get; set; }
    public int TotalQuantity { get; set; }
    public DateTime CreatedDate { get; set; }
}
