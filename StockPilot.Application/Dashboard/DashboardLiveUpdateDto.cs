using StockPilot.Application.Audits.Dtos;

namespace StockPilot.Application.Dashboard;

public class DashboardLiveUpdateDto
{
    public string EventType { get; set; } = string.Empty;
    public int? OnlineUsersCount { get; set; }
    public DashboardToastDto? Toast { get; set; }
    public IReadOnlyList<DashboardKpiDeltaDto> KpiDeltas { get; set; } = [];
    public IReadOnlyList<DashboardChartDeltaDto> ChartDeltas { get; set; } = [];
    public IReadOnlyList<AuditActivityDto> Activities { get; set; } = [];
}
