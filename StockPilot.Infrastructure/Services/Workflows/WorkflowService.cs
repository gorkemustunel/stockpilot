using System.Globalization;
using System.Data;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StockPilot.Application.Audits.Dtos;
using StockPilot.Application.Audits.Services;
using StockPilot.Application.Common.Services;
using StockPilot.Application.Dashboard;
using StockPilot.Application.Dashboard.Services;
using StockPilot.Application.Notifications.Dtos;
using StockPilot.Application.Notifications.Services;
using StockPilot.Application.Workflows.Dtos;
using StockPilot.Application.Workflows.Services;
using StockPilot.Domain.Entities;
using StockPilot.Domain.Enums;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Application.StockMovements.Dtos;
using StockPilot.Application.StockMovements.Services;
using StockPilot.Infrastructure.Services.Dashboard;
using StockPilot.Shared.Constants;
using StockPilot.Infrastructure.Services.Notifications;
using StockPilot.Shared.Models;

namespace StockPilot.Infrastructure.Services.Workflows;

public class WorkflowService : IWorkflowService
{
    private const string PurchaseOrderWorkflow = "Purchase Order Approval";
    private const string ReturnWorkflow = "Return Approval";
    private const string StockAdjustmentWorkflow = "Stock Adjustment Approval";

    private readonly AppDbContext _context;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IAuditService _auditService;
    private readonly INotificationService _notificationService;
    private readonly IDashboardBroadcaster _dashboardBroadcaster;
    private readonly IServiceProvider _serviceProvider;
    private readonly ICacheInvalidationService? _cacheInvalidationService;

    public WorkflowService(AppDbContext context, IHttpContextAccessor httpContextAccessor, IAuditService auditService, INotificationService notificationService, IDashboardBroadcaster dashboardBroadcaster, IServiceProvider serviceProvider, ICacheInvalidationService? cacheInvalidationService = null)
    {
        _context = context;
        _httpContextAccessor = httpContextAccessor;
        _auditService = auditService;
        _notificationService = notificationService;
        _dashboardBroadcaster = dashboardBroadcaster;
        _serviceProvider = serviceProvider;
        _cacheInvalidationService = cacheInvalidationService;
    }

    public WorkflowService(AppDbContext context, IHttpContextAccessor httpContextAccessor, IAuditService auditService, IDashboardBroadcaster dashboardBroadcaster, IServiceProvider serviceProvider)
        : this(context, httpContextAccessor, auditService, NullNotificationService.Instance, dashboardBroadcaster, serviceProvider)
    {
    }

    public WorkflowService(AppDbContext context, IHttpContextAccessor httpContextAccessor, IAuditService auditService, IServiceProvider serviceProvider)
        : this(context, httpContextAccessor, auditService, NullNotificationService.Instance, NullDashboardBroadcaster.Instance, serviceProvider)
    {
    }

    public async Task EnsureDefinitionsAsync(CancellationToken cancellationToken = default)
    {
        await EnsureDefinitionAsync(
            PurchaseOrderWorkflow,
            AuditEntities.PurchaseOrder,
            "Satin alma siparisleri icin onay ve teslim alma akisi.",
            [
                Step("Draft", "Taslak", 1, null),
                Step("Submitted", "Onaya Gonderildi", 2, RoleConstants.Manager),
                Step("Approved", "Onaylandi", 3, RoleConstants.Manager),
                Step("Received", "Mal Kabul", 4, RoleConstants.Warehouse),
                Step("Completed", "Tamamlandi", 5, null, true)
            ],
            cancellationToken);

        await EnsureDefinitionAsync(
            ReturnWorkflow,
            AuditEntities.Return,
            "Iadeler icin yonetici ve muhasebe onay akisi.",
            [
                Step("Pending", "Beklemede", 1, RoleConstants.Manager),
                Step("ManagerApproval", "Yonetici Onayi", 2, RoleConstants.Manager),
                Step("AccountingApproval", "Muhasebe Onayi", 3, RoleConstants.Accounting),
                Step("Completed", "Tamamlandi", 4, null, true)
            ],
            cancellationToken);

        await EnsureDefinitionAsync(
            StockAdjustmentWorkflow,
            AuditEntities.StockAdjustment,
            "Stok duzeltmeleri icin onay akisi.",
            [
                Step("Created", "Olusturuldu", 1, RoleConstants.Warehouse),
                Step("WaitingApproval", "Onay Bekliyor", 2, RoleConstants.Manager),
                Step("Approved", "Onaylandi", 3, RoleConstants.Manager),
                Step("Applied", "Uygulandi", 4, null, true)
            ],
            cancellationToken);
    }

