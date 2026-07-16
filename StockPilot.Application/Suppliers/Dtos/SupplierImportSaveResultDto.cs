namespace StockPilot.Application.Suppliers.Dtos;

public class SupplierImportSaveResultDto
{
    public bool Succeeded { get; set; }
    public bool IsCreated { get; set; }
    public bool IsUpdated { get; set; }
    public bool IsSkipped { get; set; }
    public int? SupplierId { get; set; }
    public string Message { get; set; } = string.Empty;
    public IReadOnlyList<string> Errors { get; set; } = [];

    public static SupplierImportSaveResultDto Created(int? supplierId, string message)
    {
        return new SupplierImportSaveResultDto
        {
            Succeeded = true,
            IsCreated = true,
            SupplierId = supplierId,
            Message = message
        };
    }

    public static SupplierImportSaveResultDto Updated(int? supplierId, string message)
    {
        return new SupplierImportSaveResultDto
        {
            Succeeded = true,
            IsUpdated = true,
            SupplierId = supplierId,
            Message = message
        };
    }

    public static SupplierImportSaveResultDto Skipped(int? supplierId, string message)
    {
        return new SupplierImportSaveResultDto
        {
            Succeeded = true,
            IsSkipped = true,
            SupplierId = supplierId,
            Message = message
        };
    }

    public static SupplierImportSaveResultDto Failure(string message, params string[] errors)
    {
        return new SupplierImportSaveResultDto
        {
            Succeeded = false,
            Message = message,
            Errors = errors
        };
    }

    public static SupplierImportSaveResultDto Failure(string message, IEnumerable<string> errors)
    {
        return new SupplierImportSaveResultDto
        {
            Succeeded = false,
            Message = message,
            Errors = errors.ToList()
        };
    }
}
