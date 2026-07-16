using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using StockPilot.Infrastructure.Persistence;

namespace StockPilot.Web.Infrastructure;

public static class StartupMigrationExtensions
{
    public static async Task ApplyMigrationsWithRetryAsync(this WebApplication app, CancellationToken cancellationToken = default)
    {
        if (!ShouldApplyMigrations(app.Configuration))
        {
            return;
        }

        const int maxAttempts = 10;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                using var scope = app.Services.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                await dbContext.Database.MigrateAsync(cancellationToken);
                app.Logger.LogInformation("Database migrations applied successfully.");
                return;
            }
            catch (Exception ex) when (attempt < maxAttempts && IsRetryable(ex))
            {
                var delay = TimeSpan.FromSeconds(Math.Min(30, 2 * attempt));
                app.Logger.LogWarning(ex,
                    "Database migration attempt {Attempt} failed. Retrying in {DelaySeconds} seconds.",
                    attempt,
                    delay.TotalSeconds);
                await Task.Delay(delay, cancellationToken);
            }
        }

        using var failureScope = app.Services.CreateScope();
        var failureContext = failureScope.ServiceProvider.GetRequiredService<AppDbContext>();
        await failureContext.Database.MigrateAsync(cancellationToken);
    }

    private static bool ShouldApplyMigrations(IConfiguration configuration)
    {
        var setting = configuration["ApplyMigrationsOnStartup"];
        if (bool.TryParse(setting, out var enabled))
        {
            return enabled;
        }

        return string.Equals(Environment.GetEnvironmentVariable("ApplyMigrationsOnStartup"), "true", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsRetryable(Exception exception)
    {
        if (exception is TimeoutException or DbUpdateException or InvalidOperationException)
        {
            return true;
        }

        return FindSqlException(exception) is not null;
    }

    private static SqlException? FindSqlException(Exception? exception)
    {
        while (exception is not null)
        {
            if (exception is SqlException sqlException)
            {
                return sqlException;
            }

            exception = exception.InnerException;
        }

        return null;
    }
}
