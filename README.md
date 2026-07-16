# StockPilot

StockPilot is a layered ASP.NET Core MVC application for warehouse, order, return, and stock operations. It is designed to keep the core business flows clear and maintainable while staying practical for day-to-day ERP-style work.

Turkish documentation: [README.tr.md](README.tr.md)

## Core Modules

- Authentication and role-based access
- Dashboard and operational summary screens
- Products, categories, brands, and suppliers
- Warehouses, stock, and stock movements
- Sales orders and returns
- Reports
- Notifications, workflow, and approval support

## Technology Stack

- ASP.NET Core MVC
- Entity Framework Core
- SQL Server
- Bootstrap 5
- Razor Views
- Docker
- GitHub Actions

## Architecture

StockPilot follows a layered architecture:

- **StockPilot.Web**: MVC UI, controllers, views, layouts, and web startup
- **StockPilot.Application**: application services, DTOs, validation, and use cases
- **StockPilot.Domain**: entities, enums, and core business concepts
- **StockPilot.Infrastructure**: EF Core, persistence, integrations, and data access
- **StockPilot.Shared**: shared models, results, and common abstractions

## Main Business Flows

- **Purchase -> Stock In**: purchase operations can increase stock through the stock movement layer
- **Order -> Stock Out**: shipped orders reduce stock through stock movements
- **Return -> Stock In / Scrap**: returns can be routed back into stock or scrapped depending on the flow
- **Stock Adjustment Approval**: stock adjustments can be approved before they are applied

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
2. Update your local connection string in the environment or appsettings override.
3. Run the web project from the repository root:

```powershell
dotnet run --project StockPilot.Web/StockPilot.Web.csproj
```

## Running Tests

From the repository root:

```powershell
dotnet build StockPilot.sln
dotnet test StockPilot.sln --no-build
```

## Default Roles

- Admin
- Manager
- Warehouse
- Sales
- Accounting

## Screenshots

### Dashboard

_Placeholder for dashboard screenshot_

### Products

_Placeholder for products screenshot_

### Orders

_Placeholder for orders screenshot_

### Reports

_Placeholder for reports screenshot_

## Roadmap

- Finish remaining workflow-driven approvals
- Expand reporting capabilities
- Add more operational exports and import tools
- Continue UI polish and accessibility improvements

## License

This project is provided for internal use and development purposes. Add a formal license here when the distribution model is finalized.
