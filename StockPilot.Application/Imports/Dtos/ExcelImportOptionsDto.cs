namespace StockPilot.Application.Imports.Dtos;

public class ExcelImportOptionsDto
{
    public bool UpdateExisting { get; set; }
    public bool SkipDuplicates { get; set; }
    public bool StopOnFirstError { get; set; } = true;
    public bool DryRun { get; set; }
}
