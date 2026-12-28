# ReziHub – Progress Handoff

## Global Rules
- Code, filenames, comments, and `docs/PROGRESS.md`: **English**. `docs/LEARNING_GUIDE.md`: **Hungarian**.
- NO Repository pattern over EF Core, NO AutoMapper (manual mapping only), NO third-party Mediator libraries, NO unnecessary abstractions.
- Vertical Slice architecture inside `src/ReziHub.Api`: `Common/`, `Features/`, `Infrastructure/`.
- Keep code minimal, clean, and easy to explain during an oral defense.

## 8-Step Checklist
- [x] **Step 1:** Docker PostgreSQL, EF Core entities & `AppDbContext`, project setup, CSV copy rule, docs
- [x] **Step 2:** Custom Mediator/CQRS + Sessions & Openings + idempotent `DbSeeder`
- [x] **Step 3:** CSV import (`2023-2025`) + Results endpoints with Keyset pagination
- [x] **Step 4:** F# analytics module (`ReziHub.Analytics.FSharp`) + Statistics & Chances endpoints + Output Caching
- [x] **Step 5:** API Key authentication (`X-Api-Key`, SHA-256) + Allocations (repartiție)
- [x] **Step 6:** OpenAPI metadata, XML docs, `X-Api-Key` security scheme, and Scalar UI
- [x] **Step 7:** 10+ automated xUnit tests
- [x] **Step 8:** Multi-stage Dockerfile + final README.md (8/8 complete)

## Current Folder Tree (excluding `bin/`, `obj/`)
```text
ReziHub/
├── Dockerfile
├── .dockerignore
├── docker-compose.yml
├── ReziHub.slnx
├── README.md
├── data/
│   ├── 2023.csv
│   ├── 2024.csv
│   └── 2025.csv
├── docs/
│   ├── LEARNING_GUIDE.md
│   └── PROGRESS.md
├── src/
│   ├── ReziHub.Analytics.FSharp/
│   │   ├── ScoringEngine.fs
│   │   └── ReziHub.Analytics.FSharp.fsproj
│   └── ReziHub.Api/
│       ├── Common/
│       │   └── Mediator/
│       │       ├── Mediator.cs
│       │       └── MediatorExtensions.cs
│       ├── Features/
│       │   ├── Allocations/
│       │   │   ├── AllocationDtos.cs
│       │   │   ├── AllocationsController.cs
│       │   │   ├── CreateAllocation.cs
│       │   │   ├── DeleteAllocation.cs
│       │   │   ├── GetAllocationById.cs
│       │   │   └── GetAllocationsBySession.cs
│       │   ├── Openings/
│       │   │   ├── CreateOpening.cs
│       │   │   ├── GetOpenings.cs
│       │   │   ├── OpeningDtos.cs
│       │   │   └── OpeningsController.cs
│       │   ├── Results/
│       │   │   ├── GetResultByCompetitionNumber.cs
│       │   │   ├── GetResults.cs
│       │   │   ├── ImportResults.cs
│       │   │   ├── ResultDtos.cs
│       │   │   └── ResultsController.cs
│       │   ├── Sessions/
│       │   │   ├── CreateSession.cs
│       │   │   ├── GetSessionById.cs
│       │   │   ├── GetSessions.cs
│       │   │   ├── SessionDtos.cs
│       │   │   └── SessionsController.cs
│       │   └── Statistics/
│       │       ├── GetAdmissionChances.cs
│       │       ├── GetSessionStatistics.cs
│       │       └── StatisticsController.cs
│       │   ├── Infrastructure/
│       │   │   ├── AppDbContext.cs
│       │   │   ├── Auth/
│       │   │   │   ├── ApiKeyAuthenticationHandler.cs
│       │   │   │   └── ApiKeyHasher.cs
│       │   │   ├── CsvResultParser.cs
│       │   │   ├── DbSeeder.cs
│       │   │   ├── Entities/
│       │   │   │   ├── ApiKey.cs
│       │   │   │   ├── ExamResult.cs
│       │   │   │   ├── ExamSession.cs
│       │   │   │   ├── ResidencyOpening.cs
│       │   │   │   └── SpotAllocation.cs
│       │   │   └── OpenApi/
│       │   │       └── ApiKeySecurityTransformer.cs
│       ├── Properties/launchSettings.json
│       ├── Program.cs
│       ├── ReziHub.Api.csproj
│       ├── ReziHub.Api.http
│       ├── appsettings.json
│       └── appsettings.Development.json
└── tests/
    └── ReziHub.Tests/
        ├── ApiKeyHasherTests.cs
        ├── CsvResultParserTests.cs
        ├── MediatorTests.cs
        ├── ResultsAndAllocationHandlerTests.cs
        ├── ReziHub.Tests.csproj
        └── ScoringEngineTests.cs
```
Template files `WeatherForecast.cs` and `Controllers/WeatherForecastController.cs` were removed.

