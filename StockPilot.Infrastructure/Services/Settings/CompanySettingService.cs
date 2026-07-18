using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Audits.Dtos;
using StockPilot.Application.Audits.Services;
using StockPilot.Application.Common.Services;
using StockPilot.Application.Common.Models;
using StockPilot.Application.Settings.Dtos;
using StockPilot.Application.Settings.Services;
using StockPilot.Domain.Entities;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;
using StockPilot.Shared.Helpers;
using StockPilot.Shared.Models;

namespace StockPilot.Infrastructure.Services.Settings;

public class CompanySettingService : ICompanySettingService
{
    private readonly AppDbContext _context;
    private readonly IAuditService _auditService;
    private readonly ICurrentUserService _currentUserService;
    private readonly ICacheService _cache;
    private readonly ICacheInvalidationService _cacheInvalidationService;

    public CompanySettingService(
        AppDbContext context,
        IAuditService auditService,
        ICurrentUserService currentUserService,
        ICacheService cache,
        ICacheInvalidationService cacheInvalidationService)
    {
        _context = context;
        _auditService = auditService;
        _currentUserService = currentUserService;
        _cache = cache;
        _cacheInvalidationService = cacheInvalidationService;
    }

    public async Task<CompanySettingDto> GetAsync(CancellationToken cancellationToken = default)
    {
        return await _cache.GetOrCreateAsync(
            CacheKeyHelper.SettingsCompanyKey(),
            async token =>
            {
                var entity = await _context.CompanySettings
                    .AsNoTracking()
                    .OrderBy(x => x.Id)
                    .FirstOrDefaultAsync(token);

                return entity is null ? GetDefaultSettings() : MapToDto(entity);
            },
            new CacheEntryOptionsDto
            {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
            SlidingExpiration = TimeSpan.FromMinutes(2)
            },
            cancellationToken);
    }

    public async Task<OperationResult> SaveAsync(CompanySettingDto dto, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);

        var now = DateTime.UtcNow;
        var normalized = Normalize(dto);
        CompanySetting? entity = null;
        CompanySettingDto? oldValues = null;
        var isNew = false;

        try
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

            entity = await _context.CompanySettings
                .OrderBy(x => x.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (entity is null)
            {
                entity = new CompanySetting
                {
                    CreatedDate = now,
                    UpdatedDate = now,
                    IsDeleted = false
                };
                _context.CompanySettings.Add(entity);
                isNew = true;
            }
            else
            {
                oldValues = MapToDto(entity);

                if (string.IsNullOrWhiteSpace(normalized.RowVersion))
                {
                    await RollbackAsync(cancellationToken);
                    return OperationResult.Failure(
                        "Ayarlar kaydedilemedi.",
                        "Bu kayit baska bir kullanici tarafindan guncellendi. Sayfayi yenileyip tekrar deneyin.");
                }

                try
                {
                    var expectedRowVersion = Convert.FromBase64String(normalized.RowVersion);
                    _context.Entry(entity).Property(x => x.RowVersion).OriginalValue = expectedRowVersion;
                }
                catch (FormatException)
                {
                    await RollbackAsync(cancellationToken);
                    return OperationResult.Failure(
                        "Ayarlar kaydedilemedi.",
                        "Bu kayit baska bir kullanici tarafindan guncellendi. Sayfayi yenileyip tekrar deneyin.");
                }
            }

            ApplyValues(entity, normalized, now);

            await _context.SaveChangesAsync(cancellationToken);

            var currentUser = await _currentUserService.GetCurrentUserAsync(cancellationToken);
            await _auditService.WriteAsync(new AuditWriteDto
            {
                EntityName = AuditEntities.Settings,
                EntityId = entity.Id,
                Action = AuditActions.Update,
                Success = true,
                OldValues = oldValues,
                NewValues = MapToDto(entity),
                AdditionalData = new
                {
                    isNew,
                    currentUser.UserId,
                    currentUser.UserName,
                    currentUser.RoleName,
                    currentUser.CorrelationId
                }
            }, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            await _cacheInvalidationService.InvalidateSettingsAsync(cancellationToken);
            await _cacheInvalidationService.InvalidateDashboardAsync(cancellationToken);
            return OperationResult.Success("Ayarlar kaydedildi.");
        }
        catch (DbUpdateConcurrencyException)
        {
            await RollbackAsync(cancellationToken);
            await _cacheInvalidationService.InvalidateSettingsAsync(cancellationToken);
            return OperationResult.Failure(
                "Ayarlar kaydedilemedi.",
                "Bu kayit baska bir kullanici tarafindan guncellendi. Sayfayi yenileyip tekrar deneyin.");
        }
        catch (DbUpdateException)
        {
            await RollbackAsync(cancellationToken);
            await _cacheInvalidationService.InvalidateSettingsAsync(cancellationToken);
            return OperationResult.Failure(
                "Ayarlar kaydedilemedi.",
                "Beklenmeyen bir veritabani hatasi olustu.");
        }
    }

