# SoloMate backend setup

SoloMate is a .NET 10 LTS module-first modular monolith. Each business module owns its Domain,
Application, Infrastructure, and Presentation projects. The API project is the composition root.

## Prerequisites

- .NET 10 SDK 10.0.401 or a later patch in the 10.0.4xx feature band, selected by `global.json`
- Visual Studio 2026 18.9 or newer when using Visual Studio
- Microsoft SQL Server LocalDB or SQL Server
- SQL Server Management Studio (optional for local inspection)
- EF Core command-line tool when migration work is explicitly approved

## Build and test

```powershell
dotnet restore .\SoloMate-Backend.slnx --disable-parallel --maxcpucount:1
dotnet build .\SoloMate-Backend.slnx --no-restore --maxcpucount:1
dotnet test .\SoloMate-Backend.slnx --no-build --no-restore --maxcpucount:1
```

Restore disables parallel package acquisition and uses one MSBuild node, while build uses one node to avoid
the diagnostic-free parallel process exit observed with SDK 10.0.401 on this development machine.
Project compilation remains incremental. NuGet auditing is enabled for direct and transitive
dependencies during restore.

## Database configuration

The Development configuration uses SQL Server LocalDB with Windows Authentication:

```text
Server=(localdb)\MSSQLLocalDB;Database=SoloMateDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True
```

It contains no database password. For another local server, use .NET user secrets from the API
project directory. For deployed environments, use a secret-backed environment variable:

```powershell
dotnet user-secrets set "ConnectionStrings:SoloMate" "Server=YOUR_SERVER;Database=SoloMateDb;Integrated Security=True;TrustServerCertificate=True"
```

```text
ConnectionStrings__SoloMate=Server=...;Database=SoloMateDb;User Id=...;Password=...
```

The non-secret provider settings are in `appsettings.json` under `Database`. Module teams must
create a module-owned DbContext and register it with:

```csharp
services.AddModuleDbContext<MyModuleDbContext>(configuration, "MyModule");
```

This configures EF Core SQL Server, retry behavior, the context assembly for migrations, a module-specific
migration-history table, and a readiness health check. It does not create or update the database.

## Migration workflow

Migrations belong to the module that owns the context and tables. Before creating or applying one:

1. Obtain Project Lead approval.
2. Confirm the target context and migrations assembly.
3. Inspect existing migrations and `__EFMigrationsHistory_<Module>`.
4. Generate a named migration for only the intended module.
5. Review the generated SQL and migration code.
6. Apply it only to the explicitly approved environment.

The application never calls `Database.Migrate()` during startup.

## API foundation

- Swagger UI: `/swagger` in Development
- OpenAPI document: `/swagger/v1/swagger.json`
- Liveness: `/health/live`
- Readiness: `/health/ready`
- Errors: RFC 7807 `application/problem+json`
- CORS origins: `Cors:AllowedOrigins`

Configure CORS through settings or environment variables. An empty origin list denies cross-origin
browser requests. Credentials remain disabled unless explicitly enabled.

Unexpected HTTP 500 responses always contain a generic client-facing detail, including in Development.
The complete exception is logged server-side with the response `traceId`; stack traces, SQL, credentials,
and internal exception messages must never be returned to clients.

## Dependency direction

- Domain -> Domain BuildingBlock
- Application -> own Domain + Application BuildingBlock
- Infrastructure -> own Application/Domain + Infrastructure BuildingBlock
- Presentation -> own Application + shared application/presentation foundations
- API -> module Infrastructure and Presentation composition entry points

No module may reference another module's internal projects. Business entities, use cases,
controllers, persistence mappings, migrations, and tables belong to the responsible module team.

