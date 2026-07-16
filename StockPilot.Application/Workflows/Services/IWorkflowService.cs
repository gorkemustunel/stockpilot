using StockPilot.Domain.Enums;
using StockPilot.Application.Workflows.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Application.Workflows.Services;

public interface IWorkflowService
{
    Task EnsureDefinitionsAsync(CancellationToken cancellationToken = default);
    Task EnsureInstanceAsync(WorkflowInstanceCommandDto dto, CancellationToken cancellationToken = default);
    Task RecordActionAsync(ApprovalActionCommandDto dto, CancellationToken cancellationToken = default);
    Task<OperationResult> ProcessActionAsync(int workflowInstanceId, ApprovalDecision decision, string? note = null, CancellationToken cancellationToken = default);
    Task<PagedResult<WorkflowListDto>> GetMyApprovalsAsync(WorkflowFilterDto filter, CancellationToken cancellationToken = default);
    Task<WorkflowOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WorkflowTimelineDto>> GetEntityTimelineAsync(string entityName, int entityId, CancellationToken cancellationToken = default);
    Task<byte[]> ExportExcelAsync(WorkflowFilterDto filter, CancellationToken cancellationToken = default);
    Task<byte[]> ExportCsvAsync(WorkflowFilterDto filter, CancellationToken cancellationToken = default);
}
