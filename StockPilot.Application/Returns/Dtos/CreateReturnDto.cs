using System.ComponentModel.DataAnnotations;

namespace StockPilot.Application.Returns.Dtos;

public class CreateReturnDto
{
    [Range(1, int.MaxValue, ErrorMessage = "Teslim edilmis bir siparis secmelisiniz.")]
    public int OrderId { get; set; }

    [StringLength(500, ErrorMessage = "Iade aciklamasi en fazla 500 karakter olabilir.")]
    public string? Reason { get; set; }

    public List<CreateReturnItemDto> Items { get; set; } = [];
}
