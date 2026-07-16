using StockPilot.Application.Imports.Enums;

namespace StockPilot.Application.Imports.Dtos;

public class ImportPreviewDto
{
    public ImportType ImportType { get; set; }
    public string FileName { get; set; } = string.Empty;
    public int TotalRows { get; set; }
    public int ValidRows { get; set; }
    public int WarningRows { get; set; }
    public int ErrorRows { get; set; }
    public IReadOnlyList<ImportRowResultDto> Rows { get; set; } = [];
    public IReadOnlyList<ImportErrorDto> Errors { get; set; } = [];
    public string ImportToken { get; set; } = string.Empty;
}
