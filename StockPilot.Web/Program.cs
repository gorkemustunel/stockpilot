using Microsoft.AspNetCore.Identity;
using StockPilot.Application.Notifications.Services;
using StockPilot.Domain.Identity;
using StockPilot.Infrastructure;
using StockPilot.Infrastructure.Identity;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Application.Workflows.Services;
using StockPilot.Shared.Constants;
using StockPilot.Web.Hubs;
using StockPilot.Web.Health;
using StockPilot.Web.Infrastructure;
using StockPilot.Web.Middleware;
using StockPilot.Web.Services.Notifications;
using StockPilot.Web.ModelBinding;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Json;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Host.UseSerilog((context, services, configuration) =>
{
    var isDevelopment = context.HostingEnvironment.IsDevelopment();

    configuration
        .MinimumLevel.Is(isDevelopment ? LogEventLevel.Debug : LogEventLevel.Information)
        .MinimumLevel.Override("Microsoft", isDevelopment ? LogEventLevel.Information : LogEventLevel.Warning)
        .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", isDevelopment ? LogEventLevel.Information : LogEventLevel.Warning)
        .Enrich.FromLogContext()
        .Enrich.WithProperty("Application", "StockPilot")
        .WriteTo.Console(
            outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {CorrelationId} {Message:lj}{NewLine}{Exception}")
        .WriteTo.File(
            formatter: new JsonFormatter(renderMessage: true),
            path: "logs/stockpilot-.log",
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 14,
            shared: true);
});

// Add services to the container.
builder.Services.AddControllersWithViews(options =>
{
    options.ModelBinderProviders.Insert(0, new FlexibleDecimalModelBinderProvider());
});
builder.Services.AddSignalR();
builder.Services.AddHttpContextAccessor();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddScoped<INotificationBroadcaster, SignalRNotificationBroadcaster>();
builder.Services.AddHealthChecks()
    .AddSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("DefaultConnection bulunamadi."),
        healthQuery: "SELECT 1;",
        name: "sqlserver",
        failureStatus: HealthStatus.Unhealthy,
        tags: ["db"]);
builder.Services.AddIdentity<ApplicationUser, ApplicationRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedAccount = false;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Password.RequiredLength = 8;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("RequireAdmin", policy =>
        policy.RequireRole(RoleConstants.Admin));

    options.AddPolicy("RequireManagerOrAdmin", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager));

    options.AddPolicy("RequireWarehouseAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Warehouse));

    options.AddPolicy("RequireProductImportAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager));

    options.AddPolicy("RequireSupplierImportAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager));

    options.AddPolicy("RequireStockImportAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Warehouse));

    options.AddPolicy("RequireProductExportAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager));

    options.AddPolicy("RequireStockExportAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Warehouse));

    options.AddPolicy("RequireSalesAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Sales));

    options.AddPolicy("RequireAccountingAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Accounting));

    options.AddPolicy("RequireAnyReportAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Warehouse, RoleConstants.Sales, RoleConstants.Accounting));

    options.AddPolicy("RequireOperationalReportAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Warehouse, RoleConstants.Accounting));

    options.AddPolicy("RequireSalesReportAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Sales, RoleConstants.Accounting));

    options.AddPolicy("RequireFinancialReportAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Accounting));

    options.AddPolicy("RequireReturnAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Sales, RoleConstants.Warehouse));

    options.AddPolicy("RequireReturnReviewAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Sales));

    options.AddPolicy("RequireReturnWarehouseAction", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Warehouse));
});

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
});

var app = builder.Build();

await app.ApplyMigrationsWithRetryAsync();

using (var scope = app.Services.CreateScope())
{
    await IdentitySeeder.SeedAsync(scope.ServiceProvider);
    await scope.ServiceProvider.GetRequiredService<IWorkflowService>().EnsureDefinitionsAsync();
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseMiddleware<RequestCorrelationMiddleware>();
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseExceptionHandler("/Error/500");
app.UseMiddleware<ExceptionLoggingMiddleware>();
app.UseStatusCodePagesWithReExecute("/Error/{0}");

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = _ => true,
    AllowCachingResponses = false,
    ResponseWriter = HealthCheckResponseWriter.WriteAsync
}).AllowAnonymous();

app.MapControllers();
app.MapHub<NotificationsHub>("/hubs/notifications");
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
