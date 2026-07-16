using StockPilot.Application.Imports.Dtos;

namespace StockPilot.Web.Models.Imports;

public class ImportPreviewViewModel
{
    public ImportPreviewDto Preview { get; set; } = new();
    public ExcelImportOptionsDto Options { get; set; } = new();
}
