using System.ComponentModel.DataAnnotations;

namespace StockPilot.Application.Settings.Dtos;

public class CompanySettingDto
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Sirket adi zorunludur.")]
    [StringLength(150, ErrorMessage = "Sirket adi en fazla 150 karakter olabilir.")]
    [Display(Name = "Sirket Adi")]
    public string CompanyName { get; set; } = string.Empty;

    [StringLength(50, ErrorMessage = "Vergi numarasi en fazla 50 karakter olabilir.")]
    [Display(Name = "Vergi Numarasi")]
    public string? TaxNumber { get; set; }

    [StringLength(100, ErrorMessage = "Vergi dairesi en fazla 100 karakter olabilir.")]
    [Display(Name = "Vergi Dairesi")]
    public string? TaxOffice { get; set; }

    [StringLength(30, ErrorMessage = "Telefon en fazla 30 karakter olabilir.")]
    [Display(Name = "Telefon")]
    public string? Phone { get; set; }

    [StringLength(150, ErrorMessage = "E-posta en fazla 150 karakter olabilir.")]
    [EmailAddress(ErrorMessage = "Gecerli bir e-posta adresi girin.")]
    [Display(Name = "E-Posta")]
    public string? Email { get; set; }

    [StringLength(500, ErrorMessage = "Adres en fazla 500 karakter olabilir.")]
    [Display(Name = "Adres")]
    public string? Address { get; set; }

    [Required(ErrorMessage = "Para birimi zorunludur.")]
    [StringLength(10, ErrorMessage = "Para birimi en fazla 10 karakter olabilir.")]
    [Display(Name = "Para Birimi")]
    public string CurrencyCode { get; set; } = "TRY";

    [Range(0, 100, ErrorMessage = "Varsayilan KDV orani 0 ile 100 arasinda olmalidir.")]
    [Display(Name = "Varsayilan KDV Orani")]
    public decimal DefaultVatRate { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Varsayilan kritik stok seviyesi negatif olamaz.")]
    [Display(Name = "Varsayilan Kritik Stok Seviyesi")]
    public int DefaultCriticalStockLevel { get; set; }

    public string? RowVersion { get; set; }
}
