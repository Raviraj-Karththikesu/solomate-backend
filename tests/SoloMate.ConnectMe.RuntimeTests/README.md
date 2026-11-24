# SoloMate Connect Me Runtime Tests

Standalone executable integration regression harness.

## Accepted development checkpoint

- Latest accepted runtime assertions: 343/343
- Chat Search and Shared Media assertions: 75/75
- Cumulative recorded passed executions: 3175
- The cumulative count includes repeated regression
  executions and is not a unique test-case count.

## Environment

- .NET 8 SDK
- SQL Server LocalDB
- Approved centralized SQL Release 08
- Dedicated synthetic integration database:
  SoloMate_Prasanna_ConnectMe_Release08

Do not run against production, shared team databases,
or another developer's database.

The harness uses synthetic accounts and fixtures.
Review the database target before runtime execution.

## Build

From the repository root:

dotnet build Solo_Mate-backend.csproj -c Release -warnaserror

dotnet build tests/SoloMate.ConnectMe.RuntimeTests/SoloMate.ConnectMe.RuntimeTests.csproj -c Release -warnaserror

## Runtime

Run only after provisioning the approved isolated
Release 08 database and reviewing the harness setup.

Set SOLOMATE_TEST_BACKEND_ROOT to the repository root.
Set SOLOMATE_TEST_DOTNET to the .NET 8 executable path.

dotnet run --project tests/SoloMate.ConnectMe.RuntimeTests/SoloMate.ConnectMe.RuntimeTests.csproj -c Release --no-build

The harness is an executable suite, not a conventional
xUnit or NUnit test project.

Its existing assembly name is intentionally preserved
for compatibility with the backend internal-access
contract.

Detailed execution evidence remains outside Git.

No physical attachment storage, external push
provider or production runtime activation is included.
