using StockPilot.Application.PurchaseOrders.Dtos;
using StockPilot.Domain.Enums;

namespace StockPilot.Application.PurchaseOrders;

public static class PurchaseOrderStatusWorkflow
{
    private static readonly IReadOnlyDictionary<PurchaseOrderStatus, PurchaseOrderStatus[]> TransitionMap =
        new Dictionary<PurchaseOrderStatus, PurchaseOrderStatus[]>
        {
            [PurchaseOrderStatus.Draft] = [PurchaseOrderStatus.Approved, PurchaseOrderStatus.Cancelled],
            [PurchaseOrderStatus.Approved] = [PurchaseOrderStatus.Ordered, PurchaseOrderStatus.Cancelled],
            [PurchaseOrderStatus.Ordered] = [PurchaseOrderStatus.Received, PurchaseOrderStatus.Cancelled],
            [PurchaseOrderStatus.Received] = [PurchaseOrderStatus.Completed],
            [PurchaseOrderStatus.Completed] = [],
            [PurchaseOrderStatus.Cancelled] = []
        };

    public static PurchaseOrderStatus Normalize(PurchaseOrderStatus status)
    {
        return status == 0 ? PurchaseOrderStatus.Draft : status;
    }

    public static bool CanEdit(PurchaseOrderStatus status)
    {
        var normalizedStatus = Normalize(status);
        return normalizedStatus is PurchaseOrderStatus.Draft or PurchaseOrderStatus.Approved;
    }

    public static string GetDisplayName(PurchaseOrderStatus status)
    {
        return Normalize(status) switch
        {
            PurchaseOrderStatus.Draft => "Taslak",
            PurchaseOrderStatus.Approved => "Onaylandi",
            PurchaseOrderStatus.Ordered => "Siparis Verildi",
            PurchaseOrderStatus.Received => "Mal Kabul Edildi",
            PurchaseOrderStatus.Completed => "Tamamlandi",
            PurchaseOrderStatus.Cancelled => "Iptal Edildi",
            _ => status.ToString()
        };
    }

    public static PurchaseOrderStatus? ParseCode(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return null;
        }

        if (status.Equals("Draft", StringComparison.OrdinalIgnoreCase))
        {
            return PurchaseOrderStatus.Draft;
        }

        return Enum.TryParse<PurchaseOrderStatus>(status, true, out var parsedStatus)
            ? Normalize(parsedStatus)
            : null;
    }

    public static IReadOnlyList<PurchaseOrderStatus> GetAllowedTransitions(PurchaseOrderStatus currentStatus)
    {
        return TransitionMap.TryGetValue(Normalize(currentStatus), out var transitions)
            ? transitions
            : [];
    }

    public static bool IsTransitionAllowed(PurchaseOrderStatus currentStatus, PurchaseOrderStatus newStatus)
    {
        var normalizedCurrent = Normalize(currentStatus);
        var normalizedNew = Normalize(newStatus);

        if (normalizedCurrent == normalizedNew)
        {
            return false;
        }

        return GetAllowedTransitions(normalizedCurrent).Contains(normalizedNew);
    }

    public static IReadOnlyList<PurchaseOrderStatusTransitionDto> BuildTransitionDtos(PurchaseOrderStatus currentStatus)
    {
        return GetAllowedTransitions(currentStatus)
            .Select(status => new PurchaseOrderStatusTransitionDto
            {
                Status = status.ToString(),
                DisplayName = GetDisplayName(status),
                IsAllowed = true
            })
            .ToList();
    }

    public static IReadOnlyList<KeyValuePair<string, string>> GetFilterStatuses()
    {
        return
        [
            new KeyValuePair<string, string>(PurchaseOrderStatus.Draft.ToString(), GetDisplayName(PurchaseOrderStatus.Draft)),
            new KeyValuePair<string, string>(PurchaseOrderStatus.Approved.ToString(), GetDisplayName(PurchaseOrderStatus.Approved)),
            new KeyValuePair<string, string>(PurchaseOrderStatus.Ordered.ToString(), GetDisplayName(PurchaseOrderStatus.Ordered)),
            new KeyValuePair<string, string>(PurchaseOrderStatus.Received.ToString(), GetDisplayName(PurchaseOrderStatus.Received)),
            new KeyValuePair<string, string>(PurchaseOrderStatus.Completed.ToString(), GetDisplayName(PurchaseOrderStatus.Completed)),
            new KeyValuePair<string, string>(PurchaseOrderStatus.Cancelled.ToString(), GetDisplayName(PurchaseOrderStatus.Cancelled))
        ];
    }
}
