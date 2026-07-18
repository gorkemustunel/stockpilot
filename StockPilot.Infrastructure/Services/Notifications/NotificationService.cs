using System.Globalization;
using System.Security.Claims;
using System.Text;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockPilot.Application.Audits.Services;
using StockPilot.Application.Audits.Dtos;
using StockPilot.Application.Common.Services;
using StockPilot.Application.Notifications.Dtos;
using StockPilot.Application.Notifications.Services;
using StockPilot.Application.Workflows.Dtos;
using StockPilot.Application.Workflows.Services;
using StockPilot.Domain.Entities;
using StockPilot.Domain.Enums;
using StockPilot.Domain.Identity;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Shared.Constants;
using StockPilot.Infrastructure.Helpers;
using StockPilot.Shared.Models;

namespace StockPilot.Infrastructure.Services.Notifications;

public class NotificationService : INotificationService
{
    private static readonly TimeSpan CriticalCooldown = TimeSpan.FromMinutes(30);
    private readonly IAuditService _auditService;
    private readonly AppDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly INotificationBroadcaster _notificationBroadcaster;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IServiceProvider _serviceProvider;
    private readonly ICacheInvalidationService? _cacheInvalidationService;

    public NotificationService(
        AppDbContext context,
        IAuditService auditService,
        UserManager<ApplicationUser> userManager,
        IHttpContextAccessor httpContextAccessor,
        INotificationBroadcaster notificationBroadcaster,
        IServiceProvider serviceProvider,
        ICacheInvalidationService? cacheInvalidationService = null)
    {
        _context = context;
        _auditService = auditService;
        _userManager = userManager;
        _httpContextAccessor = httpContextAccessor;
        _notificationBroadcaster = notificationBroadcaster;
        _serviceProvider = serviceProvider;
        _cacheInvalidationService = cacheInvalidationService;
    }

    public async Task<NotificationStatsDto> GetStatsAsync(int userId, string roleName, CancellationToken cancellationToken = default)
    {
        _ = roleName;
        var now = DateTime.UtcNow;
        var todayStart = now.Date;
        var notifications = BuildRecipientQuery(userId);

        var unreadCount = await notifications
            .CountAsync(x => !x.IsArchived && !x.IsRead, cancellationToken);

        var todayCount = await notifications
            .CountAsync(x => x.Notification.CreatedDate >= todayStart, cancellationToken);

        var criticalCount = await notifications
            .CountAsync(x => !x.IsArchived &&
                             (x.Notification.Priority == NotificationPriority.Critical ||
                              x.Notification.Type == NotificationType.CriticalStock),
                cancellationToken);

        var workflowCount = await notifications
            .CountAsync(x => !x.IsArchived &&
                             (x.Notification.Type == NotificationType.WorkflowWaitingApproval ||
                              x.Notification.Type == NotificationType.WorkflowApproved ||
                              x.Notification.Type == NotificationType.WorkflowRejected ||
                              x.Notification.Type == NotificationType.WorkflowRevisionRequested ||
                              x.Notification.Type == NotificationType.StockAdjustmentWaitingApproval),
                cancellationToken);

        return new NotificationStatsDto
        {
            UnreadCount = unreadCount,
            TodayCount = todayCount,
            CriticalCount = criticalCount,
            WorkflowCount = workflowCount
        };
    }

