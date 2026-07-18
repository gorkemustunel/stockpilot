using StockPilot.Domain.Common.Entities;

namespace StockPilot.Domain.Entities;

public class CompanySetting : BaseEntity
{
    public string CompanyName { get; set; } = string.Empty;
    public string? TaxNumber { get; set; }
    public string? TaxOffice { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string CurrencyCode { get; set; } = "TRY";
    public decimal DefaultVatRate { get; set; }
    public int DefaultCriticalStockLevel { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
