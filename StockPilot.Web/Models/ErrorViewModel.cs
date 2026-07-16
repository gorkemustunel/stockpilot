namespace StockPilot.Web.Models;

public class ErrorViewModel
{
    public string? RequestId { get; set; }

    public string? CorrelationId { get; set; }

    public string? RequestPath { get; set; }

    public int StatusCode { get; set; }

    public string? Title { get; set; }

    public string? Message { get; set; }

    public string? TechnicalDetails { get; set; }

    public bool IsDevelopment { get; set; }

    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);

    public bool HasTechnicalDetails => !string.IsNullOrWhiteSpace(TechnicalDetails);
}