    private static CompanySettingDto GetDefaultSettings()
    {
        return new CompanySettingDto
        {
            CompanyName = string.Empty,
            TaxNumber = string.Empty,
            TaxOffice = string.Empty,
            Phone = string.Empty,
            Email = string.Empty,
            Address = string.Empty,
            CurrencyCode = "TRY",
            DefaultVatRate = 20,
            DefaultCriticalStockLevel = 10
        };
    }

    private static CompanySettingDto Normalize(CompanySettingDto dto)
    {
        dto.CompanyName = dto.CompanyName.Trim();
        dto.TaxNumber = TrimToNull(dto.TaxNumber);
        dto.TaxOffice = TrimToNull(dto.TaxOffice);
        dto.Phone = TrimToNull(dto.Phone);
        dto.Email = TrimToNull(dto.Email);
        dto.Address = TrimToNull(dto.Address);
        dto.CurrencyCode = dto.CurrencyCode.Trim();
        dto.RowVersion = string.IsNullOrWhiteSpace(dto.RowVersion) ? null : dto.RowVersion.Trim();
        return dto;
    }

    private static CompanySettingDto MapToDto(CompanySetting entity)
    {
        return new CompanySettingDto
        {
            Id = entity.Id,
            CompanyName = entity.CompanyName,
            TaxNumber = entity.TaxNumber,
            TaxOffice = entity.TaxOffice,
            Phone = entity.Phone,
            Email = entity.Email,
            Address = entity.Address,
            CurrencyCode = entity.CurrencyCode,
            DefaultVatRate = entity.DefaultVatRate,
            DefaultCriticalStockLevel = entity.DefaultCriticalStockLevel,
            RowVersion = entity.RowVersion is { Length: > 0 } ? Convert.ToBase64String(entity.RowVersion) : null
        };
    }

    private static void ApplyValues(CompanySetting entity, CompanySettingDto dto, DateTime now)
    {
        entity.CompanyName = dto.CompanyName.Trim();
        entity.TaxNumber = dto.TaxNumber;
        entity.TaxOffice = dto.TaxOffice;
        entity.Phone = dto.Phone;
        entity.Email = dto.Email;
        entity.Address = dto.Address;
        entity.CurrencyCode = dto.CurrencyCode.Trim().ToUpperInvariant();
        entity.DefaultVatRate = dto.DefaultVatRate;
        entity.DefaultCriticalStockLevel = dto.DefaultCriticalStockLevel;
        entity.UpdatedDate = now;
        entity.IsDeleted = false;
    }

    private async Task RollbackAsync(CancellationToken cancellationToken)
    {
        if (_context.Database.CurrentTransaction is not null)
        {
            await _context.Database.RollbackTransactionAsync(cancellationToken);
        }
    }

    private static string? TrimToNull(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value.Trim();
    }
}
