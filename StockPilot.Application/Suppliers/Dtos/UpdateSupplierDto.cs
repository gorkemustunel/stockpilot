using System.ComponentModel.DataAnnotations;

namespace StockPilot.Application.Suppliers.Dtos;

public class UpdateSupplierDto
{
    [Required(ErrorMessage = "Tedarikci kimligi zorunludur.")]
    public int Id { get; set; }

    [Required(ErrorMessage = "Firma adi zorunludur.")]
    [StringLength(150, ErrorMessage = "Firma adi en fazla 150 karakter olabilir.")]
    public string CompanyName { get; set; } = string.Empty;

    [StringLength(100, ErrorMessage = "Yetkili kisi en fazla 100 karakter olabilir.")]
    public string? ContactName { get; set; }

    [StringLength(30, ErrorMessage = "Telefon en fazla 30 karakter olabilir.")]
    public string? Phone { get; set; }

    [StringLength(150, ErrorMessage = "E-posta en fazla 150 karakter olabilir.")]
    [EmailAddress(ErrorMessage = "Gecerli bir e-posta adresi girin.")]
    public string? Email { get; set; }

    [StringLength(50, ErrorMessage = "Vergi numarasi en fazla 50 karakter olabilir.")]
    public string? TaxNumber { get; set; }

    [StringLength(500, ErrorMessage = "Adres en fazla 500 karakter olabilir.")]
    public string? Address { get; set; }

    public bool IsActive { get; set; } = true;
}
