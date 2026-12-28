We are building **ReziHub** (.NET 10 Web API) across 8 separate chats. This is **Step 8 of 8 (FINAL)**.
First, read `docs/PROGRESS.md` to load the architecture rules, full feature list, ports, endpoints, F# module details, and test counts. Only read existing files you directly need to inspect/update (`docker-compose.yml`, `src/ReziHub.Api/ReziHub.Api.csproj`, `src/ReziHub.Api/Program.cs`).

### Step 8 Tasks (ONLY do these now)

1. **Multi-stage `Dockerfile` (repo root):**
   - Build stage: `mcr.microsoft.com/dotnet/sdk:10.0` (supports both C# and F#).
     - Set `WORKDIR /src`.
     - Copy project files first for Docker layer caching:
       - `src/ReziHub.Api/ReziHub.Api.csproj` -> `src/ReziHub.Api/`
       - `src/ReziHub.Analytics.FSharp/ReziHub.Analytics.FSharp.fsproj` -> `src/ReziHub.Analytics.FSharp/`
     - Run `dotnet restore src/ReziHub.Api/ReziHub.Api.csproj`.
     - Copy `src/ReziHub.Api/`, `src/ReziHub.Analytics.FSharp/`, and **`data/`** (required so the `.csproj` rule `..\..\data\*.csv` copies CSVs into publish output `data/`).
     - Run `dotnet publish src/ReziHub.Api/ReziHub.Api.csproj -c Release -o /app/publish /p:UseAppHost=false`.
   - Runtime stage: `mcr.microsoft.com/dotnet/aspnet:10.0`.
     - Set `WORKDIR /app`.
     - Copy `--from=build /app/publish .`.
     - Expose port `8080`, set `ENV ASPNETCORE_HTTP_PORTS=8080`.
     - Run as non-root (`USER $APP_UID`).
     - `ENTRYPOINT ["dotnet", "ReziHub.Api.dll"]`.

2. **`.dockerignore` (repo root):**
   - Ignore `bin/`, `obj/`, `.vs/`, `.vscode/`, `.git/`, `.gitignore`, `docs/`, `tests/`, `*.pdf`, `*.user`, `README.md`, `Dockerfile*`, `docker-compose*.yml`.
   - Do **NOT** ignore `data/` or `data/*.csv`.

3. **Update `docker-compose.yml` (full stack: DB + API):**
   - Keep `db` service (`postgres:17-alpine`, container `rezihub-db`, host mapping `"5433:5432"` to avoid local Windows PostgreSQL 13 on `5432`, named volume).
   - Add a `healthcheck` on `db` (`["CMD-SHELL", "pg_isready -U rezihub -d rezihub"]`, sensible interval/retries/timeout).
   - Add `api` service:
     - `build: .`, container `rezihub-api`.
     - `ports: ["8080:8080"]`.
     - `depends_on: db: condition: service_healthy`.
     - `environment:`
       - `ASPNETCORE_ENVIRONMENT=Development` (so Scalar UI, OpenAPI, and local dev API key seeding work out of the box for demo).
       - `ConnectionStrings__DefaultConnection=Host=db;Port=5432;Database=rezihub;Username=rezihub;Password=rezihub_dev_password` *(note: internal Docker network port is `5432`, NOT host port `5433`!)*.
   - Keep `appsettings.Development.json` untouched on `Port=5433;` for running `dotnet run` directly on the host.

4. **Final `README.md` (repo root, written in Hungarian with English code/commands/paths):**
   Include ONLY accurate details verified against `docs/PROGRESS.md` and actual files:
   - Rövid bemutató: mi az a **ReziHub** (romániai rezidensvizsga 2023–2025 eredmények, szakirány-helyek, F# elemzés, repartiție foglalás).
   - Architektúra és projektstruktúra (ASCII fa + rövid összefoglaló: Vertical Slice, saját CQRS/Mediator, F# modul, EF Core + PostgreSQL).
   - Gyors indítási útmutató 3 opcióval:
     1. **Teljes stack Dockerrel** (`docker compose up --build -d`, API: `http://localhost:8080`, Scalar UI: exact path from `docs/PROGRESS.md`, OpenAPI: `/openapi/v1.json`).
     2. **Csak PostgreSQL Dockerben + helyi API** (`docker compose up -d db`, `dotnet run --project src/ReziHub.Api`, megjegyzés az `5433`-as host portról).
     3. **Tesztek futtatása** (`dotnet test` — Docker nélkül is lefut SQLite in-memory-val).
   - Használt CSV formátum (`data/2023.csv`, `2024.csv`, `2025.csv`) és a fejlesztői API-kulcs használata (`X-Api-Key: rezihub-dev-key-2026` — csak lokális fejlesztéshez, DB-ben SHA-256 hash-elve).
   - Végpontok áttekintő táblázata (metódus, útvonal, publikus vs `X-Api-Key`, státuszkódok, rövid szerep) — pontosan a valós kontrollerek alapján.
   - **100 pontos értékelési táblázat** (mind a 14 kiválasztott elem: `1.7 a`, `1.7 b`, `2.1 a`, `2.2 a`, `2.2 b`, `3.1 g`, `5.1 b`, `5.2 d`, `9 i`, `7 a`, `7 b`, `6.3 a`, `10 a`, `11 b`, pontos fájllal/osztálynévvel ahol megvalósult, összesen `100` pont).

5. **Update Markdown docs (`docs/`):**
   - **`docs/PROGRESS.md`** (English, concise): mark Step 8 done (8/8 complete), update folder tree (`Dockerfile`, `.dockerignore`, `README.md`), document Docker Compose networking (`db:5432` internal vs `localhost:5433` host) and `api` port `8080`.
   - **`docs/LEARNING_GUIDE.md`** (Hungarian, append final section):
     - **"8. lépés – Multi-stage Dockerfile, Docker Compose és védelem előtti összefoglaló"** explaining:
       - Miért használunk multi-stage buildet (SDK image csak fordításhoz, karcsú ASP.NET runtime image futtatáshoz, kisebb méret és biztonságosabb konténer).
       - Miért fontos a `.dockerignore`, a nem-root `USER $APP_UID`, a `healthcheck`, és miért `db:5432` a belső Docker connection string a host `localhost:5433` helyett.
       - 3 rövid "Védési kérdés + jó válasz" tipp a Docker konténerizálásról.
       - Rövid **"Védési gyorspuska (100p)"**: 1-1 mondatos kulcsgondolat mind a 14 pontozott elemhez.

6. **Verify:**
   - Run `dotnet build` and `dotnet test` (confirm 0 errors, 0 warnings, all tests passing).
   - If Docker daemon is available, run `docker build -t rezihub-api .` (or `docker compose config`) to validate the Dockerfile and Compose syntax; if the daemon is stopped, do NOT fail—just report the exact command for me to run once Docker Desktop is open.