## Installed Packages (`src/ReziHub.Api/ReziHub.Api.csproj`, `net10.0`)
- `Microsoft.AspNetCore.OpenApi` `10.0.12` (pulls `Microsoft.OpenApi` `2.12.0`)
- `Scalar.AspNetCore` `3.6.0`
- `Npgsql.EntityFrameworkCore.PostgreSQL` `10.0.4`
- `Microsoft.EntityFrameworkCore.Design` `10.0.15` (`PrivateAssets=all`, aligned with Npgsql's EF Core `10.0.15` dependency)

XML docs enabled via `<GenerateDocumentationFile>true</GenerateDocumentationFile>` with `<NoWarn>$(NoWarn);1591</NoWarn>`.

CSVs copied via:
```xml
<None Include="..\..\data\*.csv" Link="data\%(Filename)%(Extension)" CopyToOutputDirectory="PreserveNewest" />
```

## Database & Configuration
- **Docker Compose (full stack):** `docker-compose.yml` defines two services:
  - `db`: `postgres:17-alpine`, container `rezihub-db`, host port `5433:5432` (avoids local PostgreSQL 13 on `5432`), db `rezihub`, user `rezihub`, password `rezihub_dev_password`, named volume `postgres_data`, healthcheck `pg_isready -U rezihub -d rezihub`.
  - `api`: built from repo root `Dockerfile` (multi-stage `sdk:10.0` -> `aspnet:10.0`, includes `data/*.csv`, non-root `USER $APP_UID`), container `rezihub-api`, port `8080:8080`, `depends_on: db: condition: service_healthy`, `ASPNETCORE_ENVIRONMENT=Development`, and `ConnectionStrings__DefaultConnection=Host=db;Port=5432;Database=rezihub;Username=rezihub;Password=rezihub_dev_password` (**internal** Docker network address `db:5432`, NOT host port `5433`).
- **Connection string key:** `DefaultConnection` in `src/ReziHub.Api/appsettings.Development.json` (kept on `Host=localhost;Port=5433;` for running `dotnet run` directly on the host).
- **Registration:** `AddDbContext<AppDbContext>(options => options.UseNpgsql(...))` in `Program.cs`.
- **Migrations:** `dotnet ef` is not installed yet on this machine; create `InitialCreate` once installed (see commands reported at end of Step 1).

## Entities & Fluent API Indexes (`AppDbContext`)
- **`ExamSession`**
  - Fields: `Id` (int), `Year` (int), `ExamDate` (DateOnly), `Domain` (string, max 100, required), `MaxScore` (int)
  - Navigations: `ExamResults` (1:N), `ResidencyOpenings` (1:N)
  - Index: **Unique** on `(Year)`
- **`ExamResult`**
  - Fields: `Id` (int), `ExamSessionId` (int FK -> `ExamSession`, Cascade), `Position` (int), `CompetitionNumber` (int), `CountyCode` (string, max 16, required), `CandidateName` (string, max 200, required), `IsAnonymous` (bool), `SimpleScore` (int), `WeightedScore` (double)
  - Navigations: `ExamSession`, `SpotAllocation?` (1:1 optional)
  - Indexes: Composite on `(ExamSessionId, Position)` (keyset pagination), Composite on `(ExamSessionId, CompetitionNumber)`
- **`ResidencyOpening`**
  - Fields: `Id` (int), `ExamSessionId` (int FK -> `ExamSession`, Cascade), `SpecialtyName` (string, max 200, required), `TrainingCenter` (string, max 200, required), `OpeningType` (string, max 16, required — `"Loc"` or `"Post"`), `TotalSlots` (int), `RemainingSlots` (int)
  - Navigations: `ExamSession`, `SpotAllocations` (1:N)
- **`SpotAllocation`**
  - Fields: `Id` (int), `ExamResultId` (int FK -> `ExamResult`, Cascade), `ResidencyOpeningId` (int FK -> `ResidencyOpening`, Restrict), `AllocatedAt` (DateTime)
  - Navigations: `ExamResult`, `ResidencyOpening`
  - Index: **Unique** on `(ExamResultId)` (one spot per candidate)
- **`ApiKey`**
  - Fields: `Id` (int), `OwnerName` (string, max 100, required), `KeyHash` (string, max 128, required), `IsActive` (bool), `CreatedAt` (DateTime)
  - Index: **Unique** on `(KeyHash)`

## Detected CSV Format (`data/2025.csv`, first 2 lines only)
- **Delimiter:** `,` (comma)
- **Headers:** `Pozitie`, `Nr_Concurs`, `Judet`, `Nume_Prenume`, `Scor_Simplu`, `Scor_Ponderat`, `source_file`
- **Sample row (line 2):** `1,2495,B,TRIFU M. ANDREI,944,699.850281,3`

## Custom CQRS & Mediator (`src/ReziHub.Api/Common/Mediator/`)
No third-party Mediator library; plain C# + DI.
- `IRequest<TResponse>` — base request marker.
- `ICommand<TResponse> : IRequest<TResponse>` / `IQuery<TResponse> : IRequest<TResponse>` — explicit CQRS separation.
- `IRequestHandler<in TRequest, TResponse>` — single `Task<TResponse> HandleAsync(TRequest request, CancellationToken ct)` method.
- `IMediator` / `Mediator` — resolves `IRequestHandler<requestType, TResponse>` via `IServiceProvider.GetRequiredService` and invokes `HandleAsync` (unwraps `TargetInvocationException` via `ExceptionDispatchInfo`).
- `services.AddCustomMediator(typeof(Program).Assembly)` (in `Program.cs`) — registers `IMediator` and all concrete `IRequestHandler<,>` implementations in the assembly as `Scoped`.

## API Key Authentication (`src/ReziHub.Api/Infrastructure/Auth/`)
- **Scheme:** `"ApiKey"` (`ApiKeyAuthenticationHandler.SchemeName`), header `"X-Api-Key"` (`ApiKeyAuthenticationHandler.HeaderName`).
- **Hashing:** `ApiKeyHasher.Hash(string rawKey)` computes lowercase hex SHA-256 (`SHA256.HashData` + `Convert.ToHexStringLower`). Raw keys are never stored in the database.
- **Validation (`ApiKeyAuthenticationHandler`):**
  - Missing/empty `X-Api-Key` header -> `AuthenticateResult.NoResult()`.
  - Hashes incoming key, queries `AppDbContext.ApiKeys` (`AsNoTracking`) for `IsActive && KeyHash == computedHash`, verifies equality with `CryptographicOperations.FixedTimeEquals`.
  - Valid -> `ClaimsPrincipal` with `ClaimTypes.Name = OwnerName` and `Claim("api_key_id", Id.ToString())`.
  - Invalid/inactive -> `AuthenticateResult.Fail("Invalid or inactive API key.")`.
- **Pipeline (`Program.cs`):** `AddAuthentication("ApiKey").AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>("ApiKey", _ => { })` + `AddAuthorization()`; `app.UseAuthentication()` runs immediately before `app.UseAuthorization()`.
- **Seeded Dev Key (`DbSeeder`, Development only):** when `IHostEnvironment.IsDevelopment()` and `ApiKeys` is empty, seeds `OwnerName = "LocalDev"`, `IsActive = true`, hashed value of **`rezihub-dev-key-2026`** (header: `X-Api-Key: rezihub-dev-key-2026`). Not seeded outside Development.

## Implemented Endpoints (Controllers inject `IMediator` ONLY)
- **Public (`GET`):**
  - `GET /api/sessions` -> `200 OK` (`GetSessionsQuery`, `AsNoTracking`, ordered by `Year` desc)
  - `GET /api/sessions/{id:int}` -> `200 OK` | `404 NotFound` (`GetSessionByIdQuery`, `AsNoTracking`)
  - `GET /api/sessions/{sessionId:int}/openings?trainingCenter=&openingType=&onlyAvailable=false` -> `200 OK` | `404 NotFound` (`GetOpeningsQuery`, verifies session exists, `AsNoTracking`, ordered by `SpecialtyName`, `TrainingCenter`)
  - `GET /api/sessions/{sessionId:int}/results?afterPosition=&pageSize=50&county=&minScore=` -> `200 OK` (`KeysetPageResponse<ExamResultDto>`) | `400 BadRequest` (`pageSize` outside `1..200`) | `404 NotFound` (`GetResultsQuery`: `AsNoTracking`, true keyset pagination via `Position > afterPosition`, `OrderBy(Position)`, `Take(pageSize + 1)` — no `Skip`/`OFFSET`, no `COUNT(*)`)
  - `GET /api/sessions/{sessionId:int}/results/{competitionNumber:int}` -> `200 OK` (`ExamResultDetailDto`, enriched with `Passed`, `ScoreBand`, `Percentile` from `ScoringEngine`) | `404 NotFound` (`GetResultByCompetitionNumberQuery`, `AsNoTracking`, uses `(ExamSessionId, CompetitionNumber)` index)
  - `GET /api/sessions/{sessionId:int}/statistics` -> `200 OK` (`SessionStatistics`) | `404 NotFound` (`GetSessionStatisticsQuery`, `AsNoTracking` minimal projection -> `ScoringEngine.ComputeStatistics`, `[OutputCache(PolicyName = "StatisticsPolicy")]`)
  - `GET /api/sessions/{sessionId:int}/chances?score=...&center=...` -> `200 OK` (`ChanceAssessment[]`) | `400 BadRequest` (`score < 0`) | `404 NotFound` (`GetAdmissionChancesQuery`, `AsNoTracking`, optional case-insensitive `TrainingCenter` filter -> `ScoringEngine.EvaluateChances`)
  - `GET /api/allocations/{id:int}` -> `200 OK` (`AllocationDto`) | `404 NotFound` (`GetAllocationByIdQuery`, `AsNoTracking`)
  - `GET /api/allocations?sessionId=...` -> `200 OK` (`IReadOnlyList<AllocationDto>`, ordered by `Position`) | `404 NotFound` if session missing (`GetAllocationsBySessionQuery`, `AsNoTracking`)
- **Protected (`[Authorize]`, requires valid `X-Api-Key`):**
  - `POST /api/sessions` -> `201 Created` (`CreatedAtAction`) | `400 BadRequest` | `401 Unauthorized` | `409 Conflict` (`CreateSessionCommand`: `Year` 2000–2100, `MaxScore > 0`, non-empty `Domain` <= 100 chars, unique `Year`)
  - `POST /api/sessions/{sessionId:int}/openings` -> `201 Created` (`CreatedAtAction`) | `400 BadRequest` | `401 Unauthorized` | `404 NotFound` (`CreateOpeningCommand`: verifies session exists, non-empty `SpecialtyName`/`TrainingCenter` <= 200 chars, `OpeningType` `"Loc"` or `"Post"`, `TotalSlots > 0`, initializes `RemainingSlots = TotalSlots`)
  - `POST /api/sessions/{sessionId:int}/results/import` (`IFormFile file`) -> `200 OK` (`ImportResultsResponse(ImportedCount, SkippedCount)`) | `400 BadRequest` (empty file or invalid header) | `401 Unauthorized` | `404 NotFound` (`ImportResultsCommand`: parses via `CsvResultParser`, skips existing and intra-file duplicate `CompetitionNumber` rows, bulk inserts in batches of 2000 with `AutoDetectChangesEnabled = false`, updates `session.MaxScore` if higher; evicts `"statistics"` output cache tag via `IOutputCacheStore` when `ImportedCount > 0`)
  - `POST /api/allocations` -> `201 Created` (`CreatedAtAction` -> `GetById`) | `400 BadRequest` (different sessions or score below F# `ScoringEngine.PassingThreshold`) | `401 Unauthorized` | `404 NotFound` (missing result or opening) | `409 Conflict` (already allocated, no remaining slots, or Postgres `23505` unique violation) (`CreateAllocationCommand`: DB transaction + atomic `ExecuteUpdateAsync` decrement with `RemainingSlots > 0`)
  - `DELETE /api/allocations/{id:int}` -> `204 No Content` | `401 Unauthorized` | `404 NotFound` (`DeleteAllocationCommand`: DB transaction removes allocation and atomically increments `RemainingSlots` where `RemainingSlots < TotalSlots`)

## F# Analytics Module (`src/ReziHub.Analytics.FSharp/ScoringEngine.fs`)
Pure functional module (no side effects, C#-friendly records and plain arrays):
- **Discriminated Union:** `ScoreBand = Top10Percent | Passed | Failed`
- **Records:** `ResultSample`, `OpeningSample`, `CountySummary`, `SessionStatistics`, `ChanceAssessment`
- **`ScoringEngine` static methods:**
  - `PassingThreshold(maxScore)` -> `round2(maxScore * 0.6)` (60% Romanian residency rule)
  - `Top10Cutoff(allSimpleScores)` -> 90th-percentile cutoff score (returns `0` on empty array)
  - `ClassifyScore(maxScore, top10Cutoff, simpleScore)` -> `ScoreBand`
  - `BandToString(band)` -> `"Top10Percent" | "Passed" | "Failed"`
  - `CalculatePercentile(allSimpleScores, candidateScore)` -> percentage `<= candidateScore`, rounded to 2 decimals (returns `0.0` on empty array)
  - `ComputeStatistics(year, maxScore, samples)` -> `SessionStatistics` (handles empty array; `ByCounty` sorted by `AverageSimpleScore` desc; rates/averages/median rounded to 2 decimals)
  - `EvaluateChances(maxScore, openings, candidateScore, allSimpleScores)` -> `ChanceAssessment[]` (`"Ineligible"` | `"Full"` | `"High"` | `"Borderline"` | `"Low"`)

## Output Caching (`Program.cs`)
- Named policy `"StatisticsPolicy"`: expires in **10 minutes**, tagged `"statistics"`.
- Middleware `app.UseOutputCache();` registered before `app.MapControllers()`.
- Applied to `GET /api/sessions/{sessionId:int}/statistics`.
- Invalidated in `ResultsController.Import` via `await cacheStore.EvictByTagAsync("statistics", ct)` when `ImportedCount > 0`.

### `ExamResultDetailDto` Shape (`Features/Results/ResultDtos.cs`)
Extends `ExamResultDto` fields with `bool Passed`, `string ScoreBand`, `double Percentile` (list endpoint still returns `KeysetPageResponse<ExamResultDto>` unchanged).

### `KeysetPageResponse<T>` Shape (`Features/Results/ResultDtos.cs`)
```csharp
public sealed record KeysetPageResponse<T>(
    IReadOnlyList<T> Items,
    int PageSize,
    int? NextAfterPosition,
    bool HasMore);
```

## Shared CSV Parser (`src/ReziHub.Api/Infrastructure/CsvResultParser.cs`)
- Zero-dependency static parser using delimiter `,`, UTF-8 encoding (with BOM detection, `leaveOpen: true`), and `CultureInfo.InvariantCulture` for `int` scores/positions and `double` `WeightedScore`.
- Matches required headers by name (`Pozitie`, `Nr_Concurs`, `Judet`, `Nume_Prenume`, `Scor_Simplu`, `Scor_Ponderat`); ignores `source_file`.
- Handles quoted fields containing commas (needed for 2 rows in `data/2023.csv`) and escaped `""` quotes, trims whitespace and surrounding quotes, normalizes `CountyCode` to uppercase.
- Skips blank lines and safely skips/counts malformed rows (unclosed quotes, missing columns, invalid numbers, non-finite `WeightedScore`, empty or oversized `CountyCode`/`CandidateName`).
- Sets `IsAnonymous = true` when `Nume_Prenume` contains `"cerere anonimat"` (case-insensitive).

## Startup Seeder (`src/ReziHub.Api/Infrastructure/DbSeeder.cs`)
- Invoked at startup via `await DbSeeder.SeedAsync(app.Services);` in `Program.cs`.
- Runs `MigrateAsync()` if EF migrations exist, otherwise falls back to `EnsureCreatedAsync()` (note: drop/recreate dev DB before first `dotnet ef database update` if `EnsureCreated` created the schema).
- Idempotently seeds 1 dev `ApiKey` (`OwnerName = "LocalDev"`, hashed `"rezihub-dev-key-2026"`, `IsActive = true`) **only** when `IHostEnvironment.IsDevelopment()` and `ApiKeys` is empty.
- Idempotently seeds `ExamSessions` (only when empty): `2023` (`2023-11-19`, `"Medicina"`, `936`), `2024` (`2024-11-17`, `"Medicina"`, `937`), `2025` (`2025-11-16`, `"Medicina"`, `944`).
- Idempotently seeds 15 realistic Romanian `ResidencyOpenings` for the `2025` session (only when empty), mixing `"Loc"` (9) and `"Post"` (6) across `Cluj-Napoca`, `Bucuresti`, `Targu Mures`, `Iasi`, and `Timisoara`.
- Idempotently imports `data/{year}.csv` from `AppContext.BaseDirectory` for `2023`–`2025` (only if the file exists AND `ExamResults` has no rows for that `session.Id`). Total ~18.9k rows (`5733` + `6243` + `6956`).
- Bulk inserts in batches of `2000` rows per `SaveChangesAsync` with `AutoDetectChangesEnabled = false` inside `try/finally` (plus `ChangeTracker.Clear()` per batch), and updates `session.MaxScore` if it differs from the imported max `SimpleScore`.

## OpenAPI & Scalar UI (`src/ReziHub.Api/Infrastructure/OpenApi/`)
- **Document & Operation Transformer:** `ApiKeySecurityTransformer` implements both `IOpenApiDocumentTransformer` and `IOpenApiOperationTransformer` using `Microsoft.OpenApi` v2 types (`OpenApiSecurityScheme`, `OpenApiSecuritySchemeReference`, `OpenApiSecurityRequirement`).
  - Sets `Title = "ReziHub API"`, `Version = "v1"`, and brief domain description.
  - Defines security scheme `"ApiKey"` (`SecuritySchemeType.ApiKey`, header `X-Api-Key`, noting SHA-256 hashed verification).
  - Applies `"ApiKey"` security requirement **only** to endpoints with `IAuthorizeData` (and without `IAllowAnonymous`); public `GET` endpoints have no lock icon.
- **Controller Metadata:** All 5 controllers (`Sessions`, `Openings`, `Results`, `Statistics`, `Allocations`) carry `[Tags(...)]`, concise XML `<summary>`/`<param>` comments (plus DTO records), and explicit `[ProducesResponseType]` attributes covering `200`/`201`/`204`/`400`/`401`/`404`/`409`. All `[Authorize]` actions document `401 Unauthorized`. `ResultsController.Import` carries `[Consumes("multipart/form-data")]`.
- **Routes (Development only, no auth required):**
  - OpenAPI JSON: **`/openapi/v1.json`** (`app.MapOpenApi()`)
  - Scalar UI: **`/scalar`** (redirects to `/scalar/`, or `/scalar/v1`) configured with `WithTitle("ReziHub API")` and `AddPreferredSecuritySchemes(["ApiKey"])`.

## Automated Testing (`tests/ReziHub.Tests/`, xUnit)
- **Test Strategy:** Uses `Microsoft.EntityFrameworkCore.Sqlite` `10.0.15` (test project **only**) with an open in-memory `SqliteConnection("DataSource=:memory:")` and `EnsureCreated()`. Runs completely standalone without Docker or PostgreSQL while still supporting real relational constraints, transactions, and `ExecuteUpdateAsync` (unlike EF Core's `InMemory` provider). No mocking libraries (Moq/NSubstitute) are used.
- **Note on Postgres race catch:** `CreateAllocationHandler` keeps its PostgreSQL `23505` unique-violation catch block for concurrent production races; SQLite tests verify the pre-check conflict path, transactions, and atomic `ExecuteUpdateAsync` slot decrement without altering production code.
- **16 test methods (21 test cases including `[Theory]` rows):**
  - `ScoringEngineTests.cs` (5 methods / 10 cases, direct F# interop): `PassingThreshold`, `ClassifyScore`/`BandToString`, `CalculatePercentile` empty edge case, `ComputeStatistics` counts/averages/median/county sorting & rounding, `EvaluateChances` across all guard branches (`Ineligible`, `Full`, `High`, `Borderline`, `Low`).
  - `CsvResultParserTests.cs` (2 methods, `MemoryStream`): valid rows with quoted commas, uppercase county normalization, invariant decimal parsing, anonymous marker detection, blank-line handling, and malformed-line skip counting.
  - `ApiKeyHasherTests.cs` (2 methods): deterministic lowercase 64-char SHA-256 vector check and distinct hashes for distinct keys.
  - `MediatorTests.cs` (2 methods, real `ServiceCollection` + `AddCustomMediator`): registered handler dispatch and `InvalidOperationException` for missing handler.
  - `ResultsAndAllocationHandlerTests.cs` (5 methods, SQLite `:memory:`): keyset pagination without overlap (`HasMore`, `NextAfterPosition`, `County` filter), duplicate session year conflict, below-threshold allocation rejection, valid allocation + atomic `RemainingSlots` decrement, and already-allocated / full-opening conflicts.

## Status
All 8 steps completed. See `README.md` for run instructions and endpoint overview (official 100-point rubric descriptions/per-item weights still need to be filled in from the external rubric PDF).
