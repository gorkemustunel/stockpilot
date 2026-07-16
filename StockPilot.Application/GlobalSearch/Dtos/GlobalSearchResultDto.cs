namespace StockPilot.Application.GlobalSearch.Dtos;

public class GlobalSearchResultDto
{
    public string Type { get; set; } = string.Empty;
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Icon { get; set; } = string.Empty;
    public string? Url { get; set; }
    public string? BadgeText { get; set; }
    public string? BadgeVariant { get; set; }
    public int? SearchScore { get; set; }
}
