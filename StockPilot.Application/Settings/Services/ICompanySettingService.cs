using StockPilot.Application.Settings.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Application.Settings.Services;

public interface ICompanySettingService
{
    Task<CompanySettingDto> GetAsync(CancellationToken cancellationToken = default);
    Task<OperationResult> SaveAsync(CompanySettingDto dto, CancellationToken cancellationToken = default);
}
