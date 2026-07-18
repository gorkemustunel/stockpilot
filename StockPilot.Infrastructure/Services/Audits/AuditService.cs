using System.Globalization;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using StockPilot.Application.Audits.Dtos;
using StockPilot.Application.Audits.Services;
using StockPilot.Domain.Entities;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;
using StockPilot.Shared.Models;

namespace StockPilot.Infrastructure.Services.Audits;

public class AuditService : IAuditService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private readonly AppDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public AuditService(AppDbContext context, IHttpContextAccessor httpContextAccessor)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task WriteAsync(AuditWriteDto dto, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);

        var actor = await ResolveActorAsync(cancellationToken);
        var timestamp = DateTime.UtcNow;

        var entity = new AuditLog
        {
            EntityName = dto.EntityName.Trim(),
            EntityId = dto.EntityId,
            Action = dto.Action.Trim(),
            UserId = actor.UserId,
            UserName = actor.UserName,
            Role = actor.Role,
            TimestampUtc = timestamp,
            IpAddress = actor.IpAddress,
            UserAgent = actor.UserAgent,
            OldValuesJson = SerializeObject(dto.OldValues),
            NewValuesJson = SerializeObject(dto.NewValues),
            AdditionalDataJson = SerializeObject(dto.AdditionalData),
            Success = dto.Success,
            CorrelationId = actor.CorrelationId,
            CreatedDate = timestamp,
            UpdatedDate = timestamp,
            IsDeleted = false
        };

        _context.AuditLogs.Add(entity);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<PagedResult<AuditLogListDto>> GetPagedAsync(AuditLogFilterDto filter, CancellationToken cancellationToken = default)
    {
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;
        var query = BuildFilteredQuery(filter);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(x => x.TimestampUtc)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new AuditLogListDto
            {
                Id = x.Id,
                EntityName = x.EntityName,
                EntityId = x.EntityId,
                Action = x.Action,
                UserName = x.UserName,
                Role = x.Role,
                TimestampUtc = x.TimestampUtc,
                Success = x.Success,
                CorrelationId = x.CorrelationId,
                Summary = BuildSummary(x.EntityName, x.Action, x.AdditionalDataJson, x.EntityId),
                DetailUrl = ResolveEntityUrl(x.EntityName, x.EntityId)
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditLogListDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<AuditLogDetailDto?> GetDetailAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.AuditLogs
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new AuditLogDetailDto
            {
                Id = x.Id,
                EntityName = x.EntityName,
                EntityId = x.EntityId,
                Action = x.Action,
                UserName = x.UserName,
                Role = x.Role,
                TimestampUtc = x.TimestampUtc,
                IpAddress = x.IpAddress,
                UserAgent = x.UserAgent,
                OldValuesJson = x.OldValuesJson,
                NewValuesJson = x.NewValuesJson,
                AdditionalDataJson = x.AdditionalDataJson,
                Success = x.Success,
                CorrelationId = x.CorrelationId,
                Summary = BuildSummary(x.EntityName, x.Action, x.AdditionalDataJson, x.EntityId),
                DetailUrl = ResolveEntityUrl(x.EntityName, x.EntityId)
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AuditActivityDto>> GetRecentActivitiesAsync(int take, CancellationToken cancellationToken = default)
    {
        var safeTake = Math.Clamp(take, 1, 20);
        var items = await _context.AuditLogs
            .AsNoTracking()
            .OrderByDescending(x => x.TimestampUtc)
            .ThenByDescending(x => x.Id)
            .Take(safeTake)
            .Select(x => new AuditActivityDto
            {
                Id = x.Id,
                EntityName = x.EntityName,
                EntityId = x.EntityId,
                Action = x.Action,
                UserName = x.UserName,
                Role = x.Role,
                TimestampUtc = x.TimestampUtc,
                Success = x.Success,
                Icon = ResolveIcon(x.EntityName),
                Title = $"{HumanizeEntityName(x.EntityName)} {HumanizeAction(x.Action)}",
                Description = BuildSummary(x.EntityName, x.Action, x.AdditionalDataJson, x.EntityId),
                DetailUrl = ResolveEntityUrl(x.EntityName, x.EntityId)
            })
            .ToListAsync(cancellationToken);

        return items;
    }

    public async Task<IReadOnlyList<AuditActivityDto>> GetEntityTimelineAsync(string entityName, int entityId, CancellationToken cancellationToken = default)
    {
        var normalizedEntity = entityName.Trim();
        var query = _context.AuditLogs
            .AsNoTracking()
            .Where(x => (x.EntityName == normalizedEntity && x.EntityId == entityId) ||
                        (x.AdditionalDataJson != null && EF.Functions.Like(x.AdditionalDataJson, $"%\"productId\":{entityId}%") && normalizedEntity == AuditEntities.Product) ||
                        (x.AdditionalDataJson != null && EF.Functions.Like(x.AdditionalDataJson, $"%\"orderId\":{entityId}%") && normalizedEntity == AuditEntities.Order) ||
                        (x.AdditionalDataJson != null && EF.Functions.Like(x.AdditionalDataJson, $"%\"returnHeaderId\":{entityId}%") && normalizedEntity == AuditEntities.Return) ||
                        (x.EntityName == AuditEntities.Workflow &&
                         x.AdditionalDataJson != null &&
                         EF.Functions.Like(x.AdditionalDataJson, $"%\"entityName\":\"{normalizedEntity}\"%") &&
                         EF.Functions.Like(x.AdditionalDataJson, $"%\"entityId\":{entityId}%")))
            .OrderByDescending(x => x.TimestampUtc)
            .ThenByDescending(x => x.Id);

        return await query
            .Take(20)
            .Select(x => new AuditActivityDto
            {
                Id = x.Id,
                EntityName = x.EntityName,
                EntityId = x.EntityId,
                Action = x.Action,
                UserName = x.UserName,
                Role = x.Role,
                TimestampUtc = x.TimestampUtc,
                Success = x.Success,
                Icon = ResolveIcon(x.EntityName),
                Title = $"{HumanizeEntityName(x.EntityName)} {HumanizeAction(x.Action)}",
                Description = BuildSummary(x.EntityName, x.Action, x.AdditionalDataJson, x.EntityId),
                DetailUrl = ResolveEntityUrl(x.EntityName, x.EntityId)
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<AuditOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var today = now.Date;
        var yesterday = now.AddHours(-24);

        var todayOperationCount = await _context.AuditLogs
            .AsNoTracking()
            .CountAsync(x => x.TimestampUtc >= today, cancellationToken);

        var last24HourOperationCount = await _context.AuditLogs
            .AsNoTracking()
            .CountAsync(x => x.TimestampUtc >= yesterday, cancellationToken);

        var activeUserRow = await _context.AuditLogs
            .AsNoTracking()
            .Where(x => x.TimestampUtc >= yesterday)
            .GroupBy(x => x.UserName)
            .Select(x => new { UserName = x.Key, Count = x.Count() })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.UserName)
            .FirstOrDefaultAsync(cancellationToken);

        var activeModuleRow = await _context.AuditLogs
            .AsNoTracking()
            .Where(x => x.TimestampUtc >= yesterday)
            .GroupBy(x => x.EntityName)
            .Select(x => new { EntityName = x.Key, Count = x.Count() })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.EntityName)
            .FirstOrDefaultAsync(cancellationToken);

        return new AuditOverviewDto
        {
            TodayOperationCount = todayOperationCount,
            Last24HourOperationCount = last24HourOperationCount,
            MostActiveUser = activeUserRow?.UserName ?? "-",
            MostChangedModule = activeModuleRow is null ? "-" : HumanizeEntityName(activeModuleRow.EntityName)
        };
    }

    public async Task<byte[]> ExportExcelAsync(AuditLogFilterDto filter, CancellationToken cancellationToken = default)
    {
        var rows = await BuildFilteredQuery(filter)
            .OrderByDescending(x => x.TimestampUtc)
            .Take(5000)
            .Select(x => new
            {
                x.TimestampUtc,
                x.EntityName,
                x.EntityId,
                x.Action,
                x.UserName,
                x.Role,
                x.Success,
                x.CorrelationId,
                x.OldValuesJson,
                x.NewValuesJson,
                x.AdditionalDataJson
            })
            .ToListAsync(cancellationToken);

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("AuditLogs");
        var headers = new[]
        {
            "TimestampUtc", "Entity", "EntityId", "Action", "User", "Role", "Success", "CorrelationId", "OldValuesJson", "NewValuesJson", "AdditionalDataJson"
        };

        for (var i = 0; i < headers.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
        }

        for (var rowIndex = 0; rowIndex < rows.Count; rowIndex++)
        {
            var row = rowIndex + 2;
            var item = rows[rowIndex];
            sheet.Cell(row, 1).Value = item.TimestampUtc;
            sheet.Cell(row, 2).Value = item.EntityName;
            sheet.Cell(row, 3).Value = item.EntityId?.ToString() ?? string.Empty;
            sheet.Cell(row, 4).Value = item.Action;
            sheet.Cell(row, 5).Value = item.UserName;
            sheet.Cell(row, 6).Value = item.Role;
            sheet.Cell(row, 7).Value = item.Success ? "TRUE" : "FALSE";
            sheet.Cell(row, 8).Value = item.CorrelationId ?? string.Empty;
            sheet.Cell(row, 9).Value = item.OldValuesJson ?? string.Empty;
            sheet.Cell(row, 10).Value = item.NewValuesJson ?? string.Empty;
            sheet.Cell(row, 11).Value = item.AdditionalDataJson ?? string.Empty;
        }

        sheet.Row(1).Style.Font.Bold = true;
        sheet.Row(1).Style.Fill.BackgroundColor = XLColor.FromHtml("#DBEAFE");
        sheet.SheetView.FreezeRows(1);
        sheet.RangeUsed()?.SetAutoFilter();
        sheet.Columns().AdjustToContents();
        sheet.Column(9).Width = 45;
        sheet.Column(10).Width = 45;
        sheet.Column(11).Width = 45;

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public async Task<byte[]> ExportCsvAsync(AuditLogFilterDto filter, CancellationToken cancellationToken = default)
    {
        var rows = await BuildFilteredQuery(filter)
            .OrderByDescending(x => x.TimestampUtc)
            .Take(5000)
            .Select(x => new
            {
                x.TimestampUtc,
                x.EntityName,
                x.EntityId,
                x.Action,
                x.UserName,
                x.Role,
                x.Success,
                x.CorrelationId,
                x.AdditionalDataJson
            })
            .ToListAsync(cancellationToken);

        var builder = new StringBuilder();
        builder.AppendLine("TimestampUtc,Entity,EntityId,Action,User,Role,Success,CorrelationId,AdditionalDataJson");
        foreach (var row in rows)
        {
            builder.AppendLine(string.Join(",",
                EscapeCsv(row.TimestampUtc.ToString("O", CultureInfo.InvariantCulture)),
                EscapeCsv(row.EntityName),
                EscapeCsv(row.EntityId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty),
                EscapeCsv(row.Action),
                EscapeCsv(row.UserName),
                EscapeCsv(row.Role),
                EscapeCsv(row.Success ? "TRUE" : "FALSE"),
                EscapeCsv(row.CorrelationId ?? string.Empty),
                EscapeCsv(row.AdditionalDataJson ?? string.Empty)));
        }

        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    private IQueryable<AuditLog> BuildFilteredQuery(AuditLogFilterDto filter)
    {
        var query = _context.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.EntityName.Contains(term) ||
                x.Action.Contains(term) ||
                x.UserName.Contains(term) ||
                x.Role.Contains(term) ||
                (x.AdditionalDataJson != null && x.AdditionalDataJson.Contains(term)) ||
                (x.CorrelationId != null && x.CorrelationId.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(filter.EntityName))
        {
            var entityName = filter.EntityName.Trim();
            query = query.Where(x => x.EntityName == entityName);
        }

        if (!string.IsNullOrWhiteSpace(filter.Action))
        {
            var action = filter.Action.Trim();
            query = query.Where(x => x.Action == action);
        }

        if (!string.IsNullOrWhiteSpace(filter.UserName))
        {
            var userName = filter.UserName.Trim();
            query = query.Where(x => x.UserName.Contains(userName));
        }

        if (!string.IsNullOrWhiteSpace(filter.Role))
        {
            var role = filter.Role.Trim();
            query = query.Where(x => x.Role.Contains(role));
        }

        if (filter.Success.HasValue)
        {
            query = query.Where(x => x.Success == filter.Success.Value);
        }

        if (filter.DateFrom.HasValue)
        {
            var fromDate = filter.DateFrom.Value.Date;
            query = query.Where(x => x.TimestampUtc >= fromDate);
        }

        if (filter.DateTo.HasValue)
        {
            var toDateExclusive = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(x => x.TimestampUtc < toDateExclusive);
        }

        return query;
    }

    private async Task<AuditActorContext> ResolveActorAsync(CancellationToken cancellationToken)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        var userIdValue = user?.FindFirstValue(ClaimTypes.NameIdentifier);
        var correlationId = _httpContextAccessor.HttpContext?.TraceIdentifier;
        var ipAddress = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
        var userAgent = _httpContextAccessor.HttpContext?.Request.Headers.UserAgent.ToString();
        var role = user?.Claims.FirstOrDefault(x => x.Type == ClaimTypes.Role)?.Value ?? "System";
        var userName = user?.Identity?.Name ?? "System";
        int? userId = int.TryParse(userIdValue, out var parsedUserId) ? parsedUserId : null;

        if (userId.HasValue)
        {
            var applicationUser = await _context.Users
                .AsNoTracking()
                .Where(x => x.Id == userId.Value)
                .Select(x => new { x.FullName, x.UserName })
                .FirstOrDefaultAsync(cancellationToken);

            if (applicationUser is not null)
            {
                userName = string.IsNullOrWhiteSpace(applicationUser.FullName)
                    ? applicationUser.UserName ?? userName
                    : applicationUser.FullName;
            }
        }

        return new AuditActorContext
        {
            UserId = userId,
            UserName = userName,
            Role = role,
            CorrelationId = correlationId,
            IpAddress = ipAddress,
            UserAgent = userAgent
        };
    }

    private static string? SerializeObject(object? value)
    {
        return value is null ? null : JsonSerializer.Serialize(value, JsonOptions);
    }

    private static string EscapeCsv(string value)
    {
        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    private static string HumanizeEntityName(string entityName)
    {
        return entityName switch
        {
            AuditEntities.Product => "Urun",
            AuditEntities.Category => "Kategori",
            AuditEntities.Brand => "Marka",
            AuditEntities.Supplier => "Tedarikci",
            AuditEntities.Warehouse => "Depo",
            AuditEntities.Stock => "Stok",
            AuditEntities.StockMovement => "Stok Hareketi",
            AuditEntities.PurchaseOrder => "Satin Alma",
            AuditEntities.Order => "Siparis",
            AuditEntities.Return => "Iade",
            AuditEntities.StockAdjustment => "Stok Duzeltme",
            AuditEntities.ExcelImport => "Excel Import",
            AuditEntities.Settings => "Ayarlar",
            AuditEntities.Workflow => "Workflow",
            _ => entityName
        };
    }

    private static string HumanizeAction(string action)
    {
        return action switch
        {
            AuditActions.Create => "Olusturuldu",
            AuditActions.Update => "Guncellendi",
            AuditActions.Delete => "Silindi",
            AuditActions.Restore => "Geri Alindi",
            AuditActions.StatusChange => "Durum Degisti",
            AuditActions.Adjustment => "Duzeltildi",
            AuditActions.InitialImport => "Baslangic Importu",
            AuditActions.Import => "Ice Aktarildi",
            AuditActions.Received => "Teslim Alindi",
            AuditActions.AddedToStock => "Stoga Alindi",
            AuditActions.Scrapped => "Hurdaya Ayrildi",
            AuditActions.Approve => "Onaylandi",
            AuditActions.Reject => "Reddedildi",
            AuditActions.RequestRevision => "Revizyon Istendi",
            AuditActions.Cancel => "Iptal Edildi",
            AuditActions.StockApplied => "Stok Uygulandi",
            _ => action
        };
    }

    private static string ResolveIcon(string entityName)
    {
        return entityName switch
        {
            AuditEntities.Product => "bi bi-box-seam",
            AuditEntities.Category => "bi bi-tags",
            AuditEntities.Brand => "bi bi-bookmark-star",
            AuditEntities.Supplier => "bi bi-truck",
            AuditEntities.Warehouse => "bi bi-building",
            AuditEntities.Stock => "bi bi-boxes",
            AuditEntities.StockMovement => "bi bi-arrow-left-right",
            AuditEntities.PurchaseOrder => "bi bi-receipt",
            AuditEntities.Order => "bi bi-bag-check",
            AuditEntities.Return => "bi bi-arrow-counterclockwise",
            AuditEntities.StockAdjustment => "bi bi-sliders",
            AuditEntities.ExcelImport => "bi bi-file-earmark-arrow-up",
            AuditEntities.Settings => "bi bi-gear",
            AuditEntities.Workflow => "bi bi-ui-checks-grid",
            _ => "bi bi-activity"
        };
    }

    private static string? ResolveEntityUrl(string entityName, int? entityId)
    {
        if (!entityId.HasValue)
        {
            return null;
        }

        return entityName switch
        {
            AuditEntities.Product => $"/Products/Detail/{entityId.Value}",
            AuditEntities.Category => $"/Categories/Detail/{entityId.Value}",
            AuditEntities.Brand => $"/Brands/Detail/{entityId.Value}",
            AuditEntities.Supplier => $"/Suppliers/Detail/{entityId.Value}",
            AuditEntities.Warehouse => $"/Warehouses/Detail/{entityId.Value}",
            AuditEntities.Stock => $"/Stocks/Detail/{entityId.Value}",
            AuditEntities.StockMovement => $"/StockMovements/Detail/{entityId.Value}",
            AuditEntities.PurchaseOrder => $"/PurchaseOrders/Detail/{entityId.Value}",
            AuditEntities.Order => $"/Orders/Detail/{entityId.Value}",
            AuditEntities.Return => $"/Returns/Detail/{entityId.Value}",
            AuditEntities.Settings => "/Settings",
            _ => null
        };
    }

    private static string BuildSummary(string entityName, string action, string? additionalDataJson, int? entityId)
    {
        if (!string.IsNullOrWhiteSpace(additionalDataJson))
        {
            try
            {
                using var document = JsonDocument.Parse(additionalDataJson);
                if (document.RootElement.ValueKind == JsonValueKind.Object)
                {
                    var summaryParts = new List<string>();
                    AppendJsonValue(document.RootElement, summaryParts, "name");
                    AppendJsonValue(document.RootElement, summaryParts, "code");
                    AppendJsonValue(document.RootElement, summaryParts, "sku");
                    AppendJsonValue(document.RootElement, summaryParts, "companyName");
                    AppendJsonValue(document.RootElement, summaryParts, "orderNumber");
                    AppendJsonValue(document.RootElement, summaryParts, "purchaseOrderNumber");
                    AppendJsonValue(document.RootElement, summaryParts, "returnNo");
                    AppendJsonValue(document.RootElement, summaryParts, "referenceNo");
                    AppendJsonValue(document.RootElement, summaryParts, "status");
                    AppendJsonValue(document.RootElement, summaryParts, "movementType");
                    if (summaryParts.Count > 0)
                    {
                        return string.Join(" • ", summaryParts.Distinct(StringComparer.OrdinalIgnoreCase));
                    }
                }
            }
            catch (JsonException)
            {
            }
        }

        return entityId.HasValue
            ? $"{HumanizeEntityName(entityName)} #{entityId.Value} • {HumanizeAction(action)}"
            : $"{HumanizeEntityName(entityName)} • {HumanizeAction(action)}";
    }

    private static void AppendJsonValue(JsonElement element, ICollection<string> summaryParts, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return;
        }

        var stringValue = property.ValueKind switch
        {
            JsonValueKind.String => property.GetString(),
            JsonValueKind.Number => property.ToString(),
            JsonValueKind.True => "True",
            JsonValueKind.False => "False",
            _ => null
        };

        if (!string.IsNullOrWhiteSpace(stringValue))
        {
            summaryParts.Add(stringValue);
        }
    }

    private sealed class AuditActorContext
    {
        public int? UserId { get; set; }
        public string UserName { get; set; } = "System";
        public string Role { get; set; } = "System";
        public string? CorrelationId { get; set; }
        public string? IpAddress { get; set; }
        public string? UserAgent { get; set; }
    }
}
