namespace StockPilot.Application.Authentication.Options;

public class JwtOptions
{
    public string Issuer { get; set; } = "StockPilot";
    public string Audience { get; set; } = "StockPilot.Api";
    public int AccessTokenMinutes { get; set; } = 15;
    public int RefreshTokenDays { get; set; } = 7;
    public string? SigningKey { get; set; }
}
