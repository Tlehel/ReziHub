# ReziHub

**ReziHub** egy **.NET 10 Web API** alkalmazás a romániai rezidensvizsga **2023–2025**-ös eredményeinek kezelésére és elemzésére (`18 932` importálható vizsgasor: `2023`: `5 733`, `2024`: `6 243`, `2025`: `6 956`). Támogatja a vizsgaidőszakok (`ExamSession`), meghirdetett szakirány-helyek (`ResidencyOpening` — `"Loc"` és `"Post"`), kurzoros (keyset) lapozású eredmény-lekérdezések, CSV-importálás, tiszta **F#** statisztikai/esélybecslő elemzés (`ScoringEngine`), valamint a tranzakcionális **repartiție** helyfoglalás (`SpotAllocation`) kezelését.

---

## Architektúra és projektstruktúra

- **Vertical Slice Architecture** a `src/ReziHub.Api/Features/` alatt (`Sessions`, `Openings`, `Results`, `Statistics`, `Allocations`).
- **Saját CQRS / Mediator** (`Common/Mediator/`): külső könyvtár nélkül; a kontrollerek kizárólag az `IMediator`-t injektálják.
- **EF Core + PostgreSQL 17**: direkt `AppDbContext` (nincs külön Repository absztrakció, nincs AutoMapper — manuális DTO mapping), Fluent API indexek és kényszerek.
- **F# analitikai modul** (`ReziHub.Analytics.FSharp/ScoringEngine.fs`): tiszta funkcionális modul (`ScoreBand` Discriminated Union, immutable Record típusok, 60%-os átmenő küszöb, percentilis, megyei aggregáció, esélybecslés).
- **Biztonság & teljesítmény**: SHA-256 hash-elt `X-Api-Key` autentikáció (a nyers kulcs sosem kerül DB-be), Output Caching (`"StatisticsPolicy"`, 10 perc, tag-alapú invalidálás importkor), OpenAPI + Scalar UI fejlesztői módban.
- **Tesztek**: önálló xUnit tesztprojekt SQLite `:memory:` relációs adatbázissal (Docker nélkül is futtatható).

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
│       ├── Common/Mediator/
│       │   ├── Mediator.cs
│       │   └── MediatorExtensions.cs
│       ├── Features/
│       │   ├── Allocations/        # Repartiție CRUD + tranzakció
│       │   ├── Openings/           # Szakirány-helyek (Loc / Post)
│       │   ├── Results/            # Keyset pagination + CSV import
│       │   ├── Sessions/           # Vizsgaidőszakok
│       │   └── Statistics/         # F# statisztika + esélybecslés
│       ├── Infrastructure/
│       │   ├── Auth/               # ApiKeyAuthenticationHandler, ApiKeyHasher
│       │   ├── Entities/           # ExamSession, ExamResult, ResidencyOpening, SpotAllocation, ApiKey
│       │   ├── OpenApi/            # ApiKeySecurityTransformer
│       │   ├── AppDbContext.cs
│       │   ├── CsvResultParser.cs
│       │   └── DbSeeder.cs
│       ├── Properties/launchSettings.json
│       ├── Program.cs
│       ├── ReziHub.Api.csproj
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

---

## Gyors indítás

### 1. Teljes stack Dockerrel (PostgreSQL + API)

```powershell
docker compose up --build -d
```

- **API alapcím:** `http://localhost:8080`
- **Scalar UI (Development):** `http://localhost:8080/scalar` *(átirányít `/scalar/` vagy `/scalar/v1`-re)*
- **OpenAPI JSON (Development):** `http://localhost:8080/openapi/v1.json`
- A `docker-compose.yml` belső Docker hálózaton a **`db:5432`** címet használja az `api` konténerből, míg a host gép felé a PostgreSQL az **`5434`**-as porton (`localhost:5434`) látszik.

Leállítás:

```powershell
docker compose down
```

### 2. Csak PostgreSQL Dockerben + helyi API

```powershell
docker compose up -d db
dotnet run --project src/ReziHub.Api
```

