namespace StockPilot.Domain.Enums;

public enum NotificationType
{
    WorkflowWaitingApproval = 1,
    WorkflowApproved = 2,
    WorkflowRejected = 3,
    WorkflowRevisionRequested = 4,
    PurchaseCreated = 5,
    PurchaseReceived = 6,
    ReturnCreated = 7,
    ReturnApproved = 8,
    ReturnRejected = 9,
    CriticalStock = 10,
    StockAdjustmentWaitingApproval = 11,
    ExcelImportCompleted = 12,
    ExcelImportFailed = 13,
    SystemMessage = 14
}
