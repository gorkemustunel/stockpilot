namespace StockPilot.Application.Products.Dtos;

public class ProductImportSaveResultDto
{
    public bool Succeeded { get; set; }
    public bool IsUpdated { get; set; }
    public string Message { get; set; } = string.Empty;
    public IReadOnlyList<string> Errors { get; set; } = [];

    public static ProductImportSaveResultDto Success(string message, bool isUpdated)
    {
        return new ProductImportSaveResultDto
        {
            Succeeded = true,
            IsUpdated = isUpdated,
            Message = message
        };
    }

    public static ProductImportSaveResultDto Failure(string message, params string[] errors)
    {
        return new ProductImportSaveResultDto
        {
            Succeeded = false,
            Message = message,
            Errors = errors
        };
    }

    public static ProductImportSaveResultDto Failure(string message, IEnumerable<string> errors)
    {
        return new ProductImportSaveResultDto
        {
            Succeeded = false,
            Message = message,
            Errors = errors.ToList()
        };
    }
}
