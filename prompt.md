We are building **ReziHub** (.NET 10 Web API) across 8 separate chats. This is **Step 4 of 8**.
First, read `docs/PROGRESS.md` to load the architecture rules and current state. Only read existing source files that you directly need to modify or reference.

### Quick Config Fix (do first)
My Windows machine has a local PostgreSQL 13 occupying port `5432`.
- Update `docker-compose.yml` host port mapping to `"5433:5432"`.
- Ensure `src/ReziHub.Api/appsettings.Development.json` has `Port=5433;` in `ConnectionStrings:DefaultConnection` (create or preserve existing logging settings).

### Step 4 Tasks (ONLY do these now)

1. **F# Analytics Module (`src/ReziHub.Analytics.FSharp/ScoringEngine.fs`):**
   - Replace template `Library.fs` with `ScoringEngine.fs` (update `<Compile Include="ScoringEngine.fs" />` in `ReziHub.Analytics.FSharp.fsproj`).
   - Keep it pure, idiomatic, ~80–120 lines, and easy to explain orally:
     - **Discriminated Union:** `type ScoreBand = Top10Percent | Passed | Failed`
     - **Records (C#-friendly):**
       - `ResultSample` (`CountyCode: string`, `SimpleScore: int`, `WeightedScore: float`)
       - `OpeningSample` (`OpeningId: int`, `SpecialtyName: string`, `TrainingCenter: string`, `OpeningType: string`, `RemainingSlots: int`)
       - `CountySummary` (`CountyCode: string`, `CandidateCount: int`, `PassedCount: int`, `PassRatePercent: float`, `AverageSimpleScore: float`, `AverageWeightedScore: float`)
       - `SessionStatistics` (`Year: int`, `MaxScore: int`, `PassingThreshold: float`, `TotalCandidates: int`, `PassedCount: int`, `FailedCount: int`, `PassRatePercent: float`, `AverageSimpleScore: float`, `AverageWeightedScore: float`, `MedianSimpleScore: float`, `Top10Cutoff: int`, `ByCounty: CountySummary[]`)
       - `ChanceAssessment` (`OpeningId: int`, `SpecialtyName: string`, `TrainingCenter: string`, `OpeningType: string`, `RemainingSlots: int`, `CandidatePercentile: float`, `ChanceLevel: string`)
     - Expose `[<AbstractClass; Sealed>] type ScoringEngine =` with static methods using **pattern matching** (`match ... with`) and **higher-order functions** (`Seq.groupBy`, `Array.filter`, `Array.averageBy`, `Array.sortDescending`, etc.) — return plain arrays/primitives for effortless C# interop:
       - `PassingThreshold(maxScore: int) : float` -> `float maxScore * 0.6` (real Romanian residency 60% rule).
       - `ClassifyScore(maxScore: int, top10Cutoff: int, simpleScore: int) : ScoreBand`
       - `BandToString(band: ScoreBand) : string`
       - `CalculatePercentile(allSimpleScores: int[], candidateScore: int) : float` (handle empty array safely).
       - `ComputeStatistics(year: int, maxScore: int, samples: ResultSample[]) : SessionStatistics` (handle empty array safely; per-county summary sorted by `AverageSimpleScore` desc; `Top10Cutoff` = 90th percentile score; round rates/averages to 2 decimals).
       - `EvaluateChances(maxScore: int, openings: OpeningSample[], candidateScore: int, allSimpleScores: int[]) : ChanceAssessment[]` (use `match` with guards: below threshold -> `"Ineligible"`; `RemainingSlots <= 0` -> `"Full"`; percentile >= 75 -> `"High"`; percentile >= 50 -> `"Borderline"`; else `"Low"`).

2. **Output Caching (`src/ReziHub.Api/Program.cs` & invalidation):**
   - Register `builder.Services.AddOutputCache(...)` with a named policy `"StatisticsPolicy"` expiring in 10 minutes with tag `"statistics"`.
   - Call `app.UseOutputCache();` before `app.MapControllers()`.
   - In `ResultsController.ImportResults` (after `IMediator.SendAsync` succeeds with `ImportedCount > 0`), inject `IOutputCacheStore` and call `await cacheStore.EvictByTagAsync("statistics", ct);`.

3. **Statistics & Chances Feature (`src/ReziHub.Api/Features/Statistics/`):**
   - Vertical Slice files (DTOs + Queries + Handlers + `StatisticsController`), using `IMediator` ONLY (never inject `AppDbContext` into controllers):
   - `GetSessionStatisticsQuery(int ExamSessionId)` -> returns `SessionStatistics?` (`404` if session missing). Load minimal projected rows (`AsNoTracking`) and pass to `ScoringEngine.ComputeStatistics`.
   - `GetAdmissionChancesQuery(int ExamSessionId, int Score, string? TrainingCenter)` -> validate `Score >= 0` (`400`); check session exists (`404`); load scores + openings (`AsNoTracking`, optional case-insensitive `TrainingCenter` filter) and call `ScoringEngine.EvaluateChances`.
   - `StatisticsController` (`[Route("api/sessions/{sessionId:int}")]`) using `IMediator` ONLY:
     - `GET /api/sessions/{sessionId:int}/statistics` with `[OutputCache(PolicyName = "StatisticsPolicy")]` -> `200 OK` or `404 NotFound`.
     - `GET /api/sessions/{sessionId:int}/chances?score=...&center=...` -> `200 OK`, `400 BadRequest`, or `404 NotFound`.

4. **Enrich Candidate Detail (`src/ReziHub.Api/Features/Results/`):**
   - Keep `GET /api/sessions/{sessionId:int}/results` (list/keyset pagination) unchanged.
   - Update `GetResultByCompetitionNumberQuery` handler to compute `Passed` (`bool`), `ScoreBand` (`string`), and `Percentile` (`double`) via `ScoringEngine` and include them in the returned DTO.

5. **Update Markdown docs (`docs/`):**
   - **`docs/PROGRESS.md`** (English, concise): note port `5433` fix, mark Step 4 done, update folder tree, document F# module types/methods, OutputCache policy + tag eviction, new endpoints, enriched candidate detail DTO, and set next step to **Step 5: API Key authentication (`X-Api-Key`, SHA-256) + Allocations (repartiție)**.
   - **`docs/LEARNING_GUIDE.md`** (Hungarian, append new section): add **"4. lépés – F# funkcionális modul és Output Caching"** explaining Discriminated Union, Record típusok, pattern matching, magasabb rendű függvények (`Seq.groupBy`, `Array.averageBy`), miért használunk `array`/`seq`-et a C#–F# átjárhatóságért, a 60%-os átmenő küszöböt, valamint a szerveroldali Output Caching-et és a tag-alapú invalidálást (`EvictByTagAsync`). Add 3 short "Védési kérdés + jó válasz" Q&As.

6. **Verify:**
   - Run `dotnet build` and ensure 0 errors and 0 warnings across both C# and F# projects.