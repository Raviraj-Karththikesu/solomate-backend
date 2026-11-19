# SoloMate Backend Development Instructions

These instructions apply to the entire backend repository.

## Toolchain

- Use the .NET 10 LTS SDK selected by `global.json`.
- Keep the target framework and Microsoft ASP.NET Core, Entity Framework Core, and Extensions packages on supported .NET 10 versions.
- Preserve Central Package Management in `Directory.Packages.props`.
- Keep NuGet auditing enabled for direct and transitive dependencies; do not suppress an advisory without Project Lead approval and a documented reason.

## Architecture

- Preserve the module-first modular-monolith structure.
- Every business module owns its Domain, Application, Infrastructure, and Presentation projects.
- Domain projects may depend only on the Domain BuildingBlock.
- Application projects may depend on their own Domain project and Application BuildingBlock.
- Infrastructure projects may depend on their own Application and Domain projects and Infrastructure BuildingBlock.
- Presentation projects may depend on their own Application project and presentation/application foundations.
- A module must never reference another module's internal projects or database tables.
- The API host is the composition root and must not contain business rules.

## Domain and shared code

- Put business concepts in the module that owns them.
- Shared BuildingBlocks must remain business-neutral.
- Do not add module-specific entities, enums, validation rules, or repositories to shared projects.
- Prefer strongly typed identifiers and aggregate boundaries inside modules.
- Domain projects must not reference ASP.NET Core, Entity Framework Core, or SQL Server packages.

## Persistence

- Each module owns its DbContext, entity configurations, migrations, and tables.
- Do not create a global DbContext containing all module entities.
- Register module contexts with `AddModuleDbContext<TContext>`.
- Do not generate, remove, edit, or apply migrations without Project Lead approval.
- Never drop, reset, or automatically migrate a database at application startup.
- Never commit connection strings, passwords, tokens, certificates, or other credentials.
- LocalDB Windows Authentication may be configured in development settings because it contains no password.
- Use user secrets or environment variables for every connection string that contains credentials.

## API conventions

- Return normal resource DTOs for successful operations and appropriate HTTP status codes.
- Return RFC 7807 Problem Details for errors.
- Route expected application failures through the shared exception types.
- Do not expose stack traces, credentials, SQL, or internal implementation details.
- HTTP 500 Problem Details must use a generic client-facing message in every environment; log exception details only on the server with the request trace identifier.
- Keep controllers thin and delegate work to the owning module's Application layer.

## Quality

- Add tests for foundation or module behavior when changing it.
- Run `dotnet restore SoloMate-Backend.slnx --disable-parallel --maxcpucount:1`, `dotnet build SoloMate-Backend.slnx --no-restore --maxcpucount:1`, and `dotnet test SoloMate-Backend.slnx --no-build --no-restore` before handoff.
- Review all NuGet audit findings, including transitive dependencies, before handoff.
- Preserve architecture-test coverage for dependency rules.
- Do not suppress compiler warnings without a documented reason.
- Do not perform Git or GitHub write operations; repository operations are handled by the Project Lead.
