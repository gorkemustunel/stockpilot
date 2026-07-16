using StockPilot.Application.Imports.Enums;

namespace StockPilot.Application.Imports.Dtos;

public class ImportRowResultDto
{
    public int RowNumber { get; set; }
    public ImportRowStatus Status { get; set; }
    public string Identifier { get; set; } = string.Empty;
    public IReadOnlyList<string> Messages { get; set; } = [];
}
