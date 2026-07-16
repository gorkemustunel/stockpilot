using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using StockPilot.Domain.Identity;
using StockPilot.Shared.Constants;

namespace StockPilot.Infrastructure.Identity;

public static class IdentitySeeder
{
    private static readonly (string Name, string Description)[] Roles =
    [
        (RoleConstants.Admin, "Tam yetkili sistem yoneticisi"),
        (RoleConstants.Manager, "Operasyon ve rapor yonetimi"),
        (RoleConstants.Warehouse, "Depo operasyonlari kullanicisi"),
        (RoleConstants.Sales, "Siparis ve satis operasyonlari kullanicisi"),
        (RoleConstants.Accounting, "Finans ve muhasebe kullanicisi")
    ];

    private static readonly (string UserName, string Email, string Password, string FullName, string Role)[] Users =
    [
        ("admin", "admin@stockpilot.local", "Admin123*", "Sistem Yoneticisi", RoleConstants.Admin),
        ("warehouse", "warehouse@stockpilot.local", "Warehouse123*", "Depo Kullanicisi", RoleConstants.Warehouse),
        ("sales", "sales@stockpilot.local", "Sales123*", "Satis Kullanicisi", RoleConstants.Sales),
        ("accounting", "accounting@stockpilot.local", "Accounting123*", "Muhasebe Kullanicisi", RoleConstants.Accounting),
        ("manager", "manager@stockpilot.local", "Manager123*", "Yonetici Kullanicisi", RoleConstants.Manager)
    ];

    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        var roleManager = serviceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        foreach (var (name, description) in Roles)
        {
            var existingRole = await roleManager.FindByNameAsync(name);
            if (existingRole is not null)
            {
                continue;
            }

            await roleManager.CreateAsync(new ApplicationRole
            {
                Name = name,
                NormalizedName = name.ToUpperInvariant(),
                Description = description
            });
        }

        foreach (var (userName, email, password, fullName, role) in Users)
        {
            await EnsureUserAsync(userManager, userName, email, password, fullName, role);
        }
    }

    private static async Task EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string userName,
        string email,
        string password,
        string fullName,
        string role)
    {
        var user = await userManager.FindByNameAsync(userName)
            ?? await userManager.FindByEmailAsync(email);

        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = userName,
                Email = email,
                FullName = fullName,
                EmailConfirmed = true,
                IsActive = true
            };

            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                var errors = string.Join(", ", createResult.Errors.Select(x => x.Description));
                throw new InvalidOperationException($"{userName} kullanicisi olusturulamadi: {errors}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }
    }
}
