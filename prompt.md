We are building **ReziHub** (.NET 10 Web API) across 8 separate chats. This is **Step 5 of 8**.
First, read `docs/PROGRESS.md` to load the architecture rules and current state. Only read existing source files that you directly need to modify or reference.

### Quick Non-Blocking DB Check
Before starting, quickly check `docker-compose.yml`, `src/ReziHub.Api/appsettings.Development.json`, and `src/ReziHub.Api/Properties/launchSettings.json`. Confirm `ASPNETCORE_ENVIRONMENT=Development` and port `5433` are consistently configured (fix if needed), and in your final summary add 2 lines stating if anything could still route Npgsql to local PostgreSQL 13 on port `5432`. Do NOT block Step 5 on Docker running.

### Step 5 Tasks (ONLY do these now)

1. **API Key Hashing & Authentication (`src/ReziHub.Api/Infrastructure/Auth/`):**
   - `ApiKeyHasher.cs`: static helper `Hash(string rawKey)` returning lowercase hex SHA-256 hash (`SHA256.HashData` + `Convert.ToHexStringLower`).
   - `ApiKeyAuthenticationHandler.cs`: inherits `AuthenticationHandler<AuthenticationSchemeOptions>` (scheme `"ApiKey"`, header `"X-Api-Key"`):
     - Missing/empty header -> `AuthenticateResult.NoResult()`.
     - Compute SHA-256 hash of incoming key, query `AppDbContext.ApiKeys` (`AsNoTracking`) for an active match (`k.IsActive && k.KeyHash == hash`), and verify hash equality with `CryptographicOperations.FixedTimeEquals`.
     - Valid key -> return `AuthenticateResult.Success` with `ClaimsPrincipal` (`ClaimTypes.Name = key.OwnerName`, `Claim("api_key_id", key.Id.ToString())`).
     - Invalid/inactive key -> `AuthenticateResult.Fail("Invalid or inactive API key.")`.
   - Update `Program.cs`:
     - Register `AddAuthentication("ApiKey").AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>("ApiKey", _ => { });` and `AddAuthorization();`.
     - Call `app.UseAuthentication();` right BEFORE `app.UseAuthorization();`.

2. **Dev API Key Seeding (update `src/ReziHub.Api/Infrastructure/DbSeeder.cs`):**
   - If `ApiKeys` is empty, seed 1 row: `OwnerName = "LocalDev"`, `KeyHash = ApiKeyHasher.Hash("rezihub-dev-key-2026")`, `IsActive = true`, `CreatedAt = DateTime.UtcNow`. Never store the raw key in the database. (Do NOT seed raw key in production — guard with environment check or clear dev comment.)

3. **Protect Write Endpoints with `[Authorize]`:**
   - Add `[Authorize]` to:
     - `SessionsController.CreateSession` (`POST /api/sessions`)
     - `OpeningsController.CreateOpening` (`POST /api/sessions/{sessionId:int}/openings`)
     - `ResultsController.ImportResults` (`POST /api/sessions/{sessionId:int}/results/import`)
   - Keep all existing `GET` endpoints public.

4. **Allocations Feature / Repartiție (`src/ReziHub.Api/Features/Allocations/`):**
   - Vertical Slice (DTOs + Queries/Commands + Handlers + `AllocationsController`), strictly via `IMediator` (never inject `AppDbContext` into controllers).
   - `GetAllocationByIdQuery(int Id)` -> `AllocationDto?` (`GET /api/allocations/{id:int}`, public, `200 OK` / `404 NotFound`).
   - `GetAllocationsBySessionQuery(int ExamSessionId)` -> list of allocations ordered by `Position` (`GET /api/allocations?sessionId=...`, public, `200 OK` / `404 NotFound` if session missing).
   - `CreateAllocationCommand(int ExamResultId, int ResidencyOpeningId)` (`[Authorize]`, `POST /api/allocations`):
     - Use a DB transaction (`BeginTransactionAsync`).
     - Verify `ExamResult` (with its `ExamSession`) and `ResidencyOpening` exist (`404 NotFound`).
     - Verify both belong to the same `ExamSessionId` (`400 BadRequest`).
     - Check Romanian 60% passing rule via F# `ScoringEngine.PassingThreshold(session.MaxScore)`: if `result.SimpleScore < threshold`, return `400 BadRequest`.
     - Check candidate has no existing allocation (`409 Conflict`).
     - Atomically decrement `RemainingSlots` where `Id == openingId && RemainingSlots > 0` (`ExecuteUpdateAsync` — if 0 rows affected, return `409 Conflict`), insert `SpotAllocation`, save, and commit.
     - Catch `DbUpdateException` (Postgres unique violation `23505` on `ExamResultId`) -> rollback and return `409 Conflict`.
     - Return `201 Created` (`CreatedAtAction` pointing to `GetById`).
   - `DeleteAllocationCommand(int Id)` (`[Authorize]`, `DELETE /api/allocations/{id:int}`):
     - Inside transaction: load allocation (`404 NotFound`), delete it, increment associated opening's `RemainingSlots` (without exceeding `TotalSlots`), save, commit -> `204 No Content`.

5. **Update Markdown docs (`docs/`):**
   - **`docs/PROGRESS.md`** (English, concise): mark Step 5 done, update folder tree, document `"ApiKey"` auth scheme + `X-Api-Key` header + seeded dev key value for local testing, list protected vs public endpoints, document `AllocationsController` endpoints & status codes, and set next step to **Step 6: OpenAPI metadata, XML docs, `X-Api-Key` security scheme, and Scalar UI**.
   - **`docs/LEARNING_GUIDE.md`** (Hungarian, append new section): add **"5. lépés – API-kulcs autentikáció (SHA-256) és Repartiție foglalási tranzakciók"** explaining:
     - Miért tárolunk SHA-256 hash-t az adatbázisban a sima API-kulcs helyett, és mire jó a `CryptographicOperations.FixedTimeEquals`.
     - Hogyan működik az egyedi `AuthenticationHandler`, mi a különbség a `401 Unauthorized` és `403 Forbidden` között, és miért kötelező az `UseAuthentication()` a `UseAuthorization()` előtt.
     - Hogyan akadályozza meg a DB tranzakció + unique index + feltételes `RemainingSlots > 0` csökkentés a dupla foglalást és a túlcsordulást (`409 Conflict`).
     - 3 rövid "Védési kérdés + jó válasz" Q&A.

6. **Verify:**
   - Run `dotnet build` and ensure 0 errors and 0 warnings across both C# and F# projects.