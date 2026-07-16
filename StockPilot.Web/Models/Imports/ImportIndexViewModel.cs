namespace StockPilot.Web.Models.Imports;

public class ImportIndexViewModel
{
    public bool CanAccessProductImport { get; set; }
    public bool CanAccessSupplierImport { get; set; }
    public bool CanAccessStockImport { get; set; }
    public bool CanAccessProductExport { get; set; }
    public bool CanAccessStockExport { get; set; }
}
