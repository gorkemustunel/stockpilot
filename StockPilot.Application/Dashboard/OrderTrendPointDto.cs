namespace StockPilot.Application.Dashboard;

public class OrderTrendPointDto
{
    public DateTime Date { get; set; }
    public int OrderCount { get; set; }
    public decimal TotalAmount { get; set; }
}
