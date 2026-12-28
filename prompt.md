We are building **ReziHub** (.NET 10 Web API) across 8 separate chats. This is **Step 3 of 8**.
First, read `docs/PROGRESS.md` to load the architecture rules, detected CSV delimiter/headers, and current state. Only read existing source files that you directly need to modify or reference.

### Step 3 Tasks (ONLY do these now)

1. **Shared CSV Result Parser (`src/ReziHub.Api/Infrastructure/CsvResultParser.cs`):**
   - Create a small, clean, zero-dependency static parser using the exact delimiter and columns recorded in `docs/PROGRESS.md` (`Pozitie`, `Nr_Concurs`, `Judet`, `Nume_Prenume`, `Scor_Simplu`, `Scor_Ponderat`, `source_file`).
   - Parse `Stream` with UTF-8 encoding and `CultureInfo.InvariantCulture` (for `double` `WeightedScore`).
   - Trim whitespace and surrounding quotes if present; skip empty or malformed lines safely (count skipped lines).
   - Set `IsAnonymous = true` if `Nume_Prenume` contains `"cerere anonimat"` (case-insensitive).
   - Ignore `source_file` (not stored in DB).

2. **Startup Seeding for 2023–2025 CSVs (update `src/ReziHub.Api/Infrastructure/DbSeeder.cs`):**
   - For each seeded session (`2023`, `2024`, `2025`), look for `Path.Combine(AppContext.BaseDirectory, "data", $"{session.Year}.csv")`.
   - Keep it strictly idempotent: only import if the file exists AND `ExamResults` has no rows yet for that `session.Id`.
   - For fast bulk insert (~15k–20k rows total), temporarily set `db.ChangeTracker.AutoDetectChangesEnabled = false` in a `try/finally` block and insert in batches of 2000 rows per `SaveChangesAsync`.
   - After importing, if `MaxScore` differs from the actual max `SimpleScore` in the imported rows, update `session.MaxScore`.

3. **Results Feature with Keyset Pagination (`src/ReziHub.Api/Features/Results/`):**
   - Vertical Slice files (DTOs + Queries/Commands + Handlers + `ResultsController`), strictly using `IMediator` (never inject `AppDbContext` into controllers):
   - **`KeysetPageResponse<T>`** (can live in `Common/` or `Features/Results/`): `IReadOnlyList<T> Items`, `int PageSize`, `int? NextAfterPosition`, `bool HasMore`.
   - **`GetResultsQuery(int ExamSessionId, int? AfterPosition, int PageSize = 50, string? County = null, int? MinScore = null)`**:
     - Validate `PageSize` (clamp or reject outside `1..200`, return `400` if invalid; return `404` if session doesn't exist).
     - **TRUE Keyset Pagination (NO `.Skip()` / NO SQL `OFFSET`):**
       - Start from `AsNoTracking().Where(r => r.ExamSessionId == query.ExamSessionId)`.
       - Apply optional `County` (trimmed, uppercase match) and `MinScore` (`r.SimpleScore >= minScore`) filters.
       - If `AfterPosition.HasValue`, apply `.Where(r => r.Position > AfterPosition.Value)`.
       - Order by `.OrderBy(r => r.Position)` (uses the `(ExamSessionId, Position)` composite index).
       - Fetch `.Take(pageSize + 1)` rows to detect `HasMore` without an extra `COUNT(*)` query. If count > `pageSize`, drop the extra item, set `HasMore = true`, and set `NextAfterPosition = items[^1].Position`.
   - **`GetResultByCompetitionNumberQuery(int ExamSessionId, int CompetitionNumber)`**:
     - Returns `ExamResultDto?` (`404` if session or candidate not found).
   - **`ImportResultsCommand(int ExamSessionId, Stream CsvStream)`**:
     - Checks session exists (`404`); parses stream via `CsvResultParser`; skips rows whose `CompetitionNumber` already exists in that session; bulk inserts new rows; updates `session.MaxScore` if a higher score was imported; returns `ImportResultsResponse(int ImportedCount, int SkippedCount)`.
   - **`ResultsController`** (`[Route("api/sessions/{sessionId:int}/results")]`):
     - `GET /api/sessions/{sessionId:int}/results` -> `200 OK`, `400 BadRequest`, `404 NotFound`
     - `GET /api/sessions/{sessionId:int}/results/{competitionNumber:int}` -> `200 OK`, `404 NotFound`
     - `POST /api/sessions/{sessionId:int}/results/import` (`IFormFile file`) -> `200 OK`, `400 BadRequest`, `404 NotFound`
   - Note: Do NOT add Output Caching or API Key auth yet (Steps 4 and 5).

4. **Update Markdown docs (`docs/`):**
   - **`docs/PROGRESS.md`** (English, concise): mark Step 3 done, update folder tree, document `CsvResultParser`, `DbSeeder` CSV auto-import, `ResultsController` endpoints, `KeysetPageResponse<T>` shape, and set next step to **Step 4: F# analytics module (`ReziHub.Analytics.FSharp`) + Statistics & Chances endpoints + Output Caching**.
   - **`docs/LEARNING_GUIDE.md`** (Hungarian, append new section): add **"3. lépés – CSV importálás és Keyset Pagination (kurzoros lapozás)"** explaining:
     - Miért lassul le a hagyományos `OFFSET` / `Skip()` lapozás nagy táblákon, és hogyan használja ki a Keyset pagination (`WHERE Position > @afterPosition ORDER BY Position LIMIT N+1`) a korábban létrehozott `(ExamSessionId, Position)` kompozit indexet.
     - Miért kérünk le `pageSize + 1` sort a felesleges `COUNT(*)` lekérdezés helyett.
     - Miért fontos az `InvariantCulture` a tizedespontos `Scor_Ponderat` beolvasásánál, és miért kapcsoljuk ki az `AutoDetectChangesEnabled`-et tömeges beszúrásnál.
     - 3 rövid "Védési kérdés + jó válasz" tipp a Keyset paginationről és a tömeges importról.

5. **Verify:**
   - Run `dotnet build` and ensure 0 errors/warnings.