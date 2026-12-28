We are building **ReziHub** (.NET 10 Web API) across 8 separate chats. This is **Step 7 of 8**.
First, read `docs/PROGRESS.md` to load the architecture rules and current state. Only read existing source files that you directly need to test (`ScoringEngine.fs`, `CsvResultParser.cs`, `ApiKeyHasher.cs`, `Mediator`, and the handlers you test).

### Step 7 Tasks (ONLY do these now)

1. **Test Project Setup (`tests/ReziHub.Tests/ReziHub.Tests.csproj`):**
   - Delete template `UnitTest1.cs` if present.
   - Add `Microsoft.EntityFrameworkCore.Sqlite` (.NET 10 compatible version) to the test project ONLY (do NOT add it to `ReziHub.Api`). Use SQLite in-memory (`DataSource=:memory:`) for EF Core handler tests so `dotnet test` passes standalone without Docker/PostgreSQL AND still supports transactions and `ExecuteUpdateAsync` (unlike the EF Core `InMemory` provider).
   - Keep mocking libraries out (no Moq/NSubstitute needed).

2. **Write 12–14 Clean, Fast xUnit Tests (`tests/ReziHub.Tests/`):**
   Organize into small, focused test classes with clear `Method_Scenario_ExpectedResult` names (use `[Theory]`/`[InlineData]` only where natural, and ensure there are **at least 12 distinct test methods**):

   - **`ScoringEngineTests.cs`** (direct F# interop tests, no DB):
     1. `PassingThreshold_Computes60PercentOfMaxScore` (e.g. `937 -> 562.2`, `944 -> 566.4`).
     2. `ClassifyScore_ReturnsExpectedScoreBand` (tests `Failed`, `Passed`, `Top10Percent`).
     3. `CalculatePercentile_EmptyArray_ReturnsZero` (edge case).
     4. `ComputeStatistics_ValidSamples_ComputesCountsAveragesAndCountyGrouping` (verifies `TotalCandidates`, `PassedCount`, `FailedCount`, `PassRatePercent`, `MedianSimpleScore`, `ByCounty` ordering/rounding).
     5. `EvaluateChances_CoversAllGuardBranches` (verifies `"Ineligible"`, `"Full"`, `"High"`, `"Borderline"`, `"Low"`).

   - **`CsvResultParserTests.cs`** (in-memory `MemoryStream`, no disk/DB):
     6. `Parse_ValidRows_MapsScoresAndInvariantCultureDecimal` (using the exact delimiter/headers from `docs/PROGRESS.md`).
     7. `Parse_AnonymousMarkerAndMalformedLines_SetsIsAnonymousAndCountsSkipped`.

   - **`ApiKeyHasherTests.cs`** (no DB):
     8. `Hash_SameKey_IsDeterministicLowercaseSha256` (64 hex chars, matches known or repeated hash) and `Hash_DifferentKeys_ProducesDifferentHashes`.

   - **`MediatorTests.cs`** (real `ServiceCollection` + `AddCustomMediator`, no DB):
     9. `SendAsync_RegisteredHandler_ReturnsExpectedResult`.
     10. `SendAsync_MissingHandler_ThrowsInvalidOperationException` (or exact exception thrown by current `Mediator` implementation).

   - **`ResultsAndAllocationHandlerTests.cs`** (shared helper creating an open SQLite `:memory:` `SqliteConnection` + `AppDbContext` with `EnsureCreated()`):
     11. `GetResultsQuery_KeysetPagination_PaginatesWithoutOverlapAndSetsNextCursor` (seeds e.g. 5 results, fetches pageSize 2, then next page using `NextAfterPosition`, checks `HasMore` true then false, and optional `County` filter).
     12. `CreateSessionCommand_DuplicateYear_ReturnsConflict`.
     13. `CreateAllocationCommand_BelowPassingThreshold_ReturnsBadRequest`.
     14. `CreateAllocationCommand_ValidCandidate_CreatesAllocationAndDecrementsRemainingSlots`.
     15. `CreateAllocationCommand_AlreadyAllocatedOrFullOpening_ReturnsConflict` (covers double-allocation and `RemainingSlots == 0`).

   *(Note: Check the exact return types/signatures of handlers and exceptions before writing tests. Do NOT alter production logic unless there is a genuine bug; if any handler relies strictly on Postgres-specific SQL syntax incompatible with SQLite, note it briefly and test cleanly without weakening production code.)*

3. **Update Markdown docs (`docs/`):**
   - **`docs/PROGRESS.md`** (English, concise): mark Step 7 done, update folder tree with test files, list test count and categories, note SQLite in-memory test strategy, and set next step to **Step 8: Multi-stage Dockerfile + final README.md**.
   - **`docs/LEARNING_GUIDE.md`** (Hungarian, append new section): add **"7. lépés – Automatizált tesztelés xUnit-tal"** explaining:
     - Mi a különbség a unit teszt és az integrációs/handler teszt között (AAA minta: Arrange – Act – Assert).
     - Miért használunk **SQLite in-memory** adatbázist az EF Core `InMemory` provider helyett (tranzakciók, `ExecuteUpdateAsync`, valódi relációs kényszerek, zéró Docker-függőség).
     - Hogyan teszteltük közvetlenül C#-ból az F# `ScoringEngine` modult és a kulcsos `Mediator` hívást.
     - 3 rövid "Védési kérdés + jó válasz" tipp.

4. **Verify:**
   - Run `dotnet build` and `dotnet test` and confirm **0 errors, 0 warnings, and ALL tests passing**. Print the final test summary output.