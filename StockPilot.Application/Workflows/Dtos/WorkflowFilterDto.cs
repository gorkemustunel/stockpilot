namespace StockPilot.Application.Workflows.Dtos;

public class WorkflowFilterDto
{
    public string? SearchTerm { get; set; }
    public string? EntityName { get; set; }
    public string? Priority { get; set; }
    public string? Status { get; set; }
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
