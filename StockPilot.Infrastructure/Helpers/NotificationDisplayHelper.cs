using StockPilot.Domain.Enums;

namespace StockPilot.Infrastructure.Helpers;

public static class NotificationDisplayHelper
{
    public static string GetTypeDisplayName(NotificationType type)
    {
        return type switch
        {
            NotificationType.WorkflowWaitingApproval => "Workflow Bekliyor",
            NotificationType.WorkflowApproved => "Workflow Onaylandi",
            NotificationType.WorkflowRejected => "Workflow Reddedildi",
            NotificationType.WorkflowRevisionRequested => "Workflow Revizyon Istendi",
            NotificationType.PurchaseCreated => "Satin Alma Olustu",
            NotificationType.PurchaseReceived => "Satin Alma Teslim Alindi",
            NotificationType.ReturnCreated => "Iade Olustu",
            NotificationType.ReturnApproved => "Iade Onaylandi",
            NotificationType.ReturnRejected => "Iade Reddedildi",
            NotificationType.CriticalStock => "Kritik Stok",
            NotificationType.StockAdjustmentWaitingApproval => "Stok Duzeltme Bekliyor",
            NotificationType.ExcelImportCompleted => "Excel Aktarimi Tamamlandi",
            NotificationType.ExcelImportFailed => "Excel Aktarimi Basarisiz",
            NotificationType.SystemMessage => "Sistem Mesaji",
            _ => type.ToString()
        };
    }

    public static string GetPriorityDisplayName(NotificationPriority priority)
    {
        return priority switch
        {
            NotificationPriority.Low => "Dusuk",
            NotificationPriority.Normal => "Normal",
            NotificationPriority.High => "Yuksek",
            NotificationPriority.Critical => "Kritik",
            _ => priority.ToString()
        };
    }

    public static string GetStatusDisplayName(NotificationStatus status)
    {
        return status switch
        {
            NotificationStatus.Unread => "Okunmadi",
            NotificationStatus.Read => "Okundu",
            NotificationStatus.Archived => "Arsivlendi",
            NotificationStatus.Expired => "Suresi Doldu",
            _ => status.ToString()
        };
    }

    public static string GetTypeIcon(NotificationType type)
    {
        return type switch
        {
            NotificationType.WorkflowWaitingApproval => "bi bi-hourglass-split",
            NotificationType.WorkflowApproved => "bi bi-check2-circle",
            NotificationType.WorkflowRejected => "bi bi-x-circle",
            NotificationType.WorkflowRevisionRequested => "bi bi-arrow-repeat",
            NotificationType.PurchaseCreated => "bi bi-receipt",
            NotificationType.PurchaseReceived => "bi bi-truck",
            NotificationType.ReturnCreated => "bi bi-arrow-counterclockwise",
            NotificationType.ReturnApproved => "bi bi-check2-square",
            NotificationType.ReturnRejected => "bi bi-x-octagon",
            NotificationType.CriticalStock => "bi bi-exclamation-triangle",
            NotificationType.StockAdjustmentWaitingApproval => "bi bi-sliders",
            NotificationType.ExcelImportCompleted => "bi bi-file-earmark-check",
            NotificationType.ExcelImportFailed => "bi bi-file-earmark-excel",
            NotificationType.SystemMessage => "bi bi-info-circle",
            _ => "bi bi-bell"
        };
    }

    public static string GetPriorityBadgeClass(NotificationPriority priority)
    {
        return priority switch
        {
            NotificationPriority.Low => "badge-neutral",
            NotificationPriority.Normal => "badge-blue",
            NotificationPriority.High => "badge-amber",
            NotificationPriority.Critical => "badge-danger",
            _ => "badge-neutral"
        };
    }

    public static string GetStatusBadgeClass(NotificationStatus status)
    {
        return status switch
        {
            NotificationStatus.Unread => "badge-blue",
            NotificationStatus.Read => "badge-green",
            NotificationStatus.Archived => "badge-amber",
            NotificationStatus.Expired => "badge-danger",
            _ => "badge-neutral"
        };
    }
}