- Az `appsettings.Development.json` a **`localhost:5434`** host portra mutat, hogy elkerülje az ütközést egy esetleges helyi PostgreSQL (`5432`) példánnyal.
- A `launchSettings.json` szerint a helyi API címe: `http://localhost:5144` (Scalar UI: `http://localhost:5144/scalar`, OpenAPI: `http://localhost:5144/openapi/v1.json`).

### 3. Tesztek futtatása

```powershell
dotnet test
```

- Teljesen **Docker és PostgreSQL nélkül** lefut (`Microsoft.EntityFrameworkCore.Sqlite` `:memory:` kapcsolat valós tranzakciókkal, `ExecuteUpdateAsync` és unique index támogatással).
- Jelenleg **16 tesztmetódus / 21 teszteset** (`[Theory]` sorokkal együtt) található a `tests/ReziHub.Tests/` projektben.

---

## CSV formátum és fejlesztői API-kulcs

### Használt CSV fájlok (`data/2023.csv`, `data/2024.csv`, `data/2025.csv`)

- **Elválasztó:** `,` (vessző), UTF-8 kódolás, `CultureInfo.InvariantCulture` számformátum (tizedespont).
- **Fejléc:** `Pozitie,Nr_Concurs,Judet,Nume_Prenume,Scor_Simplu,Scor_Ponderat,source_file`
- **Mintasor (`data/2025.csv`, 2. sor):**
  ```csv
  1,2495,B,TRIFU M. ANDREI,944,699.850281,3
  ```
- A `source_file` oszlopot a `CsvResultParser` figyelmen kívül hagyja, az idézőjelek közötti vesszőket kezeli (`2023.csv`), és `"cerere anonimat"` egyezés esetén `IsAnonymous = true` értéket állít be.
- A `ReziHub.Api.csproj` beépített szabálya (`..\..\data\*.csv`) a CSV fájlokat a kimeneti/publish `data/` mappába másolja, így a `DbSeeder` első induláskor idempotensen betölti őket (és a `Dockerfile` is bemásolja a `data/` mappát a build stage-be).

### Fejlesztői API-kulcs

A védett (`[Authorize]`) írási végpontok az `X-Api-Key` HTTP fejlécet várják:

```http
X-Api-Key: rezihub-dev-key-2026
```

- **Csak lokális fejlesztéshez:** a `DbSeeder` kizárólag `ASPNETCORE_ENVIRONMENT=Development` mellett (és csak üres `ApiKeys` tábla esetén) seedeli a `LocalDev` kulcsot.
- Az adatbázisban **nem** a nyers kulcs, hanem a `ApiKeyHasher.Hash(...)` által számított kisbetűs hex **SHA-256 hash** tárolódik; ellenőrzéskor a `CryptographicOperations.FixedTimeEquals` fut le.

---

## Végpontok áttekintése

