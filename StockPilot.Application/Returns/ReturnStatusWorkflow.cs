using StockPilot.Domain.Enums;

namespace StockPilot.Application.Returns;

public static class ReturnStatusWorkflow
{
    private static readonly IReadOnlyDictionary<ReturnStatus, ReturnStatus[]> AllowedTransitions =
        new Dictionary<ReturnStatus, ReturnStatus[]>
        {
            [ReturnStatus.Pending] = [ReturnStatus.Approved, ReturnStatus.Rejected],
            [ReturnStatus.Approved] = [ReturnStatus.AddedToStock, ReturnStatus.Scrapped],
            [ReturnStatus.Rejected] = [],
            [ReturnStatus.AddedToStock] = [],
            [ReturnStatus.Scrapped] = []
        };

    public static ReturnStatus Normalize(ReturnStatus status)
    {
        return (int)status == 0 ? ReturnStatus.Pending : status;
    }

    public static string GetDisplayName(ReturnStatus status)
    {
        return Normalize(status) switch
        {
            ReturnStatus.Pending => "Beklemede",
            ReturnStatus.Approved => "Onaylandi",
            ReturnStatus.Rejected => "Reddedildi",
            ReturnStatus.AddedToStock => "Stoga Alindi",
            ReturnStatus.Scrapped => "Hurdaya Ayrildi",
            _ => status.ToString()
        };
    }

    public static IReadOnlyList<KeyValuePair<string, string>> GetFilterStatuses()
    {
        return
        [
            new KeyValuePair<string, string>(ReturnStatus.Pending.ToString(), GetDisplayName(ReturnStatus.Pending)),
            new KeyValuePair<string, string>(ReturnStatus.Approved.ToString(), GetDisplayName(ReturnStatus.Approved)),
            new KeyValuePair<string, string>(ReturnStatus.Rejected.ToString(), GetDisplayName(ReturnStatus.Rejected)),
            new KeyValuePair<string, string>("Completed", "Tamamlandi")
        ];
    }

    public static bool MatchesFilter(ReturnStatus status, string? filterValue)
    {
        var normalizedStatus = Normalize(status);

        if (string.IsNullOrWhiteSpace(filterValue))
        {
            return true;
        }

        if (filterValue.Equals("Completed", StringComparison.OrdinalIgnoreCase))
        {
            return normalizedStatus is ReturnStatus.AddedToStock or ReturnStatus.Scrapped;
        }

        return Enum.TryParse<ReturnStatus>(filterValue, true, out var parsedStatus) && normalizedStatus == parsedStatus;
    }

    public static bool IsTransitionAllowed(ReturnStatus currentStatus, ReturnStatus newStatus)
    {
        var normalizedCurrent = Normalize(currentStatus);
        var normalizedTarget = Normalize(newStatus);

        if (normalizedCurrent == normalizedTarget)
        {
            return false;
        }

        return AllowedTransitions.TryGetValue(normalizedCurrent, out var transitions)
               && transitions.Contains(normalizedTarget);
    }

    public static IReadOnlyList<ReturnStatus> GetAllowedTransitions(ReturnStatus currentStatus)
    {
        var normalizedCurrent = Normalize(currentStatus);
        return AllowedTransitions.TryGetValue(normalizedCurrent, out var transitions)
            ? transitions
            : [];
    }
}
