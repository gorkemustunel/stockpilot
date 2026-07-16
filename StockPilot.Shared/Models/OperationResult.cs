namespace StockPilot.Shared.Models;

public class OperationResult
{
    public bool Succeeded { get; set; }
    public string Message { get; set; } = string.Empty;
    public IReadOnlyList<string> Errors { get; set; } = [];

    public static OperationResult Success(string message)
    {
        return new OperationResult
        {
            Succeeded = true,
            Message = message
        };
    }

    public static OperationResult Failure(string message, params string[] errors)
    {
        return new OperationResult
        {
            Succeeded = false,
            Message = message,
            Errors = errors
        };
    }

    public static OperationResult Failure(string message, IEnumerable<string> errors)
    {
        return new OperationResult
        {
            Succeeded = false,
            Message = message,
            Errors = errors.ToList()
        };
    }
}
