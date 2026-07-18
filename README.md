# StockPilot

StockPilot is a layered ASP.NET Core ERP application for inventory, sales, purchasing, returns, reporting, workflow approvals, forecasting, and operational visibility.

It is built to feel like a practical business system rather than a demo scaffold: real modules, real data flows, real-time updates, background jobs, API access, and a clean architecture that is easy to explain in a portfolio or interview.

Turkish documentation: [README.tr.md](README.tr.md)

## At a Glance

- Modular ERP UI with authentication and role-based access
- Real-time dashboard with charts, insights, notifications, and activity feed
- Products, categories, brands, suppliers, warehouses, stock, and stock movements
- Orders, purchase orders, and returns
- Reports, audits, settings, forecasting, and import centers
- Swagger API, JWT support, Redis cache, Hangfire jobs, and Docker Compose

## Why This Project Stands Out

- The solution uses a layered architecture with clear responsibility boundaries.
- Business flows are routed through application and infrastructure services instead of being buried in controllers.
- The UI is consistent across dashboards, lists, forms, detail pages, and empty states.
- Operational topics are covered: health checks, structured logging, cache invalidation, recurring jobs, and API support.
- The application is suitable for portfolio screenshots, live demos, and architecture walkthroughs.

## Technology Stack

- ASP.NET Core MVC
- ASP.NET Core Web API
- Entity Framework Core
- SQL Server
- Redis
- Hangfire
- SignalR
- Chart.js
- Bootstrap 5
- Razor Views
- Serilog
- Docker
- GitHub Actions

## Architecture

StockPilot follows a layered architecture:

- `StockPilot.Web`: MVC UI, API controllers, hubs, views, layouts, and application startup
- `StockPilot.Application`: DTOs, services, validation, and use cases
- `StockPilot.Domain`: entities, enums, identity types, and core business concepts
- `StockPilot.Infrastructure`: EF Core, persistence, caching, integrations, background jobs, and data access
- `StockPilot.Shared`: shared constants, helpers, models, and result types

```mermaid
flowchart LR
    Web["StockPilot.Web"]
    App["StockPilot.Application"]
    Domain["StockPilot.Domain"]
    Infra["StockPilot.Infrastructure"]
    Shared["StockPilot.Shared"]
    Sql["SQL Server"]
    Redis["Redis"]
    Hangfire["Hangfire"]
    SignalR["SignalR"]
    Api["External API Clients"]

    Web --> App
    Web --> Infra
    Web --> Shared
    App --> Domain
    App --> Shared
    Infra --> Domain
    Infra --> Shared
    Infra --> Sql
    Infra --> Redis
    Infra --> Hangfire
    Web --> SignalR
    Infra --> Api
```

## Main Business Flows

- **Purchase -> Stock In**: approved purchase flows increase stock through the movement layer.
- **Order -> Stock Out**: shipped orders reduce stock through stock movements.
- **Return -> Stock In / Scrap**: approved returns can go back into stock or be scrapped.
- **Stock Adjustment Approval**: stock adjustments can be approved before being applied.

## Modules

- Authentication and role management
- Dashboard, KPI insights, and live activity updates
- Product, category, brand, and supplier management
- Warehouse, stock, and stock movement management
- Orders, purchase orders, and returns
- Reports and exports
- Forecasting and inventory suggestions
- Audit, notifications, settings, import centers, and background jobs

## Demo Accounts

Development/demo users are seeded for local testing.

| User | Role |
| --- | --- |
| `admin` | Admin |
| `manager` | Manager |
| `warehouse` | Warehouse |
| `sales` | Sales |
| `accounting` | Accounting |

Passwords are shown on the login screen in development, so they do not need to be hardcoded here.

## Getting Started

### Docker

1. Copy `.env.example` to `.env` and fill in your local values.
2. Start the stack from the repository root:

```powershell
docker compose up -d
```

3. Open:

- `http://localhost:5099`
- `http://localhost:5099/health`

### Local Development

1. Make sure SQL Server Express or a compatible SQL Server instance is running.
2. Set your connection string via environment variables or user secrets.
3. Run the web project from the repository root:

```powershell
dotnet run --project StockPilot.Web/StockPilot.Web.csproj
```

## Environment Variables

Common variables:

| Variable | Purpose |
| --- | --- |
| `ConnectionStrings__DefaultConnection` | SQL Server connection string |
| `ASPNETCORE_ENVIRONMENT` | Environment selection |
| `Serilog__MinimumLevel__Default` | Log verbosity |
| `Serilog__WriteTo__0__Args__path` | Rolling file log path |
| `Redis__ConnectionString` | Redis connection string |
| `Hangfire__DashboardPath` | Hangfire dashboard route |

Do not commit real secrets. Keep `.env` local only.

## API Usage

The API is versioned under `/api/v1`.

Typical flow:

1. Sign in with `/api/v1/auth/login`
2. Send requests with `Authorization: Bearer <token>`
3. Refresh access tokens with `/api/v1/auth/refresh`
4. Revoke tokens with `/api/v1/auth/revoke`

Swagger is available in development and supports JWT authorization.

## Running Tests

From the repository root:

```powershell
dotnet build StockPilot.sln
dotnet test StockPilot.sln --no-build
```

## Screenshots

### Login

_Login screenshot placeholder_

### Dashboard

_Dashboard screenshot placeholder_

### Products

_Products screenshot placeholder_

### Purchase Orders

_Purchase Orders screenshot placeholder_

### Workflow Approval

_Workflow Approval screenshot placeholder_

### Reports

_Reports screenshot placeholder_

### Forecast

_Forecast screenshot placeholder_

### Swagger

_Swagger screenshot placeholder_

### Hangfire

_Hangfire screenshot placeholder_

## Demo Script

See [`docs/demo-script.md`](docs/demo-script.md) for a 60-90 second demo flow.

## Project Structure

- `StockPilot.Web`
- `StockPilot.Application`
- `StockPilot.Domain`
- `StockPilot.Infrastructure`
- `StockPilot.Shared`
- `StockPilot.Tests`

## Security Notes

- Passwords, tokens, and connection strings are not committed to the repository.
- Production secrets should be supplied through environment variables or a secret store.
- HTTPS, authorization, health checks, and global error handling are part of the app flow.

## Roadmap

- Expand forecasting and reorder suggestions
- Continue UI polish and accessibility improvements
- Extend API coverage for more ERP operations
- Add more operational exports and scheduled jobs

## License

This project is provided for internal use and development purposes. Add a formal license when the distribution model is finalized.
