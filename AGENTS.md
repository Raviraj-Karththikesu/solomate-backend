# SoloMate Backend Development Rules

## Architecture

- Target .NET 8 and ASP.NET Core. Do not change the target framework without project-lead approval.
- Preserve the layered Repository-Service architecture: `Controllers` call `Interfaces/Services`; `Services` contain module use cases and call `Interfaces/Repositories`; `Repositories` contain EF Core data access; `Data/AppDbContext.cs` owns the shared EF model.
- Keep request/response DTOs in `DTOs`, persistence entities in `Models`, shared enums in `Enums`, cross-cutting middleware in `Middleware`, and SignalR hubs in `Hubs`.
- Controllers must not access `AppDbContext` directly. The existing health endpoint is the sole infrastructure-check exception.
- Use async APIs for I/O and accept/forward `CancellationToken` where practical.

## Team Ownership

- Each member may develop only their assigned module's Models, DTOs, Interfaces, Repositories, Services, and Controllers.
- The project lead owns shared entity relationships, `Data/AppDbContext.cs`, connection configuration, and all EF Core migrations.
- Team members must not create, edit, apply, or remove migrations, and must not delete or recreate a database.
- Coordinate before changing shared files: `Models/User.cs`, `Enums/UserRole.cs`, `DTOs/ApiResponse.cs`, `Program.cs`, exception middleware, or shared configuration.
- Empty skeletons reserve architectural locations; add only the behavior required by the assigned module. Do not place unrelated logic in placeholder classes.

## API and Error Conventions

- Use attribute-routed REST controllers under `/api/...` and return appropriate HTTP status codes.
- Use `ApiResponse` / `ApiResponse<T>` for ordinary application responses where a shared envelope is appropriate.
- Throw `NotFoundException` from the service layer for missing resources. Global middleware emits RFC 7807 `application/problem+json` responses for exceptions.
- Do not expose exception details, credentials, connection strings, or personal data in API responses or logs.
- Add new SignalR methods only when the assigned feature requires real-time behavior. The shared hub route is `/hubs/chat`.

## Dependency Injection and Configuration

- Register interfaces with their concrete repository/service implementations in `Program.cs` using scoped lifetime unless another lifetime is justified.
- Store local overrides in ignored configuration such as `appsettings.Local.json`, environment variables, or .NET user secrets. Never commit credentials.
- Do not introduce or upgrade NuGet dependencies without approval.
- Keep the development CORS allowlist explicit; do not use `AllowAnyOrigin` for authenticated or credentialed APIs.

## Validation Before Handover

- Run `dotnet restore`, `dotnet build Solo_Mate-backend.slnx`, and all available tests.
- Exercise affected endpoints and verify Swagger when API contracts change.
- Report commands actually run, their outcomes, and any environment-dependent checks that could not be completed.
- Preserve existing behavior and do not perform Git branch or history operations as part of module implementation.
