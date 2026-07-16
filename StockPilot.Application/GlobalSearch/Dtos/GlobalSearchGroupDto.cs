namespace StockPilot.Application.GlobalSearch.Dtos;

public class GlobalSearchGroupDto
{
    public string Key { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public IReadOnlyList<GlobalSearchResultDto> Results { get; set; } = [];
}
