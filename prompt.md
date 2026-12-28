We are building **ReziHub** (.NET 10 Web API) across 8 separate chats. This is **Step 6 of 8**.
First, read `docs/PROGRESS.md` to load the architecture rules and current state. Only read existing source files that you directly need to modify or reference.

### Step 6 Tasks (ONLY do these now)

1. **Package & XML Docs (`src/ReziHub.Api/ReziHub.Api.csproj`):**
   - Install `Scalar.AspNetCore` (latest .NET 10 compatible version).
   - Enable `<GenerateDocumentationFile>true</GenerateDocumentationFile>` and add `<NoWarn>$(NoWarn);1591</NoWarn>` so missing XML comments on internal types do not produce build warnings.

2. **OpenAPI Metadata & `X-Api-Key` Security Scheme (`src/ReziHub.Api/Infrastructure/OpenApi/`):**
   - Create a small, clean transformer setup (e.g. `ApiKeySecurityTransformer.cs` implementing `IDocumentTransformer` and/or `IOperationTransformer`):
     - Set document info: `Title = "ReziHub API"`, `Version = "v1"`, brief description covering Romanian residency exam results (2023–2025), keyset pagination, F# analytics, and repartiție allocations.
     - Define an API Key security scheme named `"ApiKey"` (`SecuritySchemeType.ApiKey`, header location, `Name = "X-Api-Key"`, description noting SHA-256 hashed key authentication).
     - Attach the `"ApiKey"` security requirement **ONLY to endpoints decorated with `[Authorize]`** (leave public `GET` endpoints without a lock icon).
   - Match the exact `Microsoft.OpenApi` namespace and types shipped with the installed .NET 10 `Microsoft.AspNetCore.OpenApi` package (e.g. v2 reference types if applicable) so there are zero compile errors or obsolete warnings.
   - Register it in `Program.cs` inside `builder.Services.AddOpenApi(options => ...)`.

3. **Status Codes, Tags & XML Summaries on All Controllers:**
   - Review all 5 controllers (`SessionsController`, `OpeningsController`, `ResultsController`, `StatisticsController`, `AllocationsController`).
   - Add concise English XML `/// <summary>` (and `<param>` where helpful) comments to every action method and key request/response DTOs.
   - Add explicit `[ProducesResponseType]` attributes on **every action** matching the exact response types and status codes returned (`200`, `201`, `204`, `400`, `401`, `404`, `409`). All `[Authorize]` actions MUST document `401 Unauthorized`.
   - Use clean `[Tags("...")]` per feature so endpoints group neatly in Scalar UI (`Sessions`, `Openings`, `Results`, `Statistics`, `Allocations`).
   - Confirm `ResultsController.ImportResults` (`IFormFile`) exposes `multipart/form-data` properly in the OpenAPI schema without errors (add `[Consumes("multipart/form-data")]` if needed).
   - Keep controllers strictly thin (using `IMediator` only — do NOT touch business logic or inject `AppDbContext`).

4. **Scalar UI (`src/ReziHub.Api/Program.cs`):**
   - Inside `if (app.Environment.IsDevelopment())`, keep `app.MapOpenApi();` and add `app.MapScalarApiReference(...)` configured with title `"ReziHub API"` and preferred security scheme `"ApiKey"` (matching the exact API of the installed `Scalar.AspNetCore` version).
   - Ensure OpenAPI/Scalar routes remain accessible without API key auth.

5. **Update Markdown docs (`docs/`):**
   - **`docs/PROGRESS.md`** (English, concise): mark Step 6 done, update folder tree, note installed `Scalar.AspNetCore` version, XML docs setup, OpenAPI JSON route (`/openapi/v1.json`) and Scalar UI route, confirm all controller actions document response codes and `X-Api-Key` security, and set next step to **Step 7: 10+ automated xUnit tests**.
   - **`docs/LEARNING_GUIDE.md`** (Hungarian, append new section): add **"6. lépés – OpenAPI dokumentáció, XML kommentek és Scalar UI"** explaining:
     - Mi az OpenAPI specifikáció (`/openapi/v1.json`) és miért alapvető egy modern REST API-nál.
     - Mire jók a `[ProducesResponseType]` attribútumok és a `GenerateDocumentationFile` XML kommentek.
     - Hogyan működik az OpenAPI `DocumentTransformer` / `OperationTransformer`, és miért csak a `[Authorize]` végpontokra kerül rá az `X-Api-Key` lakat.
     - Mi a Scalar UI, és miért használjuk a beépített .NET 10 OpenAPI csomaggal a régi Swashbuckle helyett.
     - 3 rövid "Védési kérdés + jó válasz" tipp.

6. **Verify:**
   - Run `dotnet build` and ensure 0 errors and 0 warnings across both C# and F# projects.