using Microsoft.AspNetCore.Identity;

namespace StockPilot.Domain.Identity;

public class ApplicationRole : IdentityRole<int>
{
    public string? Description { get; set; }
}
