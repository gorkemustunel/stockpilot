namespace StockPilot.Application.GlobalSearch.Dtos;

public class GlobalSearchResponseDto
{
    public string Query { get; set; } = string.Empty;
    public int TotalCount { get; set; }
    public IReadOnlyList<GlobalSearchGroupDto> Groups { get; set; } = [];
    public IReadOnlyList<QuickActionDto> QuickActions { get; set; } = [];
}