    public async Task<NotificationWidgetDto> GetWidgetAsync(int userId, string roleName, int take = 10, CancellationToken cancellationToken = default)
    {
        _ = roleName;
        var safeTake = Math.Clamp(take, 1, 20);
        var query = BuildRecipientQuery(userId)
            .Where(x => !x.IsArchived);

        var totalCount = await query.CountAsync(cancellationToken);
        var unreadCount = await query.CountAsync(x => !x.IsRead, cancellationToken);
        var rawItems = await query
            .OrderByDescending(x => x.Notification.CreatedDate)
            .ThenByDescending(x => x.Id)
            .Take(safeTake)
            .Select(x => new NotificationListProjection
            {
                RecipientId = x.Id,
                NotificationId = x.NotificationId,
                Title = x.Notification.Title,
                Message = x.Notification.Message,
                EntityType = x.Notification.EntityType,
                EntityId = x.Notification.EntityId,
                Type = x.Notification.Type,
                Priority = x.Notification.Priority,
                Channel = x.Notification.Channel,
                CreatedDate = x.Notification.CreatedDate,
                ReadDate = x.ReadDate,
                IsRead = x.IsRead,
                IsArchived = x.IsArchived,
                DeepLink = x.Notification.DeepLink,
                CreatedBy = x.Notification.CreatedBy,
                Recipient = x.Notification.Recipient,
                ExpiresAt = x.Notification.ExpiresAt
            })
            .ToListAsync(cancellationToken);

        var items = rawItems.Select(ProjectNotificationListDto).ToList();

        return new NotificationWidgetDto
        {
            UnreadCount = unreadCount,
            TotalCount = totalCount,
            HasMore = totalCount > safeTake,
            Items = items
        };
    }