    public async Task EnsureInstanceAsync(WorkflowInstanceCommandDto dto, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dto.EntityName))
        {
            return;
        }

        var entityName = dto.EntityName.Trim();
        var allowZeroEntityId = string.Equals(entityName, AuditEntities.StockAdjustment, StringComparison.OrdinalIgnoreCase);

        if (dto.EntityId <= 0 && !allowZeroEntityId)
        {
            return;
        }

        await EnsureDefinitionsAsync(cancellationToken);
        var definition = await _context.WorkflowDefinitions
            .FirstOrDefaultAsync(x => x.EntityName == entityName, cancellationToken);

        if (definition is null)
        {
            return;
        }

        var exists = await _context.WorkflowInstances
            .AnyAsync(x => x.EntityName == entityName && x.EntityId == dto.EntityId, cancellationToken);

        if (exists)
        {
            return;
        }

        var actor = await ResolveActorAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var initialStatus = dto.InitialStatus ?? WorkflowInstanceStatus.Created;
        var initialStepKey = string.IsNullOrWhiteSpace(dto.InitialStepKey)
            ? (initialStatus == WorkflowInstanceStatus.WaitingApproval ? "WaitingApproval" : "Created")
            : dto.InitialStepKey.Trim();
        var instance = new WorkflowInstance
        {
            WorkflowDefinitionId = definition.Id,
            EntityName = entityName,
            EntityId = dto.EntityId,
            EntityDisplayName = string.IsNullOrWhiteSpace(dto.EntityDisplayName) ? $"{entityName} #{dto.EntityId}" : dto.EntityDisplayName.Trim(),
            CurrentStepKey = initialStepKey,
            Status = initialStatus,
            Priority = string.IsNullOrWhiteSpace(dto.Priority) ? "Normal" : dto.Priority.Trim(),
            PayloadJson = dto.PayloadJson,
            StartedAtUtc = now,
            CreatedByUserId = actor.UserId,
            CreatedDate = now
        };

        _context.WorkflowInstances.Add(instance);
        await _context.SaveChangesAsync(cancellationToken);

        if (allowZeroEntityId && instance.EntityId <= 0)
        {
            instance.EntityId = instance.Id;
            instance.EntityDisplayName = string.IsNullOrWhiteSpace(dto.EntityDisplayName)
                ? $"{entityName} #{instance.Id}"
                : dto.EntityDisplayName.Trim();
            instance.UpdatedDate = now;
            await _context.SaveChangesAsync(cancellationToken);
        }

        _context.ApprovalHistories.Add(new ApprovalHistory
        {
            WorkflowInstanceId = instance.Id,
            Decision = ApprovalDecision.Created,
            FromStepKey = instance.CurrentStepKey,
            ToStepKey = instance.CurrentStepKey,
            UserId = actor.UserId,
            UserName = actor.UserName,
            Role = actor.Role,
            Note = "Workflow instance olusturuldu.",
            IpAddress = actor.IpAddress,
            UserAgent = actor.UserAgent,
            DecisionDateUtc = now,
            CreatedDate = now
        });

        await _context.SaveChangesAsync(cancellationToken);

        if (string.Equals(initialStepKey, "WaitingApproval", StringComparison.OrdinalIgnoreCase) ||
            initialStatus == WorkflowInstanceStatus.WaitingApproval)
        {
            await NotifyWorkflowStepWaitingAsync(instance, cancellationToken);
        }
    }

    public async Task RecordActionAsync(ApprovalActionCommandDto dto, CancellationToken cancellationToken = default)
    {
        if (dto.EntityId <= 0 || string.IsNullOrWhiteSpace(dto.EntityName))
        {
            return;
        }

        await EnsureDefinitionsAsync(cancellationToken);
        var instance = await _context.WorkflowInstances
            .Include(x => x.WorkflowDefinition)
            .FirstOrDefaultAsync(x => x.EntityName == dto.EntityName && x.EntityId == dto.EntityId, cancellationToken);

        if (instance is null)
        {
            await EnsureInstanceAsync(new WorkflowInstanceCommandDto
            {
                EntityName = dto.EntityName,
                EntityId = dto.EntityId,
                EntityDisplayName = $"{dto.EntityName} #{dto.EntityId}",
                InitialStepKey = ResolveDefaultStep(dto.EntityName)
            }, cancellationToken);

            instance = await _context.WorkflowInstances
                .Include(x => x.WorkflowDefinition)
                .FirstOrDefaultAsync(x => x.EntityName == dto.EntityName && x.EntityId == dto.EntityId, cancellationToken);
        }

        if (instance is null)
        {
            return;
        }

        var actor = await ResolveActorAsync(cancellationToken);
        var now = DateTime.UtcNow;
        var fromStep = instance.CurrentStepKey;
        var toStep = string.IsNullOrWhiteSpace(dto.ToStepKey)
            ? ResolveTargetStep(instance.EntityName, dto.Decision, fromStep)
            : dto.ToStepKey.Trim();

        instance.CurrentStepKey = toStep ?? fromStep;
        instance.Status = ResolveStatus(dto.Decision, instance.CurrentStepKey);
        instance.CompletedAtUtc = instance.Status is WorkflowInstanceStatus.Completed or WorkflowInstanceStatus.Rejected or WorkflowInstanceStatus.Cancelled or WorkflowInstanceStatus.Applied
            ? now
            : null;
        instance.UpdatedDate = now;

        _context.ApprovalHistories.Add(new ApprovalHistory
        {
            WorkflowInstanceId = instance.Id,
            Decision = dto.Decision,
            FromStepKey = fromStep,
            ToStepKey = toStep,
            UserId = actor.UserId,
            UserName = actor.UserName,
            Role = actor.Role,
            Note = dto.Note,
            IpAddress = actor.IpAddress,
            UserAgent = actor.UserAgent,
            DecisionDateUtc = now,
            CreatedDate = now
        });

        await _context.SaveChangesAsync(cancellationToken);
        await WriteAuditAsync(instance, dto.Decision, fromStep, toStep, dto.Note, cancellationToken);
        await NotifyWorkflowStepWaitingAsync(instance, cancellationToken);
    }

    public async Task<OperationResult> ProcessActionAsync(int workflowInstanceId, ApprovalDecision decision, string? note = null, CancellationToken cancellationToken = default)
    {
        if (workflowInstanceId <= 0)
        {
            return OperationResult.Failure("Workflow islemi tamamlanamadi.", "Gecersiz workflow kaydi.");
        }

        if (decision is not (ApprovalDecision.Approve or ApprovalDecision.Reject or ApprovalDecision.RequestRevision or ApprovalDecision.Cancel))
        {
            return OperationResult.Failure("Workflow islemi tamamlanamadi.", "Gecersiz karar.");
        }

        await EnsureDefinitionsAsync(cancellationToken);
        var actor = await ResolveActorAsync(cancellationToken);
        if (!IsPrivilegedWorkflowActor(actor.Role))
        {
            return OperationResult.Failure("Workflow islemi tamamlanamadi.", "Bu islem icin yetkiniz yok.");
        }

        var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT 1 FROM [WorkflowInstances] WITH (UPDLOCK, ROWLOCK, HOLDLOCK) WHERE [Id] = {workflowInstanceId}",
                cancellationToken);

            var instance = await _context.WorkflowInstances
                .Include(x => x.WorkflowDefinition)
                .ThenInclude(x => x.Steps)
                .FirstOrDefaultAsync(x => x.Id == workflowInstanceId, cancellationToken);

            if (instance is null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return OperationResult.Failure("Workflow islemi tamamlanamadi.", "Workflow kaydi bulunamadi.");
            }

            if (instance.Status is WorkflowInstanceStatus.Rejected or WorkflowInstanceStatus.Cancelled or WorkflowInstanceStatus.Applied or WorkflowInstanceStatus.Completed)
            {
                await transaction.RollbackAsync(cancellationToken);
                return OperationResult.Failure("Already Processed");
            }

            var fromStep = instance.CurrentStepKey;

            if (instance.EntityName == AuditEntities.StockAdjustment && decision == ApprovalDecision.Approve)
            {
                if (instance.Status == WorkflowInstanceStatus.Applied)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return OperationResult.Failure("Already Processed");
                }

                var payload = DeserializeAdjustmentPayload(instance.PayloadJson);
                if (payload is null)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return OperationResult.Failure("Workflow islemi tamamlanamadi.", "Stok duzeltme payload bulunamadi.");
                }

                var stockMovementService = _serviceProvider.GetRequiredService<IStockMovementService>();
                var applyResult = await stockMovementService.ApplyAdjustmentAsync(payload);
                if (!applyResult.Succeeded)
                {
                    await transaction.RollbackAsync(cancellationToken);
                    return applyResult;
                }

                await RecordActionAsync(new ApprovalActionCommandDto
                {
                    EntityName = instance.EntityName,
                    EntityId = instance.EntityId,
                    Decision = ApprovalDecision.Approve,
                    ToStepKey = "Applied",
                    Note = note ?? "Stok duzeltme workflow onaylandi."
                }, cancellationToken);

                await NotifyWorkflowDecisionAsync(instance, ApprovalDecision.Approve, note, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                await PublishWorkflowUpdateAsync(instance, ApprovalDecision.Approve, note);
                if (_cacheInvalidationService is not null)
                {
                    await _cacheInvalidationService.InvalidateDashboardAsync(cancellationToken);
                    await _cacheInvalidationService.InvalidateReportsAsync(cancellationToken);
                    await _cacheInvalidationService.InvalidateForecastsAsync(cancellationToken);
                }
                return OperationResult.Success("Stok duzeltmesi onaylandi ve uygulandi.");
            }

            var toStep = ResolveTargetStep(instance.EntityName, decision, fromStep);
            await RecordActionAsync(new ApprovalActionCommandDto
            {
                EntityName = instance.EntityName,
                EntityId = instance.EntityId,
                Decision = decision,
                ToStepKey = toStep,
                Note = note
            }, cancellationToken);

            if (decision is ApprovalDecision.Approve or ApprovalDecision.Reject or ApprovalDecision.RequestRevision)
            {
                await NotifyWorkflowDecisionAsync(instance, decision, note, cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
            await PublishWorkflowUpdateAsync(instance, decision, note);
            if (_cacheInvalidationService is not null)
            {
                await _cacheInvalidationService.InvalidateDashboardAsync(cancellationToken);
                await _cacheInvalidationService.InvalidateReportsAsync(cancellationToken);
                await _cacheInvalidationService.InvalidateForecastsAsync(cancellationToken);
            }
            return OperationResult.Success("Workflow islemi tamamlandi.");
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return OperationResult.Failure("Already Processed");
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync(cancellationToken);
            return OperationResult.Failure("Workflow islemi tamamlanamadi.", "Veritabani hatasi olustu.");
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<PagedResult<WorkflowListDto>> GetMyApprovalsAsync(WorkflowFilterDto filter, CancellationToken cancellationToken = default)
    {
        await EnsureDefinitionsAsync(cancellationToken);
        var actor = await ResolveActorAsync(cancellationToken);
        var page = filter.Page <= 0 ? 1 : filter.Page;
        var pageSize = filter.PageSize <= 0 ? 20 : filter.PageSize;
        var query = BuildInstanceQuery(filter, actor.Role);

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(x => x.StartedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new WorkflowListDto
            {
                Id = x.Id,
                EntityName = x.EntityName,
                EntityId = x.EntityId,
                EntityDisplayName = x.EntityDisplayName,
                WorkflowName = x.WorkflowDefinition.Name,
                CurrentStep = x.CurrentStepKey,
                RequiredRole = x.WorkflowDefinition.Steps
                    .Where(s => s.StepKey == x.CurrentStepKey)
                    .Select(s => s.RequiredRole ?? "-")
                    .FirstOrDefault() ?? "-",
                Priority = x.Priority,
                Status = x.Status.ToString(),
                StartedAtUtc = x.StartedAtUtc,
                CompletedAtUtc = x.CompletedAtUtc,
                DetailUrl = ResolveEntityUrl(x.EntityName, x.EntityId)
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<WorkflowListDto>
        {
            Items = items,
            Page = page,
            PageSize = pageSize,
            TotalCount = totalCount,
            TotalPages = totalCount == 0 ? 1 : (int)Math.Ceiling(totalCount / (double)pageSize)
        };
    }

    public async Task<WorkflowOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        await EnsureDefinitionsAsync(cancellationToken);
        var actor = await ResolveActorAsync(cancellationToken);
        var today = DateTime.UtcNow.Date;

        var pending = await _context.WorkflowInstances
            .AsNoTracking()
            .CountAsync(x => x.Status == WorkflowInstanceStatus.WaitingApproval || x.Status == WorkflowInstanceStatus.Created, cancellationToken);

        var todayApprovals = await _context.ApprovalHistories
            .AsNoTracking()
            .CountAsync(x => x.DecisionDateUtc >= today && x.Decision != ApprovalDecision.Created, cancellationToken);

        var rejected = await _context.WorkflowInstances
            .AsNoTracking()
            .CountAsync(x => x.Status == WorkflowInstanceStatus.Rejected, cancellationToken);

        var mine = await BuildInstanceQuery(new WorkflowFilterDto(), actor.Role)
            .CountAsync(cancellationToken);

        return new WorkflowOverviewDto
        {
            PendingApprovalCount = pending,
            TodayApprovalCount = todayApprovals,
            RejectedCount = rejected,
            MyPendingCount = mine
        };
    }

    public async Task<IReadOnlyList<WorkflowTimelineDto>> GetEntityTimelineAsync(string entityName, int entityId, CancellationToken cancellationToken = default)
    {
        return await _context.ApprovalHistories
            .AsNoTracking()
            .Where(x => x.WorkflowInstance.EntityName == entityName && x.WorkflowInstance.EntityId == entityId)
            .OrderByDescending(x => x.DecisionDateUtc)
            .ThenByDescending(x => x.Id)
            .Take(20)
            .Select(x => new WorkflowTimelineDto
            {
                Id = x.Id,
                Decision = x.Decision.ToString(),
                FromStep = x.FromStepKey,
                ToStep = x.ToStepKey,
                UserName = x.UserName,
                Role = x.Role,
                Note = x.Note,
                DecisionDateUtc = x.DecisionDateUtc
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<byte[]> ExportExcelAsync(WorkflowFilterDto filter, CancellationToken cancellationToken = default)
    {
        var rows = await BuildHistoryExportQuery(filter).Take(5000).ToListAsync(cancellationToken);
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("ApprovalHistory");
        var headers = new[] { "DecisionDateUtc", "Entity", "EntityId", "Record", "Decision", "From", "To", "User", "Role", "Note" };
        for (var i = 0; i < headers.Length; i++)
        {
            sheet.Cell(1, i + 1).Value = headers[i];
        }

        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var rowIndex = i + 2;
            sheet.Cell(rowIndex, 1).Value = row.DecisionDateUtc;
            sheet.Cell(rowIndex, 2).Value = row.EntityName;
            sheet.Cell(rowIndex, 3).Value = row.EntityId;
            sheet.Cell(rowIndex, 4).Value = row.EntityDisplayName;
            sheet.Cell(rowIndex, 5).Value = row.Decision;
            sheet.Cell(rowIndex, 6).Value = row.FromStep;
            sheet.Cell(rowIndex, 7).Value = row.ToStep ?? string.Empty;
            sheet.Cell(rowIndex, 8).Value = row.UserName;
            sheet.Cell(rowIndex, 9).Value = row.Role;
            sheet.Cell(rowIndex, 10).Value = row.Note ?? string.Empty;
        }

        sheet.Row(1).Style.Font.Bold = true;
        sheet.SheetView.FreezeRows(1);
        sheet.RangeUsed()?.SetAutoFilter();
        sheet.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public async Task<byte[]> ExportCsvAsync(WorkflowFilterDto filter, CancellationToken cancellationToken = default)
    {
        var rows = await BuildHistoryExportQuery(filter).Take(5000).ToListAsync(cancellationToken);
        var builder = new StringBuilder();
        builder.AppendLine("DecisionDateUtc,Entity,EntityId,Record,Decision,From,To,User,Role,Note");
        foreach (var row in rows)
        {
            builder.AppendLine(string.Join(",",
                EscapeCsv(row.DecisionDateUtc.ToString("O", CultureInfo.InvariantCulture)),
                EscapeCsv(row.EntityName),
                EscapeCsv(row.EntityId.ToString(CultureInfo.InvariantCulture)),
                EscapeCsv(row.EntityDisplayName),
                EscapeCsv(row.Decision),
                EscapeCsv(row.FromStep),
                EscapeCsv(row.ToStep ?? string.Empty),
                EscapeCsv(row.UserName),
                EscapeCsv(row.Role),
                EscapeCsv(row.Note ?? string.Empty)));
        }

        return Encoding.UTF8.GetBytes(builder.ToString());
    }

    private async Task EnsureDefinitionAsync(string name, string entityName, string description, IReadOnlyList<SeedStep> steps, CancellationToken cancellationToken)
    {
        var definition = await _context.WorkflowDefinitions
            .Include(x => x.Steps)
            .ThenInclude(x => x.Actions)
            .FirstOrDefaultAsync(x => x.EntityName == entityName, cancellationToken);

        if (definition is null)
        {
            definition = new WorkflowDefinition
            {
                Name = name,
                EntityName = entityName,
                Description = description,
                IsActive = true,
                CreatedDate = DateTime.UtcNow
            };
            _context.WorkflowDefinitions.Add(definition);
            await _context.SaveChangesAsync(cancellationToken);
        }

        foreach (var seed in steps)
        {
            var step = definition.Steps.FirstOrDefault(x => x.StepKey == seed.StepKey);
            if (step is null)
            {
                step = new WorkflowStep
                {
                    WorkflowDefinitionId = definition.Id,
                    StepKey = seed.StepKey,
                    DisplayName = seed.DisplayName,
                    Sequence = seed.Sequence,
                    RequiredRole = seed.RequiredRole,
                    IsTerminal = seed.IsTerminal,
                    CreatedDate = DateTime.UtcNow
                };
                _context.WorkflowSteps.Add(step);
            }
            else
            {
                step.DisplayName = seed.DisplayName;
                step.Sequence = seed.Sequence;
                step.RequiredRole = seed.RequiredRole;
                step.IsTerminal = seed.IsTerminal;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<WorkflowInstance> BuildInstanceQuery(WorkflowFilterDto filter, string currentRole)
    {
        var query = _context.WorkflowInstances
            .AsNoTracking()
            .Include(x => x.WorkflowDefinition)
            .ThenInclude(x => x.Steps)
            .Where(x => x.Status == WorkflowInstanceStatus.Created ||
                        x.Status == WorkflowInstanceStatus.WaitingApproval ||
                        x.Status == WorkflowInstanceStatus.Approved ||
                        x.Status == WorkflowInstanceStatus.RevisionRequested);

        if (!string.Equals(currentRole, RoleConstants.Admin, StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(x => x.WorkflowDefinition.Steps.Any(s =>
                s.StepKey == x.CurrentStepKey &&
                (s.RequiredRole == currentRole || s.RequiredRole == RoleConstants.Manager && currentRole == RoleConstants.Manager)));
        }

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.Trim();
            query = query.Where(x => x.EntityDisplayName.Contains(term) || x.EntityName.Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(filter.EntityName))
        {
            var entityName = filter.EntityName.Trim();
            query = query.Where(x => x.EntityName == entityName);
        }

        if (!string.IsNullOrWhiteSpace(filter.Priority))
        {
            var priority = filter.Priority.Trim();
            query = query.Where(x => x.Priority == priority);
        }

        if (!string.IsNullOrWhiteSpace(filter.Status) && Enum.TryParse<WorkflowInstanceStatus>(filter.Status, true, out var status))
        {
            query = query.Where(x => x.Status == status);
        }

        if (filter.DateFrom.HasValue)
        {
            query = query.Where(x => x.StartedAtUtc >= filter.DateFrom.Value.Date);
        }

        if (filter.DateTo.HasValue)
        {
            var to = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(x => x.StartedAtUtc < to);
        }

        return query;
    }

    private IQueryable<ApprovalHistoryExportRowDto> BuildHistoryExportQuery(WorkflowFilterDto filter)
    {
        var query = _context.ApprovalHistories.AsNoTracking().AsQueryable();

        if (filter.DateFrom.HasValue)
        {
            query = query.Where(x => x.DecisionDateUtc >= filter.DateFrom.Value.Date);
        }

        if (filter.DateTo.HasValue)
        {
            var to = filter.DateTo.Value.Date.AddDays(1);
            query = query.Where(x => x.DecisionDateUtc < to);
        }

        if (!string.IsNullOrWhiteSpace(filter.EntityName))
        {
            var entity = filter.EntityName.Trim();
            query = query.Where(x => x.WorkflowInstance.EntityName == entity);
        }

        return query
            .OrderByDescending(x => x.DecisionDateUtc)
            .Select(x => new ApprovalHistoryExportRowDto
            {
                DecisionDateUtc = x.DecisionDateUtc,
                EntityName = x.WorkflowInstance.EntityName,
                EntityId = x.WorkflowInstance.EntityId,
                EntityDisplayName = x.WorkflowInstance.EntityDisplayName,
                Decision = x.Decision.ToString(),
                FromStep = x.FromStepKey,
                ToStep = x.ToStepKey,
                UserName = x.UserName,
                Role = x.Role,
                Note = x.Note
            });
    }

    private async Task<WorkflowActorContext> ResolveActorAsync(CancellationToken cancellationToken)
    {
        var user = _httpContextAccessor.HttpContext?.User;
        var userIdValue = user?.FindFirstValue(ClaimTypes.NameIdentifier);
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

        return new WorkflowActorContext
        {
            UserId = userId,
            UserName = userName,
            Role = role,
            IpAddress = _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString(),
            UserAgent = _httpContextAccessor.HttpContext?.Request.Headers.UserAgent.ToString()
        };
    }

    private async Task WriteAuditAsync(WorkflowInstance instance, ApprovalDecision decision, string fromStep, string? toStep, string? note, CancellationToken cancellationToken)
    {
        var action = decision switch
        {
            ApprovalDecision.Approve => AuditActions.Approve,
            ApprovalDecision.Reject => AuditActions.Reject,
            ApprovalDecision.RequestRevision => AuditActions.RequestRevision,
            ApprovalDecision.Cancel => AuditActions.Cancel,
            ApprovalDecision.Apply => AuditActions.StockApplied,
            _ => AuditActions.StatusChange
        };

        await _auditService.WriteAsync(new AuditWriteDto
        {
            EntityName = AuditEntities.Workflow,
            EntityId = instance.Id,
            Action = action,
            AdditionalData = new
            {
                instance.EntityName,
                instance.EntityId,
                instance.EntityDisplayName,
                FromStep = fromStep,
                ToStep = toStep,
                Decision = decision.ToString(),
                Note = note
            }
        }, cancellationToken);
    }

    private async Task NotifyWorkflowStepWaitingAsync(WorkflowInstance instance, CancellationToken cancellationToken)
    {
        var requiredRole = await ResolveRequiredRoleAsync(instance.WorkflowDefinitionId, instance.CurrentStepKey, cancellationToken);
        if (string.IsNullOrWhiteSpace(requiredRole))
        {
            return;
        }

        var recipients = new List<string> { requiredRole.Trim() };
        if (!string.Equals(requiredRole, RoleConstants.Admin, StringComparison.OrdinalIgnoreCase))
        {
            recipients.Add(RoleConstants.Admin);
        }

        var notificationType = instance.EntityName == AuditEntities.StockAdjustment
            ? NotificationType.StockAdjustmentWaitingApproval
            : NotificationType.WorkflowWaitingApproval;

        await _notificationService.CreateAsync(new CreateNotificationDto
        {
            Type = notificationType,
            Priority = NotificationPriority.High,
            Channel = NotificationChannel.InApp,
            Title = $"Onay Bekleyen {instance.EntityDisplayName}",
            Message = $"{instance.EntityDisplayName} icin {GetRoleDisplayName(requiredRole)} onayi bekliyor.",
            EntityType = instance.EntityName,
            EntityId = instance.EntityId,
            RecipientRoles = recipients,
            CreatedByUserId = instance.CreatedByUserId,
            CreatedBy = ResolveCurrentActorName(),
            DeepLink = ResolveEntityUrl(instance.EntityName, instance.EntityId),
            IsRead = false,
            IsArchived = false
        }, cancellationToken);
    }

    private async Task NotifyWorkflowDecisionAsync(WorkflowInstance instance, ApprovalDecision decision, string? note, CancellationToken cancellationToken)
    {
        if (!instance.CreatedByUserId.HasValue)
        {
            return;
        }

        var notificationType = decision switch
        {
            ApprovalDecision.Approve => NotificationType.WorkflowApproved,
            ApprovalDecision.Reject => NotificationType.WorkflowRejected,
            ApprovalDecision.RequestRevision => NotificationType.WorkflowRevisionRequested,
            _ => NotificationType.SystemMessage
        };

        if (notificationType == NotificationType.SystemMessage)
        {
            return;
        }

        await _notificationService.CreateAsync(new CreateNotificationDto
        {
            Type = notificationType,
            Priority = decision == ApprovalDecision.RequestRevision ? NotificationPriority.Normal : NotificationPriority.High,
            Channel = NotificationChannel.InApp,
            Title = $"{instance.EntityDisplayName} icin karar verildi",
            Message = BuildDecisionMessage(instance.EntityDisplayName, decision, note),
            EntityType = instance.EntityName,
            EntityId = instance.EntityId,
            RecipientUserIds = [instance.CreatedByUserId.Value],
            CreatedByUserId = GetCurrentUserId(),
            CreatedBy = ResolveCurrentActorName(),
            DeepLink = ResolveEntityUrl(instance.EntityName, instance.EntityId),
            IsRead = false,
            IsArchived = false
        }, cancellationToken);
    }

    private async Task<string?> ResolveRequiredRoleAsync(int workflowDefinitionId, string currentStepKey, CancellationToken cancellationToken)
    {
        return await _context.WorkflowSteps
            .AsNoTracking()
            .Where(x => x.WorkflowDefinitionId == workflowDefinitionId && x.StepKey == currentStepKey)
            .Select(x => x.RequiredRole)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static string BuildDecisionMessage(string entityDisplayName, ApprovalDecision decision, string? note)
    {
        var baseMessage = decision switch
        {
            ApprovalDecision.Approve => $"{entityDisplayName} onaylandi.",
            ApprovalDecision.Reject => $"{entityDisplayName} reddedildi.",
            ApprovalDecision.RequestRevision => $"{entityDisplayName} icin revizyon istendi.",
            _ => $"{entityDisplayName} icin workflow karari olustu."
        };

        if (string.IsNullOrWhiteSpace(note))
        {
            return baseMessage;
        }

        return $"{baseMessage} Not: {note.Trim()}";
    }

    private int? GetCurrentUserId()
    {
        var userIdValue = _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(userIdValue, out var userId) ? userId : null;
    }

    private string ResolveCurrentActorName()
    {
        var user = _httpContextAccessor.HttpContext?.User;
        return user?.Identity?.Name ?? "System";
    }

    private static string GetRoleDisplayName(string roleName)
    {
        return roleName switch
        {
            RoleConstants.Admin => "yonetici",
            RoleConstants.Manager => "yonetici",
            RoleConstants.Warehouse => "depo kullanicisi",
            RoleConstants.Sales => "satis kullanicisi",
            RoleConstants.Accounting => "muhasebe kullanicisi",
            _ => "kullanici"
        };
    }

    private static WorkflowInstanceStatus ResolveStatus(ApprovalDecision decision, string currentStep)
    {
        return decision switch
        {
            ApprovalDecision.Reject => WorkflowInstanceStatus.Rejected,
            ApprovalDecision.RequestRevision => WorkflowInstanceStatus.RevisionRequested,
            ApprovalDecision.Cancel => WorkflowInstanceStatus.Cancelled,
            ApprovalDecision.Apply => WorkflowInstanceStatus.Applied,
            ApprovalDecision.Complete => WorkflowInstanceStatus.Completed,
            ApprovalDecision.Approve when currentStep is "Completed" => WorkflowInstanceStatus.Completed,
            ApprovalDecision.Approve when currentStep is "Applied" => WorkflowInstanceStatus.Applied,
            ApprovalDecision.Approve => WorkflowInstanceStatus.Approved,
            _ => WorkflowInstanceStatus.WaitingApproval
        };
    }

    private static string ResolveDefaultStep(string entityName)
    {
        return entityName switch
        {
            AuditEntities.PurchaseOrder => "Draft",
            AuditEntities.Return => "Pending",
            AuditEntities.StockAdjustment => "WaitingApproval",
            _ => "Created"
        };
    }

    private static string? ResolveTargetStep(string entityName, ApprovalDecision decision, string fromStep)
    {
        if (decision == ApprovalDecision.Reject)
        {
            return "Rejected";
        }

        if (decision == ApprovalDecision.RequestRevision)
        {
            return "Revision";
        }

        if (decision == ApprovalDecision.Cancel)
        {
            return "Cancelled";
        }

        return entityName switch
        {
            AuditEntities.PurchaseOrder => fromStep switch
            {
                "Draft" => "Submitted",
                "Submitted" => "Approved",
                "Approved" => "Received",
                "Received" => "Completed",
                _ => fromStep
            },
            AuditEntities.Return => fromStep switch
            {
                "Pending" => "ManagerApproval",
                "ManagerApproval" => "AccountingApproval",
                "AccountingApproval" => "Completed",
                _ => fromStep
            },
            AuditEntities.StockAdjustment => fromStep switch
            {
                "Created" => "WaitingApproval",
                "WaitingApproval" => "Approved",
                "Approved" => "Applied",
                _ => fromStep
            },
            _ => fromStep
        };
    }

    private static string? ResolveEntityUrl(string entityName, int entityId)
    {
        return entityName switch
        {
            AuditEntities.PurchaseOrder => $"/PurchaseOrders/Detail/{entityId}",
            AuditEntities.Return => $"/Returns/Detail/{entityId}",
            AuditEntities.StockAdjustment => null,
            _ => null
        };
    }

    private static bool IsPrivilegedWorkflowActor(string role)
    {
        return string.Equals(role, RoleConstants.Admin, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(role, RoleConstants.Manager, StringComparison.OrdinalIgnoreCase);
    }

    private async Task PublishWorkflowUpdateAsync(WorkflowInstance instance, ApprovalDecision decision, string? note)
    {
        if (decision is not (ApprovalDecision.Approve or ApprovalDecision.Reject or ApprovalDecision.RequestRevision or ApprovalDecision.Cancel))
        {
            return;
        }

        try
        {
            var chartDeltas = new List<DashboardChartDeltaDto>();
            var kpiDeltas = new List<DashboardKpiDeltaDto>();

            if (decision == ApprovalDecision.Approve || decision == ApprovalDecision.Reject)
            {
                kpiDeltas.Add(new DashboardKpiDeltaDto { Key = "pending-approvals", Delta = -1 });
                if (decision == ApprovalDecision.Reject)
                {
                    kpiDeltas.Add(new DashboardKpiDeltaDto { Key = "rejected-count", Delta = 1 });
                }
                else
                {
                    kpiDeltas.Add(new DashboardKpiDeltaDto { Key = "approved-count", Delta = 1 });
                }

                chartDeltas.Add(new DashboardChartDeltaDto
                {
                    ChartKey = "workflowStatusDistribution",
                    Label = "Bekleyen",
                    SeriesDeltas = [ new DashboardChartSeriesDeltaDto { SeriesLabel = "Workflow", Delta = -1 } ]
                });
                chartDeltas.Add(new DashboardChartDeltaDto
                {
                    ChartKey = "workflowStatusDistribution",
                    Label = decision == ApprovalDecision.Reject ? "Reddedilen" : "Onaylanan",
                    SeriesDeltas = [ new DashboardChartSeriesDeltaDto { SeriesLabel = "Workflow", Delta = 1 } ]
                });
            }

            await _dashboardBroadcaster.BroadcastAsync(new DashboardLiveUpdateDto
            {
                EventType = "workflow-decision",
                KpiDeltas = kpiDeltas,
                ChartDeltas = chartDeltas,
                Activities =
                [
                    new AuditActivityDto
                    {
                        EntityName = AuditEntities.Workflow,
                        EntityId = instance.Id,
                        Action = decision switch
                        {
                            ApprovalDecision.Approve => AuditActions.Approve,
                            ApprovalDecision.Reject => AuditActions.Reject,
                            ApprovalDecision.RequestRevision => AuditActions.RequestRevision,
                            ApprovalDecision.Cancel => AuditActions.Cancel,
                            _ => AuditActions.StatusChange
                        },
                        UserName = ResolveCurrentActorName(),
                        Role = _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Role) ?? "System",
                        TimestampUtc = DateTime.UtcNow,
                        Success = true,
                        Icon = "bi bi-ui-checks-grid",
                        Title = "Workflow karari verildi",
                        Description = $"{instance.EntityDisplayName} icin karar: {decision}. {note}".Trim(),
                        DetailUrl = ResolveEntityUrl(instance.EntityName, instance.EntityId)
                    }
                ]
            });
        }
        catch
        {
        }
    }

    private static CreateStockMovementDto? DeserializeAdjustmentPayload(string? payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<CreateStockMovementDto>(payloadJson);
        }
        catch
        {
            return null;
        }
    }

    private static SeedStep Step(string key, string displayName, int sequence, string? requiredRole, bool isTerminal = false)
    {
        return new SeedStep(key, displayName, sequence, requiredRole, isTerminal);
    }

    private static string EscapeCsv(string value)
    {
        return $"\"{value.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    private sealed record SeedStep(string StepKey, string DisplayName, int Sequence, string? RequiredRole, bool IsTerminal);

    private sealed class WorkflowActorContext
    {
        public int? UserId { get; set; }
        public string UserName { get; set; } = "System";
        public string Role { get; set; } = "System";
        public string? IpAddress { get; set; }
        public string? UserAgent { get; set; }
    }
}
