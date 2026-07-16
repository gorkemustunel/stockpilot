using System.ComponentModel.DataAnnotations;

namespace StockPilot.Application.Products.Dtos;

public class UpdateProductDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Urun kaydi bulunamadi.")]
    public int Id { get; set; }

    [Required(ErrorMessage = "SKU alani zorunludur.")]
    [StringLength(50, ErrorMessage = "SKU en fazla 50 karakter olabilir.")]
    public string SKU { get; set; } = string.Empty;

    [StringLength(50, ErrorMessage = "Barkod en fazla 50 karakter olabilir.")]
    public string? Barcode { get; set; }

    [Required(ErrorMessage = "Urun adi zorunludur.")]
    [StringLength(100, ErrorMessage = "Urun adi en fazla 100 karakter olabilir.")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Aciklama en fazla 500 karakter olabilir.")]
    public string? Description { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Kategori secimi zorunludur.")]
    public int CategoryId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Marka secimi zorunludur.")]
    public int BrandId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Tedarikci secimi zorunludur.")]
    public int SupplierId { get; set; }

    public byte[] RowVersion { get; set; } = [];

    [Range(typeof(decimal), "0", "79228162514264337593543950335", ErrorMessage = "Alis fiyati 0 veya daha buyuk olmalidir.")]
    public decimal PurchasePrice { get; set; }

    [Range(typeof(decimal), "0", "79228162514264337593543950335", ErrorMessage = "Satis fiyati 0 veya daha buyuk olmalidir.")]
    public decimal SalePrice { get; set; }

    [Range(typeof(decimal), "0", "79228162514264337593543950335", ErrorMessage = "KDV orani 0 veya daha buyuk olmalidir.")]
    public decimal VatRate { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Kritik stok seviyesi 0 veya daha buyuk olmalidir.")]
    public int CriticalStockLevel { get; set; }

    public bool IsActive { get; set; } = true;
}
