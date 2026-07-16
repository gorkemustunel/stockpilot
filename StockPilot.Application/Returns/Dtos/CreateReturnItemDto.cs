using System.ComponentModel.DataAnnotations;

namespace StockPilot.Application.Returns.Dtos;

public class CreateReturnItemDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Gecerli bir siparis kalemi secilmelidir.")]
    public int OrderItemId { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = "Iade miktari 0 veya daha buyuk olmalidir.")]
    public int Quantity { get; set; }
}
