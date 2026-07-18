using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using StockPilot.Application.Authentication.Helpers;
using StockPilot.Application.Authentication.Dtos;
using StockPilot.Application.Authentication.Options;
using StockPilot.Application.Authentication.Services;
using StockPilot.Domain.Identity;

namespace StockPilot.Infrastructure.Services.Authentication;

public class JwtAuthTokenService : IAuthTokenService
{
    private const string RefreshTokenProvider = "StockPilot.Api";
    private const string RefreshTokenName = "RefreshToken";

    private readonly IOptions<JwtOptions> _options;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<JwtAuthTokenService> _logger;

    public JwtAuthTokenService(
        UserManager<ApplicationUser> userManager,
        IOptions<JwtOptions> options,
        ILogger<JwtAuthTokenService> logger)
    {
        _userManager = userManager;
        _options = options;
        _logger = logger;
    }

    public async Task<ApiTokenResponseDto> LoginAsync(ApiLoginRequestDto dto, CancellationToken cancellationToken = default)
    {
        var user = await FindUserAsync(dto.UserNameOrEmail, cancellationToken);
        if (user is null || !user.IsActive || !await _userManager.CheckPasswordAsync(user, dto.Password))
        {
            throw new UnauthorizedAccessException("Kullanici adi/e-posta veya sifre hatali.");
        }

        var roles = await _userManager.GetRolesAsync(user);
        return await IssueTokensAsync(user, roles, cancellationToken);
    }

    public async Task<ApiTokenResponseDto> RefreshAsync(ApiRefreshRequestDto dto, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(dto.UserId.ToString());
        if (user is null || !user.IsActive)
        {
            throw new UnauthorizedAccessException("Gecersiz yenileme tokeni.");
        }

        var storedRecord = await GetStoredRefreshTokenAsync(user, cancellationToken);
        if (storedRecord is null ||
            !string.Equals(storedRecord.Token, dto.RefreshToken, StringComparison.Ordinal) ||
            storedRecord.ExpiresAtUtc <= DateTime.UtcNow)
        {
            throw new UnauthorizedAccessException("Gecersiz yenileme tokeni.");
        }

        var roles = await _userManager.GetRolesAsync(user);
        return await IssueTokensAsync(user, roles, cancellationToken);
    }

    public async Task<bool> RevokeAsync(ApiRevokeRequestDto dto, CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(dto.UserId.ToString());
        if (user is null)
        {
            return false;
        }

        var storedRecord = await GetStoredRefreshTokenAsync(user, cancellationToken);
        if (storedRecord is null || !string.Equals(storedRecord.Token, dto.RefreshToken, StringComparison.Ordinal))
        {
            return false;
        }

        await _userManager.RemoveAuthenticationTokenAsync(user, RefreshTokenProvider, RefreshTokenName);
        return true;
    }

    private async Task<ApplicationUser?> FindUserAsync(string userNameOrEmail, CancellationToken cancellationToken)
    {
        var normalized = userNameOrEmail.Trim();
        var byUserName = await _userManager.FindByNameAsync(normalized);
        if (byUserName is not null)
        {
            return byUserName;
        }

        return await _userManager.FindByEmailAsync(normalized);
    }

    private async Task<ApiTokenResponseDto> IssueTokensAsync(ApplicationUser user, IEnumerable<string> roles, CancellationToken cancellationToken)
    {
        var roleArray = roles.ToArray();
        var now = DateTime.UtcNow;
        var accessTokenExpiresAtUtc = now.AddMinutes(_options.Value.AccessTokenMinutes <= 0 ? 15 : _options.Value.AccessTokenMinutes);
        var refreshTokenExpiresAtUtc = now.AddDays(_options.Value.RefreshTokenDays <= 0 ? 7 : _options.Value.RefreshTokenDays);

        var accessToken = GenerateAccessToken(user, roleArray, accessTokenExpiresAtUtc);
        var refreshToken = GenerateRefreshToken();

        var storedRecord = new RefreshTokenRecord
        {
            Token = refreshToken,
            ExpiresAtUtc = refreshTokenExpiresAtUtc
        };

        await _userManager.SetAuthenticationTokenAsync(
            user,
            RefreshTokenProvider,
            RefreshTokenName,
            JsonSerializer.Serialize(storedRecord));

        _logger.LogInformation("API access token issued for user {UserId}.", user.Id);

        return new ApiTokenResponseDto
        {
            UserId = user.Id,
            UserName = user.UserName ?? string.Empty,
            FullName = user.FullName,
            Roles = roleArray,
            AccessToken = accessToken,
            AccessTokenExpiresAtUtc = accessTokenExpiresAtUtc,
            RefreshToken = refreshToken,
            RefreshTokenExpiresAtUtc = refreshTokenExpiresAtUtc
        };
    }

    private static string GenerateRefreshToken()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
    }

    private string GenerateAccessToken(ApplicationUser user, IEnumerable<string> roles, DateTime expiresAtUtc)
    {
        var signingKey = ResolveSigningKey();
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.UserName ?? string.Empty),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new("full_name", user.FullName ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString())
        };

        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var token = new JwtSecurityToken(
            issuer: _options.Value.Issuer,
            audience: _options.Value.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow.AddSeconds(-5),
            expires: expiresAtUtc,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private SymmetricSecurityKey ResolveSigningKey()
    {
        var isProduction = string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Production", StringComparison.OrdinalIgnoreCase);
        return JwtSigningKeyResolver.Resolve(_options.Value, isProduction);
    }

    private async Task<RefreshTokenRecord?> GetStoredRefreshTokenAsync(ApplicationUser user, CancellationToken cancellationToken)
    {
        var rawValue = await _userManager.GetAuthenticationTokenAsync(user, RefreshTokenProvider, RefreshTokenName);
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<RefreshTokenRecord>(rawValue);
        }
        catch
        {
            _logger.LogWarning("Stored refresh token for user {UserId} could not be deserialized.", user.Id);
            return null;
        }
    }

    private sealed class RefreshTokenRecord
    {
        public string Token { get; set; } = string.Empty;
        public DateTime ExpiresAtUtc { get; set; }
    }
}
