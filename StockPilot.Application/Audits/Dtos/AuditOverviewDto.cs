namespace StockPilot.Application.Audits.Dtos;

public class AuditOverviewDto
{
    public int TodayOperationCount { get; set; }
    public int Last24HourOperationCount { get; set; }
    public string MostActiveUser { get; set; } = "-";
    public string MostChangedModule { get; set; } = "-";
}
