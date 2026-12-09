# SoloMate Backend

SoloMate is an ASP.NET Core .NET 8 REST API foundation using layered architecture, the Repository-Service pattern, Entity Framework Core 8, SQL Server LocalDB, and SignalR.

> **Team: run the whole app locally (backend + Flutter + Angular) with demo accounts:**
> follow [`local-dev/README.md`](local-dev/README.md) — clone the three repos side by side, then double-click `local-dev\START-SOLOMATE.cmd`.
> No keys or passwords needed from the project lead.

## Prerequisites

- .NET 8 SDK
- Windows with SQL Server Express LocalDB (`MSSQLLocalDB`)
- Visual Studio 2022, VS Code, or another .NET-capable editor

Verify the tools:

```powershell
dotnet --version
sqllocaldb info MSSQLLocalDB
```

## Configuration

Development uses the `SoloMate` connection string from `appsettings.Development.json`:

```text
Server=(localdb)\MSSQLLocalDB;Database=SoloMateDb;Trusted_Connection=True;TrustServerCertificate=True
```

Do not put passwords or production connection strings in tracked configuration. Use environment variables, .NET user secrets, or an ignored `appsettings.Local.json` override. ASP.NET Core environment-variable notation for the connection string is:

```powershell
$env:ConnectionStrings__SoloMate = "your-connection-string"
```

The project lead owns the database schema, shared relationships, `AppDbContext`, and migrations. Team members must not create, edit or remove migrations or recreate the shared database; the local-dev scripts apply the committed migrations to each member's own local database automatically.

## Restore, Build, and Run

```powershell
dotnet restore Solo_Mate-backend.slnx
dotnet build Solo_Mate-backend.slnx
dotnet run --project Solo_Mate-backend.csproj --launch-profile https
```

Development URLs from `launchSettings.json`:

- Swagger UI: `https://localhost:7120/swagger`
- Health API: `https://localhost:7120/api/health`
- SignalR hub: `https://localhost:7120/hubs/chat`

The health endpoint returns HTTP 200 when LocalDB is reachable and HTTP 503 when it is not. Swagger is enabled only in the Development environment. The development CORS policy currently allows `http://localhost:4200`.

## Project Structure

- `Controllers/` — HTTP API endpoints
- `DTOs/` — shared and module request/response contracts
- `Models/` and `Enums/` — persistence entities and shared enums
- `Interfaces/Repositories/` and `Repositories/` — data-access contracts and EF implementations
- `Interfaces/Services/` and `Services/` — application contracts and use cases
- `Data/` and `Configurations/` — EF Core context and infrastructure registration
- `Middleware/` and `Exceptions/` — global error handling
- `Hubs/` — SignalR endpoints
- `BackgroundServices/`, `Helpers/` — reserved shared infrastructure

See `AGENTS.md` before implementing a module. In particular, module code should follow Controller → Service → Repository → AppDbContext, and changes to shared database concerns require project-lead coordination.

## Shared Identity Model

The current shared `User` entity is a custom EF Core entity, not an ASP.NET Core Identity `IdentityUser`. It uses a `Guid` key and persists `UserRole` as a string. `PasswordHash` is currently nullable. Adopting ASP.NET Core Identity or changing these fields is a schema/authentication decision for the project lead and will require coordinated relationship and migration work.

## API Conventions

- Ordinary application results may use `ApiResponse` or `ApiResponse<T>`.
- Global exceptions return RFC 7807 `application/problem+json` with a trace ID.
- Services may throw `NotFoundException` for missing resources; it maps to HTTP 404.
- Do not expose internal exception details or secrets.

## Tests

No automated test project is currently present. When tests are added, run them with:

```powershell
dotnet test Solo_Mate-backend.slnx
```

Do not report tests as passing unless the command was executed successfully.
