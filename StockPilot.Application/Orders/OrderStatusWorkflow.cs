using StockPilot.Application.Orders.Dtos;
using StockPilot.Domain.Enums;

namespace StockPilot.Application.Orders;

public static class OrderStatusWorkflow
{
    private static readonly IReadOnlyDictionary<OrderStatus, OrderStatus[]> TransitionMap =
        new Dictionary<OrderStatus, OrderStatus[]>
        {
            [OrderStatus.New] = [OrderStatus.Preparing, OrderStatus.Cancelled],
            [OrderStatus.Preparing] = [OrderStatus.Packed, OrderStatus.Cancelled],
            [OrderStatus.Packed] = [OrderStatus.Shipped, OrderStatus.Cancelled],
            [OrderStatus.Shipped] = [OrderStatus.Delivered],
            [OrderStatus.Delivered] = [],
            [OrderStatus.Cancelled] = [],
            [OrderStatus.Returned] = []
        };

    public static OrderStatus Normalize(OrderStatus status)
    {
        return status == OrderStatus.New || (int)status == 0
            ? OrderStatus.New
            : status;
    }

    public static bool CanEdit(OrderStatus status)
    {
        return Normalize(status) == OrderStatus.New;
    }

    public static string GetDisplayName(OrderStatus status)
    {
        return Normalize(status) switch
        {
            OrderStatus.New => "Taslak",
            OrderStatus.Preparing => "Hazirlaniyor",
            OrderStatus.Packed => "Paketlendi",
            OrderStatus.Shipped => "Kargoya Verildi",
            OrderStatus.Delivered => "Teslim Edildi",
            OrderStatus.Cancelled => "Iptal Edildi",
            OrderStatus.Returned => "Iade Edildi",
            _ => status.ToString()
        };
    }

    public static string GetCode(OrderStatus status)
    {
        return Normalize(status) == OrderStatus.New
            ? "Draft"
            : Normalize(status).ToString();
    }

    public static OrderStatus? ParseCode(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return null;
        }

        if (status.Equals("Draft", StringComparison.OrdinalIgnoreCase) ||
            status.Equals("New", StringComparison.OrdinalIgnoreCase))
        {
            return OrderStatus.New;
        }

        return Enum.TryParse<OrderStatus>(status, true, out var parsedStatus)
            ? Normalize(parsedStatus)
            : null;
    }

    public static IReadOnlyList<OrderStatus> GetAllowedTransitions(OrderStatus currentStatus)
    {
        var normalized = Normalize(currentStatus);
        return TransitionMap.TryGetValue(normalized, out var transitions)
            ? transitions
            : [];
    }

    public static bool IsTransitionAllowed(OrderStatus currentStatus, OrderStatus newStatus)
    {
        var normalizedCurrent = Normalize(currentStatus);
        var normalizedNew = Normalize(newStatus);

        if (normalizedNew == OrderStatus.Returned || normalizedCurrent == normalizedNew)
        {
            return false;
        }

        return GetAllowedTransitions(normalizedCurrent).Contains(normalizedNew);
    }

    public static IReadOnlyList<OrderStatusTransitionDto> BuildTransitionDtos(OrderStatus currentStatus)
    {
        return GetAllowedTransitions(currentStatus)
            .Select(status => new OrderStatusTransitionDto
            {
                Status = GetCode(status),
                DisplayName = GetDisplayName(status),
                IsAllowed = true,
                ActionText = GetActionText(status),
                ConfirmMessage = GetConfirmMessage(status)
            })
            .ToList();
    }

    public static IReadOnlyList<KeyValuePair<string, string>> GetFilterStatuses()
    {
        return
        [
            new KeyValuePair<string, string>("Draft", GetDisplayName(OrderStatus.New)),
            new KeyValuePair<string, string>(OrderStatus.Preparing.ToString(), GetDisplayName(OrderStatus.Preparing)),
            new KeyValuePair<string, string>(OrderStatus.Packed.ToString(), GetDisplayName(OrderStatus.Packed)),
            new KeyValuePair<string, string>(OrderStatus.Shipped.ToString(), GetDisplayName(OrderStatus.Shipped)),
            new KeyValuePair<string, string>(OrderStatus.Delivered.ToString(), GetDisplayName(OrderStatus.Delivered)),
            new KeyValuePair<string, string>(OrderStatus.Cancelled.ToString(), GetDisplayName(OrderStatus.Cancelled)),
            new KeyValuePair<string, string>(OrderStatus.Returned.ToString(), GetDisplayName(OrderStatus.Returned))
        ];
    }

    public static string GetActionText(OrderStatus status)
    {
        return Normalize(status) switch
        {
            OrderStatus.Preparing => "Hazirlamaya Al",
            OrderStatus.Packed => "Paketlendi",
            OrderStatus.Shipped => "Kargoya Verildi",
            OrderStatus.Delivered => "Teslim Edildi",
            OrderStatus.Cancelled => "Iptal Et",
            _ => GetDisplayName(status)
        };
    }

    public static string GetConfirmMessage(OrderStatus status)
    {
        return Normalize(status) switch
        {
            OrderStatus.Preparing => "Siparisi hazirlama asamasina gecirmek istiyor musunuz?",
            OrderStatus.Packed => "Siparisi paketlendi olarak isaretlemek istiyor musunuz?",
            OrderStatus.Shipped => "Siparisi kargoya verildi olarak isaretlemek istiyor musunuz?",
            OrderStatus.Delivered => "Siparisi teslim edildi olarak isaretlemek istiyor musunuz?",
            OrderStatus.Cancelled => "Siparisi iptal etmek istediginize emin misiniz?",
            _ => "Siparis durumunu guncellemek istiyor musunuz?"
        };
    }
}
