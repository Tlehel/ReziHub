We are building **ReziHub** (.NET 10 Web API) across 8 separate chats. This is **Step 2 of 8**.
First, read `docs/PROGRESS.md` to load the architecture rules and current state. Only read existing source files that you directly need to modify or reference.

### Step 2 Tasks (ONLY do these now)

1. **Custom CQRS & Mediator (`src/ReziHub.Api/Common/Mediator/`):**
   - No third-party packages (no MediatR). Keep it ~30–50 lines total, easy to explain orally:
     - `IRequest<TResponse>`
     - `ICommand<TResponse> : IRequest<TResponse>` and `IQuery<TResponse> : IRequest<TResponse>` (explicit CQRS separation)
     - `IRequestHandler<in TRequest, TResponse> where TRequest : IRequest<TResponse>` with `Task<TResponse> HandleAsync(TRequest request, CancellationToken ct)`
     - `IMediator` with `Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken ct = default)`
     - `Mediator` implementation resolving `IRequestHandler<,>` dynamically via `IServiceProvider` and invoking `HandleAsync`.
     - Extension method `AddCustomMediator(this IServiceCollection services, Assembly assembly)` registering `IMediator` and all `IRequestHandler<,>` classes as Scoped. Register it in `Program.cs`.

2. **Sessions Feature (`src/ReziHub.Api/Features/Sessions/`):**
   - Vertical Slice files (DTOs + Queries/Commands + Handlers + `SessionsController`):
   - `GetSessionsQuery` (`AsNoTracking`, ordered by `Year` descending).
   - `GetSessionByIdQuery` (returns `SessionDto?`).
   - `CreateSessionCommand` (validates `Year` between 2000–2100, `MaxScore > 0`, non-empty `Domain`; returns conflict if `Year` already exists).
   - `SessionsController` (`[Route("api/sessions")]`) using `IMediator` ONLY (never inject `AppDbContext` into controllers):
     - `GET /api/sessions` -> `200 OK`
     - `GET /api/sessions/{id:int}` -> `200 OK` or `404 NotFound`
     - `POST /api/sessions` -> `201 Created` (`CreatedAtAction`), `400 BadRequest`, or `409 Conflict`

3. **Openings Feature (`src/ReziHub.Api/Features/Openings/`):**
   - `GetOpeningsQuery(int ExamSessionId, string? TrainingCenter, string? OpeningType, bool OnlyAvailable = false)`:
     - Checks session exists; filters openings with `AsNoTracking`, ordered by `SpecialtyName`, `TrainingCenter`.
   - `CreateOpeningCommand(int ExamSessionId, string SpecialtyName, string TrainingCenter, string OpeningType, int TotalSlots)`:
     - Checks session exists (`404`); validates `OpeningType` is `"Loc"` or `"Post"` and `TotalSlots > 0` (`400`); sets `RemainingSlots = TotalSlots`.
   - `OpeningsController` (`[Route("api/sessions/{sessionId:int}/openings")]`) using `IMediator` ONLY:
     - `GET /api/sessions/{sessionId:int}/openings` -> `200 OK` or `404 NotFound`
     - `POST /api/sessions/{sessionId:int}/openings` -> `201 Created`, `400 BadRequest`, or `404 NotFound`
   - Note: Do NOT add authentication yet (API key auth comes in Step 5).

4. **Idempotent Startup Seeder (`src/ReziHub.Api/Infrastructure/DbSeeder.cs`):**
   - Create a simple static/scoped seeder invoked at app startup (after `EnsureCreated`/pending migrations check or just querying existing tables safely):
     - Seed the 3 real exam sessions if `ExamSessions` is empty:
       - `2023` (`2023-11-19`, `"Medicina"`, `MaxScore: 936`)
       - `2024` (`2024-11-17`, `"Medicina"`, `MaxScore: 937`)
       - `2025` (`2025-11-16`, `"Medicina"`, `MaxScore: 944`)
     - Seed ~15 realistic Romanian `ResidencyOpening` rows for the `2025` session (mix of `"Loc"` and `"Post"` across `Cluj-Napoca`, `Bucuresti`, `Targu Mures`, `Iasi`, `Timisoara`, e.g. `Cardiologie`, `Dermatovenerologie`, `Radiologie - imagistica medicala`, `Medicina de familie`, `Chirurgie generala`, `Pediatrie`, `Neurologie`, `Psihiatrie`) if `ResidencyOpenings` is empty.
   - Do NOT import CSV results yet (that is Step 3).

5. **Update Markdown docs (`docs/`):**
   - **`docs/PROGRESS.md`** (English, concise): mark Step 2 done, update folder tree, document Mediator interfaces/DI registration, all implemented endpoints + status codes, `DbSeeder` behavior, and set next step to **Step 3: CSV import (`2023-2025`) + Results endpoints with Keyset pagination**.
   - **`docs/LEARNING_GUIDE.md`** (Hungarian, append new section): add **"2. lépés – CQRS, saját Mediator minta és REST alapelvek"** explaining why we separate `ICommand` and `IQuery`, how our custom `Mediator` resolves handlers via DI (no magic!), why controllers never inject `AppDbContext`, why `AsNoTracking()` matters on read queries, and REST status codes (`200`, `201`, `400`, `404`, `409`). Add 3 short "Védési kérdés + jó válasz" Q&As.

6. **Verify:**
   - Run `dotnet build` and ensure 0 errors/warnings.