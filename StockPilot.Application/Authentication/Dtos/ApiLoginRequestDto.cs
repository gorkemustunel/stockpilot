using System.ComponentModel.DataAnnotations;

namespace StockPilot.Application.Authentication.Dtos;

public class ApiLoginRequestDto
{
    [Required]
    [StringLength(150)]
    public string UserNameOrEmail { get; set; } = string.Empty;

    [Required]
    [StringLength(256)]
    public string Password { get; set; } = string.Empty;
}
