using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using StockPilot.Application.Authentication.Options;

namespace StockPilot.Application.Authentication.Helpers;

public static class JwtSigningKeyResolver
{
    private static readonly Lazy<string> DevelopmentSigningKey = new(() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)));

    public static SymmetricSecurityKey Resolve(JwtOptions options, bool isProduction)
    {
        var configuredKey = options.SigningKey?.Trim();
        if (!string.IsNullOrWhiteSpace(configuredKey))
        {
            var keyBytes = Encoding.UTF8.GetBytes(configuredKey);
            if (keyBytes.Length < 32)
            {
                throw new InvalidOperationException("JWT signing key en az 256 bit olmalidir.");
            }

            return new SymmetricSecurityKey(keyBytes);
        }

        if (isProduction)
        {
            throw new InvalidOperationException("JWT signing key bulunamadi. Uretim ortaminda Jwt__SigningKey tanimlanmalidir.");
        }

        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(DevelopmentSigningKey.Value));
    }
}
