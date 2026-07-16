using StockPilot.Application.Audits.Dtos;
using StockPilot.Shared.Models;

namespace StockPilot.Web.Models.Audit;

public class AuditIndexViewModel
{
    public AuditLogFilterDto Filter { get; set; } = new();
    public PagedResult<AuditLogListDto> Logs { get; set; } = new();
}
