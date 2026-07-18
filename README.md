# StockPilot

StockPilot is a layered ASP.NET Core MVC ERP-style platform for warehouse, order, return, purchasing, reporting, workflow, and stock operations.

It is designed to stay practical for day-to-day operational work while keeping the codebase easy to maintain, extend, and demo.

Turkish documentation: [README.tr.md](README.tr.md)

## Highlights

- Role-based authentication and authorization
- Real-time dashboard, insights, notifications, and activity feed
- Product, category, brand, supplier, warehouse, stock, and stock movement management
- Sales orders, purchase orders, and returns
- Reports, audit, workflow, forecasting, and health checks
- Docker, Redis, Hangfire, Swagger, and API support

## Technology Stack

- ASP.NET Core MVC
- ASP.NET Core Web API
- Entity Framework Core
- SQL Server
- Redis
- Hangfire
- SignalR
- Bootstrap 5
- Chart.js
- Razor Views
- Serilog
- Docker
- GitHub Actions

## Architecture

StockPilot follows a layered architecture:

- `StockPilot.Web`: MVC UI, API controllers, views, hubs, layouts, and startup
- `StockPilot.Application`: services, DTOs, validation, and use cases
- `StockPilot.Domain`: entities, enums, identity types, and core business concepts
- `StockPilot.Infrastructure`: EF Core, persistence, caching, integrations, background jobs, and data access
- `StockPilot.Shared`: shared constants, models, helpers, and results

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

- **Purchase -> Stock In**: approved purchase flows can increase stock through `StockMovementService`
- **Order -> Stock Out**: shipped orders decrease stock through the stock movement layer
- **Return -> Stock In / Scrap**: approved return flows can go back into stock or be scrapped
- **Stock Adjustment Approval**: stock adjustments can go through approval before being applied

## Modules

- Authentication and role management
- Dashboard and KPI insights
- Products, categories, brands, and suppliers
- Warehouses, stocks, and stock movements
- Orders and purchase orders
- Returns and workflow approvals
- Reports and exports
- Audit, notifications, settings, forecasting, and import centers

## Getting Started

### Docker

1. Copy `.env.example` to `.env` and set your local values.
2. Start the stack from the repository root:

```powershell
docker compose up -d
```

3. Open:

- `http://localhost:5099`
- `http://localhost:5099/health`

### Local Development

1. Make sure SQL Server Express or a compatible SQL Server instance is running.
2. Update your local connection string in environment variables or user secrets.
3. Run the web project from the repository root:

```powershell
dotnet run --project StockPilot.Web/StockPilot.Web.csproj
```

## Environment Variables

Common environment variables:

- `ConnectionStrings__DefaultConnection`
- `ASPNETCORE_ENVIRONMENT`
- `Serilog__MinimumLevel__Default`
- `Serilog__WriteTo__0__Args__path`
- `Redis__ConnectionString`
- `Hangfire__DashboardPath`

Do not commit real secrets. Keep `.env` local only.

## Demo Accounts

Development/demo accounts are seeded for local testing:

- Admin
- Manager
- Warehouse
- Sales
- Accounting

The login screen shows the current demo usernames and passwords for development use.

## API Usage

The API is versioned under `/api/v1` and uses DTO-based responses.

Typical flow:

1. Obtain a JWT access token from `/api/v1/auth/login`
2. Send the token in `Authorization: Bearer <token>`
3. Refresh tokens through `/api/v1/auth/refresh`
4. Revoke tokens through `/api/v1/auth/revoke`

### Swagger

- Swagger is available in development.
- Use the JWT authorise button to test secured endpoints.
- API responses follow `ProblemDetails` for validation and error cases.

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

See [`docs/demo-script.md`](docs/demo-script.md) for a short 60-90 second demo flow.

## Project Structure

- `StockPilot.Web`
- `StockPilot.Application`
- `StockPilot.Domain`
- `StockPilot.Infrastructure`
- `StockPilot.Shared`
- `StockPilot.Tests`

## Security Notes

- Passwords, tokens, and connection strings are not committed to the repository.
- Production secrets are expected through environment variables or secret stores.
- HTTPS, authorization, and global error handling are enabled in the application flow.

## Roadmap

- Expand forecasting and reorder insights
- Continue UI polish and accessibility improvements
- Extend API coverage for more ERP operations
- Add more operational exports and scheduled background jobs

## License

This project is provided for internal use and development purposes. Add a formal license here when the distribution model is finalized.