| Metódus | Útvonal | Hitelesítés | Státuszkódok | Szerep |
| --- | --- | --- | --- | --- |
| `GET` | `/api/sessions` | Publikus | `200` | Vizsgaidőszakok listázása év szerint csökkenő sorrendben |
| `GET` | `/api/sessions/{id}` | Publikus | `200`, `404` | Egy vizsgaidőszak lekérdezése ID alapján |
| `POST` | `/api/sessions` | `X-Api-Key` | `201`, `400`, `401`, `409` | Új vizsgaidőszak létrehozása (egyedi `Year`) |
| `GET` | `/api/sessions/{sessionId}/openings` | Publikus | `200`, `404` | Szakirány-helyek listázása (`trainingCenter`, `openingType`, `onlyAvailable`) |
| `POST` | `/api/sessions/{sessionId}/openings` | `X-Api-Key` | `201`, `400`, `401`, `404` | Új szakirány-hely (`"Loc"` / `"Post"`) felvétele |
| `GET` | `/api/sessions/{sessionId}/results` | Publikus | `200`, `400`, `404` | Keyset lapozású eredmények (`afterPosition`, `pageSize` 1–200, `county`, `minScore`) |
| `GET` | `/api/sessions/{sessionId}/results/{competitionNumber}` | Publikus | `200`, `404` | Jelölt részletes eredménye F# `Passed`, `ScoreBand`, `Percentile` mezőkkel |
| `POST` | `/api/sessions/{sessionId}/results/import` | `X-Api-Key` | `200`, `400`, `401`, `404` | `multipart/form-data` CSV import; új soroknál törli a `"statistics"` output cache tag-et |
| `GET` | `/api/sessions/{sessionId}/statistics` | Publikus | `200`, `404` | F# `SessionStatistics` (`OutputCache`: `"StatisticsPolicy"`, 10 perc) |
| `GET` | `/api/sessions/{sessionId}/chances` | Publikus | `200`, `400`, `404` | F# felvételi esélybecslés (`score`, opcionális `center`) |
| `GET` | `/api/allocations/{id}` | Publikus | `200`, `404` | Egy helyfoglalás lekérdezése ID alapján |
| `GET` | `/api/allocations?sessionId={id}` | Publikus | `200`, `404` | Adott vizsgaidőszak foglalásai `Position` sorrendben |
| `POST` | `/api/allocations` | `X-Api-Key` | `201`, `400`, `401`, `404`, `409` | Atomi repartiție foglalás tranzakcióban (60%-os F# küszöb + `ExecuteUpdateAsync` + `23505` védelem) |
| `DELETE` | `/api/allocations/{id}` | `X-Api-Key` | `204`, `401`, `404` | Foglalás törlése és `RemainingSlots` atomi visszaállítása tranzakcióban |

---

## 100 pontos értékelési táblázat

> A hivatalos leírások és pontszámok a repó gyökerében található [NET_projekt_Pontrendszer_vegleges.pdf](NET_projekt_Pontrendszer_vegleges.pdf) alapján készültek. Mind az 5 szakmai terület (1.4-es pont) lefedett; a 12.1-es védési követelményhez tartozó gyorspuska a [docs/LEARNING_GUIDE.md](docs/LEARNING_GUIDE.md) végén található.

| Kód | Hivatalos leírás | Pont | Megvalósítás helye a repóban (fájl / osztály) |
| --- | --- | ---: | --- |
| `1.7 a` | Verziókezelt (Git) repó, érdemi commit-történettel. | 5 | Git repó (`.git/`, 9 egymásra épülő commit: `2eaf265` → `0ad7ec8`, az alapkörtől a Docker + teszt + README lezárásig) |
| `1.7 b` | README: futtatási útmutató, architektúra-vázlat, a megvalósított feladatok listája. | 5 | `README.md` (architektúra, projektfa, Docker/helyi/teszt indítás, CSV + dev kulcs, végpont- és 100p táblázat) |
| `2.1 a` | REST alapelvek következetes alkalmazása, megfelelő HTTP-metódusokkal, státuszkódokkal és erőforrás-struktúrával. | 8 | `Features/*/*Controller.cs` (`Sessions`, `Openings`, `Results`, `Statistics`, `Allocations` — `GET`/`POST`/`DELETE`, `200`/`201`/`204`/`400`/`401`/`404`/`409`, `CreatedAtAction`) |
| `2.2 a` | OpenAPI leíró generálása és a végpontok teljes körű dokumentálása, a lehetséges válaszkódokkal együtt. | 5 | `Program.cs` (`AddOpenApi`, `MapOpenApi` → `/openapi/v1.json`), `ReziHub.Api.csproj` (`GenerateDocumentationFile`), `ApiKeySecurityTransformer.cs`, XML kommentek + `[Tags]` / `[ProducesResponseType]` / `[Consumes]` a kontrollereken |
| `2.2 b` | Interaktív API-dokumentációs felület (Swagger UI vagy Scalar) biztosítása. | 3 | `Program.cs` (`Scalar.AspNetCore`, `MapScalarApiReference` → `/scalar`, `WithTitle("ReziHub API")`, `AddPreferredSecuritySchemes(["ApiKey"])`) |
| `3.1 g` | API-kulcs alapú autentikáció megvalósítása, a kulcsok biztonságos tárolásával és ellenőrzésével. | 8 | `Infrastructure/Auth/ApiKeyAuthenticationHandler.cs` (`X-Api-Key`, `FixedTimeEquals`, `NoResult`/`Fail`/`Success`), `ApiKeyHasher.cs` (SHA-256 hex), `Entities/ApiKey.cs` (unique `KeyHash`), `DbSeeder.cs` (Development-only seed), `Program.cs` (`UseAuthentication` → `UseAuthorization`) |
| `5.1 b` | SQL Server / Azure SQL / SQLite-tól eltérő adatbáziskiszolgáló használata EF Core-ral (PostgreSQL, MySQL vagy más, EF Core által támogatott relációs adatbázis). | 8 | `ReziHub.Api.csproj` (`Npgsql.EntityFrameworkCore.PostgreSQL` `10.0.4`), `Program.cs` (`UseNpgsql`), `Infrastructure/AppDbContext.cs` (Fluent API), `docker-compose.yml` (`postgres:17-alpine`) |
| `5.2 d` | Keyset pagination alkalmazása nagy adathalmaz esetén. | 8 | `Features/Results/GetResults.cs` (`Position > afterPosition`, `OrderBy(Position)`, `Take(pageSize + 1)`, `OFFSET` és `COUNT(*)` nélkül), `ResultDtos.cs` (`KeysetPageResponse<T>`), `AppDbContext.cs` (`(ExamSessionId, Position)` kompozit index) |
| `9 i` | Szerveroldali Output Caching alkalmazása. | 5 | `Program.cs` (`AddOutputCache`, `"StatisticsPolicy"`, 10 perc, `"statistics"` tag; `UseOutputCache`), `StatisticsController.cs` (`[OutputCache]`), `ResultsController.cs` (`IOutputCacheStore.EvictByTagAsync("statistics", ct)` importkor) |
| `7 a` | CQRS alkalmazása a teljes alkalmazásban, a parancsok és lekérdezések lazán csatolt szétválasztásával. | 8 | `Common/Mediator/Mediator.cs` (`ICommand<T>`, `IQuery<T>`), `Features/*/*.cs` (minden végpont külön Command/Query + `IRequestHandler<,>`, olvasásnál `AsNoTracking` + DTO projekció) |
| `7 b` | Mediator tervezési minta alkalmazása (MediatR vagy azzal egyenértékű megoldás, pl. Wolverine, egyedi DI-alapú handler). | +5 | `Common/Mediator/Mediator.cs` (`IMediator`, `Mediator` DI feloldással és `ExceptionDispatchInfo`-val), `MediatorExtensions.cs` (`AddCustomMediator` assembly-szkennelés); a kontrollerek kizárólag `IMediator`-t injektálnak |
| `6.3 a` | Legalább 10 különböző üzleti logikát vagy végpontot lefedő automatizált teszt. | 12 | `tests/ReziHub.Tests/` (xUnit + SQLite `:memory:` Docker nélkül): 16 tesztmetódus / 21 teszteset (`ScoringEngineTests.cs`, `CsvResultParserTests.cs`, `ApiKeyHasherTests.cs`, `MediatorTests.cs`, `ResultsAndAllocationHandlerTests.cs`) |
| `10 a` | Alkalmazás publikálása Docker konténerbe és futtatása konténerből. | 8 | `Dockerfile` (multi-stage `sdk:10.0` → `aspnet:10.0`, `data/` bemásolás, nem-root `USER $APP_UID`), `.dockerignore`, `docker-compose.yml` (`api` + `db` szolgáltatás, `healthcheck`, `db:5432` belső / `localhost:5434` host) |
| `11 b` | F# modul készítése és C#-ból történő meghívása, pattern matching, async vagy magasabb rendű függvény használatával. | 12 | `src/ReziHub.Analytics.FSharp/ScoringEngine.fs` (`ScoreBand` Discriminated Union, immutable Record típusok, `match ... with`, `Seq.groupBy`/`Array.filter`/`Array.averageBy`/`Array.sortByDescending`), meghívva: `GetSessionStatistics.cs`, `GetAdmissionChances.cs`, `GetResultByCompetitionNumber.cs`, `CreateAllocation.cs` |
| **Összesen** | | **100 pont** | *(Az 1.4-es szakmai súlyozás szerint mind az 5 terület lefedve; a projekt emellett tartalmazza pl. a `5.1 e` indexeket, `5.3 e` tranzakciós foglalást és `10 b`/`10 c` Docker Compose + perzisztens volume-ot is — dupla pontozás nélkül.)* |
