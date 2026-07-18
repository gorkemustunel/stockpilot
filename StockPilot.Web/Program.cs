using System.Threading.RateLimiting;
using Hangfire;
using Hangfire.AspNetCore;
using Hangfire.SqlServer;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using StockPilot.Application.Authentication.Helpers;
using StockPilot.Application.Authentication.Options;
using StockPilot.Application.BackgroundJobs.Services;
using StockPilot.Application.Notifications.Services;
using StockPilot.Domain.Identity;
using StockPilot.Infrastructure;
using StockPilot.Infrastructure.Identity;
using StockPilot.Infrastructure.Persistence;
using StockPilot.Application.Workflows.Services;
using StockPilot.Shared.Constants;
using StockPilot.Web.Services.Dashboard;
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
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "StockPilot API",
        Version = "v1",
        Description = "StockPilot external API endpoints"
    });

    options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Example: \"Bearer {token}\"",
        Name = "Authorization",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });

    options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});
builder.Services.AddSignalR();
builder.Services.AddHttpContextAccessor();
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection("Jwt"));
builder.Services.AddAuthentication()
    .AddJwtBearer(options =>
    {
        var jwtOptions = builder.Configuration.GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions();
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.SaveToken = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = JwtSigningKeyResolver.Resolve(jwtOptions, builder.Environment.IsProduction()),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = System.Security.Claims.ClaimTypes.Name,
            RoleClaimType = System.Security.Claims.ClaimTypes.Role
        };
    });
builder.Services.AddProblemDetails();
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var problemDetails = new ValidationProblemDetails(context.ModelState)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Validation hatasi",
            Detail = "Gonderilen veri dogrulanamadi.",
            Instance = context.HttpContext.Request.Path
        };

        if (context.HttpContext.Items.TryGetValue(CorrelationContext.ItemKey, out var correlationIdValue) &&
            correlationIdValue is string correlationId &&
            !string.IsNullOrWhiteSpace(correlationId))
        {
            problemDetails.Extensions["correlationId"] = correlationId;
        }

        var payload = System.Text.Json.JsonSerializer.Serialize(problemDetails);
        return new ContentResult
        {
            StatusCode = StatusCodes.Status400BadRequest,
            Content = payload,
            ContentType = "application/problem+json"
        };
    };
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddFixedWindowLimiter("api", limiterOptions =>
    {
        limiterOptions.PermitLimit = 120;
        limiterOptions.Window = TimeSpan.FromMinutes(1);
        limiterOptions.QueueLimit = 0;
    });

    options.AddFixedWindowLimiter("auth", limiterOptions =>
    {
        limiterOptions.PermitLimit = 10;
        limiterOptions.Window = TimeSpan.FromMinutes(5);
        limiterOptions.QueueLimit = 0;
    });
});
builder.Services.AddHangfire((sp, config) =>
{
    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("DefaultConnection bulunamadi.");

    config
        .UseRecommendedSerializerSettings()
        .UseSimpleAssemblyNameTypeSerializer()
        .UseSqlServerStorage(connectionString, new SqlServerStorageOptions
        {
            PrepareSchemaIfNecessary = true,
            QueuePollInterval = TimeSpan.FromSeconds(15),
            SlidingInvisibilityTimeout = TimeSpan.FromMinutes(5),
            UseRecommendedIsolationLevel = true
        })
        .UseFilter(new AutomaticRetryAttribute
        {
            Attempts = 3,
            DelaysInSeconds = [60, 300, 900]
        });
});
builder.Services.AddHangfireServer(options =>
{
    options.WorkerCount = Math.Max(1, Environment.ProcessorCount);
    options.ServerName = $"{Environment.MachineName}:{Guid.NewGuid():N}";
});
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddSingleton<StockPilot.Application.Dashboard.Services.IDashboardPresenceTracker, DashboardPresenceTracker>();
builder.Services.AddScoped<StockPilot.Application.Dashboard.Services.IDashboardBroadcaster, SignalRDashboardBroadcaster>();
builder.Services.AddScoped<INotificationBroadcaster, SignalRNotificationBroadcaster>();
builder.Services.AddHealthChecks()
    .AddSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("DefaultConnection bulunamadi."),
        healthQuery: "SELECT 1;",
        name: "sqlserver",
        failureStatus: HealthStatus.Unhealthy,
        tags: ["db"]);
var redisConnectionString = builder.Configuration["Cache:RedisConnectionString"];
if (!string.IsNullOrWhiteSpace(redisConnectionString))
{
    builder.Services.AddHealthChecks()
        .AddRedis(redisConnectionString, name: "redis", failureStatus: HealthStatus.Degraded, tags: ["cache"]);
}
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

    options.AddPolicy("RequireForecastViewAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Warehouse, RoleConstants.Accounting, RoleConstants.Sales));

    options.AddPolicy("RequireForecastFullAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager));

    options.AddPolicy("RequireForecastCostAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Accounting));

    options.AddPolicy("RequireForecastTrendAccess", policy =>
        policy.RequireRole(RoleConstants.Admin, RoleConstants.Manager, RoleConstants.Sales));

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
    await scope.ServiceProvider.GetRequiredService<IBackgroundJobScheduler>().RegisterRecurringJobsAsync();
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
app.UseWhen(
    context => !context.Request.Path.StartsWithSegments("/api"),
    branch => branch.UseStatusCodePagesWithReExecute("/Error/{0}"));

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
app.UseStaticFiles();

app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

var hangfireDashboardOptions = new DashboardOptions
{
    Authorization = [new HangfireAuthorizationFilter()],
    AppPath = "/"
};

app.UseHangfireDashboard("/hangfire", hangfireDashboardOptions);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "StockPilot API v1");
        options.DocumentTitle = "StockPilot API";
    });
}

app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = _ => true,
    AllowCachingResponses = false,
    ResponseWriter = HealthCheckResponseWriter.WriteAsync
}).AllowAnonymous();

app.MapControllers();
app.MapHub<DashboardHub>("/hubs/dashboard");
app.MapHub<NotificationsHub>("/hubs/notifications");
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
