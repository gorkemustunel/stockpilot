using System.ComponentModel.DataAnnotations;

namespace StockPilot.Web.Models.Account;

public class LoginViewModel
{
    [Required(ErrorMessage = "Kullanici adi veya e-posta zorunludur.")]
    [Display(Name = "Kullanici adi veya e-posta")]
    public string UserNameOrEmail { get; set; } = string.Empty;

    [Required(ErrorMessage = "Sifre zorunludur.")]
    [DataType(DataType.Password)]
    [Display(Name = "Sifre")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Beni hatirla")]
    public bool RememberMe { get; set; }
}
