using System.ComponentModel.DataAnnotations;

namespace StockPilot.Application.Authentication.Dtos;

public class ApiRevokeRequestDto
{
    [Range(1, int.MaxValue)]
    public int UserId { get; set; }

    [Required]
    [StringLength(2048)]
    public string RefreshToken { get; set; } = string.Empty;
}
