namespace StockPilot.Application.Imports.Dtos;

public class ImportExecutionResultDto
{
    public int TotalRows { get; set; }
    public int ImportedRows { get; set; }
    public int UpdatedRows { get; set; }
    public int SkippedRows { get; set; }
    public int FailedRows { get; set; }
    public IReadOnlyList<ImportErrorDto> Errors { get; set; } = [];
    public string? ErrorReportFileName { get; set; }
    public byte[]? ErrorReportBytes { get; set; }
}
