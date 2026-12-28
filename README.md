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
- A `docker-compose.yml` belső Docker hálózaton a **`db:5432`** címet használja az `api` konténerből, míg a host gép felé a PostgreSQL az **`5433`**-as porton (`localhost:5433`) látszik.

Leállítás:

```powershell
docker compose down
```

### 2. Csak PostgreSQL Dockerben + helyi API

```powershell
docker compose up -d db
dotnet run --project src/ReziHub.Api
```

- Az `appsettings.Development.json` a **`localhost:5433`** host portra mutat, hogy elkerülje az ütközést egy esetleges helyi PostgreSQL (`5432`) példánnyal.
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

> **Megjegyzés:** Az eredeti értékelési PDF nem található a repóban (`*.pdf` kizárva), ezért a 14 kiválasztott kód alábbi táblázatában **csak a kód alapján igazolt elemek** szerepelnek — a hivatalos leírás és az elemenkénti pontszámok pontosításához kérjük beilleszteni a PDF szerinti értékeket (`Összesen: 100 pont`).

| Kód | Hivatalos leírás / Pontszám | Megvalósítás helye a repóban (fájl / osztály) |
| --- | --- | --- |
| `1.7 a` | *(PDF-ből pontosítandó)* | *(PDF-ből pontosítandó)* |
| `1.7 b` | *(PDF-ből pontosítandó)* | *(PDF-ből pontosítandó)* |
| `2.1 a` | *(PDF-ből pontosítandó)* | *(PDF-ből pontosítandó)* |
| `2.2 a` | *(PDF-ből pontosítandó)* | *(PDF-ből pontosítandó)* |
| `2.2 b` | *(PDF-ből pontosítandó)* | *(PDF-ből pontosítandó)* |
| `3.1 g` | *(PDF-ből pontosítandó)* | *(PDF-ből pontosítandó)* |
| `5.1 b` | *(PDF-ből pontosítandó)* | *(PDF-ből pontosítandó)* |
| `5.2 d` | *(PDF-ből pontosítandó)* | *(PDF-ből pontosítandó)* |
| `9 i` | *(PDF-ből pontosítandó)* | *(PDF-ből pontosítandó)* |
| `7 a` | *(PDF-ből pontosítandó)* | *(PDF-ből pontosítandó)* |
| `7 b` | *(PDF-ből pontosítandó)* | *(PDF-ből pontosítandó)* |
| `6.3 a` | *(PDF-ből pontosítandó)* | *(PDF-ből pontosítandó)* |
| `10 a` | *(PDF-ből pontosítandó)* | *(PDF-ből pontosítandó)* |
| `11 b` | *(PDF-ből pontosítandó)* | *(PDF-ből pontosítandó)* |
| **Összesen** | **100 pont** | |
