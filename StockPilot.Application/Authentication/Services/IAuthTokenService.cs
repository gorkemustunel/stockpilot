using StockPilot.Application.Authentication.Dtos;

namespace StockPilot.Application.Authentication.Services;

public interface IAuthTokenService
{
    Task<ApiTokenResponseDto> LoginAsync(ApiLoginRequestDto dto, CancellationToken cancellationToken = default);
    Task<ApiTokenResponseDto> RefreshAsync(ApiRefreshRequestDto dto, CancellationToken cancellationToken = default);
    Task<bool> RevokeAsync(ApiRevokeRequestDto dto, CancellationToken cancellationToken = default);
}
