using StockPilot.Application.Imports.Enums;

namespace StockPilot.Application.Imports.Dtos;

public class ImportErrorDto
{
    public int RowNumber { get; set; }
    public string Identifier { get; set; } = string.Empty;
    public ImportRowStatus Status { get; set; } = ImportRowStatus.Error;
    public string ColumnName { get; set; } = string.Empty;
    public string ErrorCode { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
}
