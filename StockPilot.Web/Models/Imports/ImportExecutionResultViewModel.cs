using StockPilot.Application.Imports.Dtos;

namespace StockPilot.Web.Models.Imports;

public class ImportExecutionResultViewModel
{
    public ImportExecutionResultDto Result { get; set; } = new();
}