    public async Task<PagedResult<NotificationListDto>> GetPagedAsync(NotificationFilterDto filter, int userId, string roleName, CancellationToken cancellationToken = default)
    {
        _ = roleName;
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 10 : filter.PageSize;
        var query = BuildFilteredRecipientQuery(filter, userId);

        var totalCount = await query.CountAsync(cancellationToken);
        var rawItems = await query
            .OrderByDescending(x => x.Notification.CreatedDate)
            .ThenByDescending(x => x.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new NotificationListProjection
            {
                RecipientId = x.Id,
                NotificationId = x.NotificationId,
                Title = x.Notification.Title,
                Message = x.Notification.Message,
                EntityType = x.Notification.EntityType,
                EntityId = x.Notification.EntityId,
                Type = x.Notification.Type,
                Priority = x.Notification.Priority,
                Channel = x.Notification.Channel,
                CreatedDate = x.Notification.CreatedDate,
                ReadDate = x.ReadDate,
                IsRead = x.IsRead,
                IsArchived = x.IsArchived,
                DeepLink = x.Notification.DeepLink,
                CreatedBy = x.Notification.CreatedBy,
                Recipient = x.Notification.Recipient,
                ExpiresAt = x.Notification.ExpiresAt
            })
            .ToListAsync(cancellationToken);

        var items = rawItems.Select(ProjectNotificationListDto).ToList();

        return new PagedResult<NotificationListDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<NotificationDetailDto?> GetDetailAsync(int id, int userId, string roleName, CancellationToken cancellationToken = default)
    {
        _ = roleName;
        var item = await BuildRecipientQuery(userId)
            .Where(x => x.Id == id)
            .Select(x => new
            {
                RecipientId = x.Id,
                x.IsRead,
                x.IsArchived,
                x.ReadDate,
                x.ArchivedDate,
                Notification = x.Notification
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (item is null)
        {
            return null;
        }

        var auditTimeline = await GetAuditTimelineAsync(item.Notification.EntityType, item.Notification.EntityId, cancellationToken);
        var workflowTimeline = await GetWorkflowTimelineAsync(item.Notification.EntityType, item.Notification.EntityId, cancellationToken);

        return new NotificationDetailDto
        {
            Id = item.RecipientId,
            NotificationId = item.Notification.Id,
            Title = item.Notification.Title,
            Message = item.Notification.Message,
            EntityType = item.Notification.EntityType,
            EntityId = item.Notification.EntityId,
            Type = item.Notification.Type,
            Priority = item.Notification.Priority,
            Status = item.IsArchived
                ? NotificationStatus.Archived
                : item.Notification.ExpiresAt.HasValue && item.Notification.ExpiresAt.Value < DateTime.UtcNow
                    ? NotificationStatus.Expired
                    : item.IsRead
                        ? NotificationStatus.Read
                        : NotificationStatus.Unread,
            Channel = item.Notification.Channel,
            CreatedDate = item.Notification.CreatedDate,
            ReadDate = item.ReadDate,
            ExpiresAt = item.Notification.ExpiresAt,
            IsRead = item.IsRead,
            IsArchived = item.IsArchived,
            DeepLink = item.Notification.DeepLink,
            CreatedBy = item.Notification.CreatedBy,
            Recipient = item.Notification.Recipient,
            RelatedEntityUrl = ResolveRelatedEntityUrl(item.Notification.EntityType, item.Notification.EntityId, item.Notification.DeepLink),
            AuditTimeline = auditTimeline,
            WorkflowTimeline = workflowTimeline
        };
    }

    public async Task<OperationResult> CreateAsync(CreateNotificationDto dto, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);

        var title = dto.Title.Trim();
        var message = dto.Message.Trim();
        var entityType = dto.EntityType.Trim();

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(message) || string.IsNullOrWhiteSpace(entityType))
        {
            return OperationResult.Failure("Bildirim olusturulamadi.", "Baslik, mesaj ve entity tipi zorunludur.");
        }

        var now = DateTime.UtcNow;
        var currentUser = await ResolveCurrentUserAsync(cancellationToken);
        var createdByUserId = dto.CreatedByUserId ?? currentUser.UserId;
        var createdBy = string.IsNullOrWhiteSpace(dto.CreatedBy)
            ? currentUser.DisplayName
            : dto.CreatedBy.Trim();

        var recipientUserIds = await ResolveRecipientUserIdsAsync(dto, cancellationToken);
        if (recipientUserIds.Count == 0)
        {
            return OperationResult.Failure("Bildirim olusturulamadi.", "En az bir alici belirlenmelidir.");
        }

        if (dto.Type == NotificationType.CriticalStock)
        {
            var recentCriticalExists = await _context.Notifications
                .AsNoTracking()
                .Where(x => x.Type == NotificationType.CriticalStock &&
                            x.EntityType == entityType &&
                            x.EntityId == dto.EntityId &&
                            x.CreatedDate >= now.Subtract(CriticalCooldown))
                .AnyAsync(cancellationToken);

            if (recentCriticalExists)
            {
                return OperationResult.Success("Kritik stok bildirimi zaten gonderildi.");
            }
        }

        var notification = new Notification
        {
            Type = dto.Type,
            Priority = dto.Priority,
            Status = NotificationStatus.Unread,
            Channel = dto.Channel,
            Title = title,
            Message = message,
            EntityType = entityType,
            EntityId = dto.EntityId,
            Recipient = await BuildRecipientSummaryAsync(recipientUserIds, dto.RecipientRoles, cancellationToken),
            CreatedBy = createdBy,
            CreatedByUserId = createdByUserId,
            ReadDate = dto.ReadDate,
            ExpiresAt = dto.ExpiresAt,
            IsRead = dto.IsRead,
            IsArchived = dto.IsArchived,
            DeepLink = NormalizeDeepLink(dto.DeepLink),
            CreatedDate = now
        };

        foreach (var recipientId in recipientUserIds)
        {
            notification.Recipients.Add(new NotificationRecipient
            {
                ApplicationUserId = recipientId,
                IsRead = dto.IsRead,
                ReadDate = dto.ReadDate,
                IsArchived = dto.IsArchived,
                ArchivedDate = dto.IsArchived ? now : null,
                CreatedDate = now
            });
        }

        _context.Notifications.Add(notification);
        await _context.SaveChangesAsync(cancellationToken);

        await _auditService.WriteAsync(new StockPilot.Application.Audits.Dtos.AuditWriteDto
        {
            EntityName = AuditEntities.Notification,
            EntityId = notification.Id,
            Action = AuditActions.Create,
            NewValues = new
            {
                notification.Type,
                notification.Priority,
                notification.Status,
                notification.Channel,
                notification.Title,
                notification.Message,
                notification.EntityType,
                notification.EntityId,
                notification.DeepLink,
                notification.Recipient
            },
            AdditionalData = new
            {
                RecipientCount = recipientUserIds.Count
            }
        }, cancellationToken);

        await BroadcastRefreshAsync(
            recipientUserIds,
            1,
            "Bildirim olustu",
            "Yeni bir bildirim aldiniz.",
            "info",
            cancellationToken);
        if (_cacheInvalidationService is not null)
        {
            await _cacheInvalidationService.InvalidateNotificationsAsync(cancellationToken);
            await _cacheInvalidationService.InvalidateDashboardAsync(cancellationToken);
            await _cacheInvalidationService.InvalidateForecastsAsync(cancellationToken);
        }
        return OperationResult.Success("Bildirim basariyla olusturuldu.");
    }

    public async Task<OperationResult> MarkAsReadAsync(int id, int userId, string roleName, CancellationToken cancellationToken = default)
    {
        _ = roleName;
        var recipient = await _context.NotificationRecipients
            .Include(x => x.Notification)
            .FirstOrDefaultAsync(x => x.Id == id && x.ApplicationUserId == userId, cancellationToken);

        if (recipient is null)
        {
            return OperationResult.Failure("Bildirim guncellenemedi.", "Bildirim bulunamadi.");
        }

        if (!recipient.IsRead)
        {
            recipient.IsRead = true;
            recipient.ReadDate = DateTime.UtcNow;
            recipient.UpdatedDate = DateTime.UtcNow;
            await RefreshNotificationAggregateStateAsync(recipient.NotificationId, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            await _auditService.WriteAsync(new StockPilot.Application.Audits.Dtos.AuditWriteDto
            {
                EntityName = AuditEntities.Notification,
                EntityId = recipient.Notification.Id,
                Action = AuditActions.Read,
                AdditionalData = new
                {
                    RecipientId = recipient.Id,
                    recipient.ApplicationUserId
                }
            }, cancellationToken);

            await BroadcastRefreshAsync([userId], -1, "Bildirim okundu", "Bir bildirim okundu olarak isaretlendi.", "success", cancellationToken);
        }

        return OperationResult.Success("Bildirim okundu olarak isaretlendi.");
    }

    public async Task<OperationResult> MarkAllAsReadAsync(int userId, string roleName, CancellationToken cancellationToken = default)
    {
        _ = roleName;
        var recipients = await _context.NotificationRecipients
            .Include(x => x.Notification)
            .Where(x => x.ApplicationUserId == userId && !x.IsRead && !x.IsArchived)
            .ToListAsync(cancellationToken);

        if (recipients.Count == 0)
        {
            return OperationResult.Success("Okunmamis bildirim bulunmuyor.");
        }

        var now = DateTime.UtcNow;
        foreach (var recipient in recipients)
        {
            recipient.IsRead = true;
            recipient.ReadDate = now;
            recipient.UpdatedDate = now;
        }

        foreach (var notificationId in recipients.Select(x => x.NotificationId).Distinct())
        {
            await RefreshNotificationAggregateStateAsync(notificationId, cancellationToken);
        }
        await _context.SaveChangesAsync(cancellationToken);

        await _auditService.WriteAsync(new StockPilot.Application.Audits.Dtos.AuditWriteDto
        {
            EntityName = AuditEntities.Notification,
            EntityId = null,
            Action = AuditActions.Read,
            AdditionalData = new
            {
                UserId = userId,
                Count = recipients.Count
            }
        }, cancellationToken);

        await BroadcastRefreshAsync([userId], -recipients.Count, "Tum bildirimler okundu", "Bekleyen bildirimler temizlendi.", "success", cancellationToken);
        return OperationResult.Success("Tum bildirimler okundu olarak isaretlendi.");
    }

    public async Task<OperationResult> ArchiveAsync(int id, int userId, string roleName, CancellationToken cancellationToken = default)
    {
        _ = roleName;
        var recipient = await _context.NotificationRecipients
            .Include(x => x.Notification)
            .FirstOrDefaultAsync(x => x.Id == id && x.ApplicationUserId == userId, cancellationToken);

        if (recipient is null)
        {
            return OperationResult.Failure("Bildirim arsivlenemedi.", "Bildirim bulunamadi.");
        }

        if (!recipient.IsArchived)
        {
            var wasUnread = !recipient.IsRead;
            recipient.IsArchived = true;
            recipient.ArchivedDate = DateTime.UtcNow;
            recipient.IsRead = true;
            recipient.ReadDate ??= DateTime.UtcNow;
            recipient.UpdatedDate = DateTime.UtcNow;
            await RefreshNotificationAggregateStateAsync(recipient.NotificationId, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);

            await _auditService.WriteAsync(new StockPilot.Application.Audits.Dtos.AuditWriteDto
            {
                EntityName = AuditEntities.Notification,
                EntityId = recipient.Notification.Id,
                Action = AuditActions.Archive,
                AdditionalData = new
                {
                    RecipientId = recipient.Id,
                    recipient.ApplicationUserId
                }
            }, cancellationToken);

            await BroadcastRefreshAsync([userId], wasUnread ? -1 : 0, "Bildirim arsivlendi", "Bir bildirim arsivlendi.", "info", cancellationToken);
        }

        return OperationResult.Success("Bildirim arsivlendi.");
    }

    public async Task<byte[]> ExportExcelAsync(NotificationFilterDto filter, int userId, string roleName, CancellationToken cancellationToken = default)
    {
        _ = roleName;
        var rows = await BuildExportQuery(filter, userId)
            .OrderByDescending(x => x.Notification.CreatedDate)
            .ThenByDescending(x => x.Id)
            .Take(5000)
            .ToListAsync(cancellationToken);

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Notifications");
        var headers = new[]
        {
            "Id", "Title", "Message", "EntityType", "EntityId", "Type", "Priority", "Status", "Channel", "CreatedBy", "Recipient", "CreatedDate", "ReadDate", "IsRead", "IsArchived", "DeepLink"
        };

        for (var i = 0; i < headers.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
        }

        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            var excelRow = index + 2;
            sheet.Cell(excelRow, 1).Value = row.Id;
            sheet.Cell(excelRow, 2).Value = row.Notification.Title;
            sheet.Cell(excelRow, 3).Value = row.Notification.Message;
            sheet.Cell(excelRow, 4).Value = row.Notification.EntityType;
            sheet.Cell(excelRow, 5).Value = row.Notification.EntityId?.ToString() ?? string.Empty;
            sheet.Cell(excelRow, 6).Value = NotificationDisplayHelper.GetTypeDisplayName(row.Notification.Type);
            sheet.Cell(excelRow, 7).Value = NotificationDisplayHelper.GetPriorityDisplayName(row.Notification.Priority);
            sheet.Cell(excelRow, 8).Value = NotificationDisplayHelper.GetStatusDisplayName(ResolveStatus(row));
            sheet.Cell(excelRow, 9).Value = row.Notification.Channel.ToString();
            sheet.Cell(excelRow, 10).Value = row.Notification.CreatedBy ?? string.Empty;
            sheet.Cell(excelRow, 11).Value = row.Notification.Recipient ?? string.Empty;
            sheet.Cell(excelRow, 12).Value = row.Notification.CreatedDate;
            sheet.Cell(excelRow, 13).Value = row.ReadDate?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty;
            sheet.Cell(excelRow, 14).Value = row.IsRead ? "TRUE" : "FALSE";
            sheet.Cell(excelRow, 15).Value = row.IsArchived ? "TRUE" : "FALSE";
            sheet.Cell(excelRow, 16).Value = row.Notification.DeepLink ?? string.Empty;
        }

        sheet.Row(1).Style.Font.Bold = true;
        sheet.RangeUsed()?.SetAutoFilter();
        sheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public async Task<byte[]> ExportCsvAsync(NotificationFilterDto filter, int userId, string roleName, CancellationToken cancellationToken = default)
    {
        _ = roleName;
        var rows = await BuildExportQuery(filter, userId)
            .OrderByDescending(x => x.Notification.CreatedDate)
            .ThenByDescending(x => x.Id)
            .Take(5000)
            .ToListAsync(cancellationToken);

        var builder = new StringBuilder();
        builder.AppendLine("Id,Title,Message,EntityType,EntityId,Type,Priority,Status,Channel,CreatedBy,Recipient,CreatedDate,ReadDate,IsRead,IsArchived,DeepLink");
        foreach (var row in rows)
        {
            builder.AppendLine(string.Join(",",
                EscapeCsv(row.Id.ToString(CultureInfo.InvariantCulture)),
                EscapeCsv(row.Notification.Title),
                EscapeCsv(row.Notification.Message),
                EscapeCsv(row.Notification.EntityType),
                EscapeCsv(row.Notification.EntityId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty),
                EscapeCsv(NotificationDisplayHelper.GetTypeDisplayName(row.Notification.Type)),
                EscapeCsv(NotificationDisplayHelper.GetPriorityDisplayName(row.Notification.Priority)),
                EscapeCsv(NotificationDisplayHelper.GetStatusDisplayName(ResolveStatus(row))),
                EscapeCsv(row.Notification.Channel.ToString()),
                EscapeCsv(row.Notification.CreatedBy ?? string.Empty),
                EscapeCsv(row.Notification.Recipient ?? string.Empty),
                EscapeCsv(row.Notification.CreatedDate.ToString("O", CultureInfo.InvariantCulture)),
                EscapeCsv(row.ReadDate?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty),
                EscapeCsv(row.IsRead ? "TRUE" : "FALSE"),
                EscapeCsv(row.IsArchived ? "TRUE" : "FALSE"),
                EscapeCsv(row.Notification.DeepLink ?? string.Empty)));
        }

        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    private IQueryable<NotificationRecipient> BuildRecipientQuery(int userId)
    {
        return _context.NotificationRecipients
            .AsNoTracking()
            .Include(x => x.Notification)
            .Where(x => x.ApplicationUserId == userId && !x.Notification.IsDeleted);
    }

    private IQueryable<NotificationRecipient> BuildFilteredRecipientQuery(NotificationFilterDto filter, int userId)
    {
        var query = BuildRecipientQuery(userId);

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim();
            query = query.Where(x =>
                x.Notification.Title.Contains(term) ||
                x.Notification.Message.Contains(term) ||
                x.Notification.EntityType.Contains(term) ||
                (x.Notification.CreatedBy != null && x.Notification.CreatedBy.Contains(term)) ||
                (x.Notification.Recipient != null && x.Notification.Recipient.Contains(term)));
        }

        if (filter.Priority.HasValue)
        {
            query = query.Where(x => x.Notification.Priority == filter.Priority.Value);
        }

        if (filter.Type.HasValue)
        {
            query = query.Where(x => x.Notification.Type == filter.Type.Value);
        }

        if (filter.Status.HasValue)
        {
            query = filter.Status.Value switch
            {
                NotificationStatus.Read => query.Where(x => x.IsRead && !x.IsArchived),
                NotificationStatus.Archived => query.Where(x => x.IsArchived),
                NotificationStatus.Expired => query.Where(x => x.Notification.ExpiresAt.HasValue && x.Notification.ExpiresAt.Value < DateTime.UtcNow),
                _ => query.Where(x => !x.IsRead && !x.IsArchived)
            };
        }

        if (filter.DateFrom.HasValue)
        {
            var from = filter.DateFrom.Value.Date;
            query = query.Where(x => x.Notification.CreatedDate >= from);
        }

        if (filter.DateTo.HasValue)
        {
            var toExclusive = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(x => x.Notification.CreatedDate < toExclusive);
        }

        return query;
    }

    private IQueryable<NotificationRecipient> BuildExportQuery(NotificationFilterDto filter, int userId)
    {
        return BuildFilteredRecipientQuery(filter, userId);
    }

    private static NotificationListDto ProjectNotificationListDto(NotificationListProjection recipient)
    {
        var status = ResolveStatus(recipient);
        return new NotificationListDto
        {
            Id = recipient.RecipientId,
            NotificationId = recipient.NotificationId,
            Title = recipient.Title,
            Message = recipient.Message,
            EntityType = recipient.EntityType,
            EntityId = recipient.EntityId,
            Type = recipient.Type,
            Priority = recipient.Priority,
            Status = status,
            Channel = recipient.Channel,
            CreatedDate = recipient.CreatedDate,
            ReadDate = recipient.ReadDate,
            IsRead = recipient.IsRead,
            IsArchived = recipient.IsArchived,
            DeepLink = recipient.DeepLink,
            CreatedBy = recipient.CreatedBy,
            Recipient = recipient.Recipient,
            Icon = NotificationDisplayHelper.GetTypeIcon(recipient.Type),
            StatusText = NotificationDisplayHelper.GetStatusDisplayName(status)
        };
    }

    private static NotificationStatus ResolveStatus(NotificationListProjection recipient)
    {
        if (recipient.IsArchived)
        {
            return NotificationStatus.Archived;
        }

        if (recipient.ExpiresAt.HasValue && recipient.ExpiresAt.Value < DateTime.UtcNow)
        {
            return NotificationStatus.Expired;
        }

        return recipient.IsRead ? NotificationStatus.Read : NotificationStatus.Unread;
    }

    private static NotificationStatus ResolveStatus(NotificationRecipient recipient)
    {
        if (recipient.IsArchived)
        {
            return NotificationStatus.Archived;
        }

        if (recipient.Notification.ExpiresAt.HasValue && recipient.Notification.ExpiresAt.Value < DateTime.UtcNow)
        {
            return NotificationStatus.Expired;
        }

        return recipient.IsRead ? NotificationStatus.Read : NotificationStatus.Unread;
    }

    private static string ResolveRelatedEntityUrl(string entityType, int? entityId, string? deepLink)
    {
        if (!string.IsNullOrWhiteSpace(deepLink))
        {
            return deepLink;
        }

        if (!entityId.HasValue)
        {
            return string.Empty;
        }

        return entityType switch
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
            AuditEntities.ExcelImport => "/Import",
            AuditEntities.StockAdjustment => "/MyApprovals",
            AuditEntities.Workflow => "/MyApprovals",
            _ => string.Empty
        };
    }

    private async Task<IReadOnlyList<int>> ResolveRecipientUserIdsAsync(CreateNotificationDto dto, CancellationToken cancellationToken)
    {
        var recipientIds = new HashSet<int>();
        foreach (var userId in dto.RecipientUserIds.Where(x => x > 0))
        {
            recipientIds.Add(userId);
        }

        if (dto.RecipientRoles.Count > 0)
        {
            foreach (var role in dto.RecipientRoles.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var usersInRole = await _userManager.GetUsersInRoleAsync(role.Trim());
                foreach (var user in usersInRole.Where(x => x.Id > 0))
                {
                    recipientIds.Add(user.Id);
                }
            }
        }

        if (recipientIds.Count == 0 && dto.Type == NotificationType.SystemMessage)
        {
            var adminUsers = await _userManager.GetUsersInRoleAsync(RoleConstants.Admin);
            foreach (var admin in adminUsers.Where(x => x.Id > 0))
            {
                recipientIds.Add(admin.Id);
            }
        }

        return recipientIds.ToList();
    }

    private async Task<string> BuildRecipientSummaryAsync(IReadOnlyCollection<int> recipientIds, IReadOnlyCollection<string> recipientRoles, CancellationToken cancellationToken)
    {
        var roleNames = recipientRoles.Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (roleNames.Count > 0)
        {
            return string.Join(", ", roleNames);
        }

        var users = await _context.Users
            .AsNoTracking()
            .Where(x => recipientIds.Contains(x.Id))
            .Select(x => new { x.FullName, x.UserName })
            .ToListAsync(cancellationToken);

        if (users.Count == 0)
        {
            return "Belirlenmis alici";
        }

        return string.Join(", ", users.Select(x => string.IsNullOrWhiteSpace(x.FullName) ? x.UserName : x.FullName));
    }

    private async Task<AuditActorDto> ResolveCurrentUserAsync(CancellationToken cancellationToken)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        var userIdValue = user?.FindFirstValue(ClaimTypes.NameIdentifier);
        var displayName = user?.Identity?.Name ?? "System";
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
                displayName = string.IsNullOrWhiteSpace(applicationUser.FullName)
                    ? applicationUser.UserName ?? displayName
                    : applicationUser.FullName;
            }
        }

        return new AuditActorDto
        {
            UserId = userId,
            DisplayName = displayName
        };
    }

    private async Task<IReadOnlyList<AuditActivityDto>> GetAuditTimelineAsync(string entityType, int? entityId, CancellationToken cancellationToken)
    {
        if (!entityId.HasValue || string.IsNullOrWhiteSpace(entityType))
        {
            return [];
        }

        return await _auditService.GetEntityTimelineAsync(entityType, entityId.Value, cancellationToken);
    }

    private async Task<IReadOnlyList<WorkflowTimelineDto>> GetWorkflowTimelineAsync(string entityType, int? entityId, CancellationToken cancellationToken)
    {
        if (!entityId.HasValue || string.IsNullOrWhiteSpace(entityType))
        {
            return [];
        }

        var workflowService = _serviceProvider.GetRequiredService<IWorkflowService>();
        return await workflowService.GetEntityTimelineAsync(entityType, entityId.Value, cancellationToken);
    }

    private async Task RefreshNotificationAggregateStateAsync(int notificationId, CancellationToken cancellationToken)
    {
        var notification = await _context.Notifications
            .Include(x => x.Recipients)
            .FirstOrDefaultAsync(x => x.Id == notificationId, cancellationToken);

        if (notification is null)
        {
            return;
        }

        var recipients = notification.Recipients.ToList();
        if (recipients.Count == 0)
        {
            return;
        }

        notification.IsRead = recipients.All(x => x.IsRead);
        notification.IsArchived = recipients.All(x => x.IsArchived);

        if (notification.IsArchived)
        {
            notification.Status = NotificationStatus.Archived;
            notification.ReadDate = recipients.Where(x => x.ReadDate.HasValue).Select(x => x.ReadDate).Max();
            return;
        }

        if (notification.IsRead)
        {
            notification.Status = NotificationStatus.Read;
            notification.ReadDate = recipients.Where(x => x.ReadDate.HasValue).Select(x => x.ReadDate).Max();
            return;
        }

        notification.Status = notification.ExpiresAt.HasValue && notification.ExpiresAt.Value < DateTime.UtcNow
            ? NotificationStatus.Expired
            : NotificationStatus.Unread;
    }

    private static string NormalizeDeepLink(string? deepLink)
    {
        if (string.IsNullOrWhiteSpace(deepLink))
        {
            return string.Empty;
        }

        return deepLink.Trim();
    }

    private async Task BroadcastRefreshAsync(
        IEnumerable<int> userIds,
        int unreadCountDelta,
        string? toastTitle,
        string? toastMessage,
        string toastVariant,
        CancellationToken cancellationToken)
    {
        var safeUserIds = userIds.Where(x => x > 0).Distinct().ToList();
        if (safeUserIds.Count == 0)
        {
            return;
        }

        await _notificationBroadcaster.BroadcastAsync(new NotificationBroadcastDto
        {
            UserIds = safeUserIds,
            UnreadCountDelta = unreadCountDelta,
            ToastTitle = toastTitle,
            ToastMessage = toastMessage,
            ToastVariant = toastVariant
        }, cancellationToken);
    }

    private static string EscapeCsv(string value)
    {
        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    private sealed class AuditActorDto
    {
        public int? UserId { get; set; }
        public string DisplayName { get; set; } = "System";
    }

    private sealed class NotificationListProjection
    {
        public int RecipientId { get; set; }
        public int NotificationId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string EntityType { get; set; } = string.Empty;
        public int? EntityId { get; set; }
        public NotificationType Type { get; set; }
        public NotificationPriority Priority { get; set; }
        public NotificationChannel Channel { get; set; }
        public DateTime CreatedDate { get; set; }
        public DateTime? ReadDate { get; set; }
        public bool IsRead { get; set; }
        public bool IsArchived { get; set; }
        public string? DeepLink { get; set; }
        public string? CreatedBy { get; set; }
        public string? Recipient { get; set; }
        public DateTime? ExpiresAt { get; set; }
    }
}
