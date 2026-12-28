# ReziHub – Tanulási útmutató

## 1. lépés – PostgreSQL, Docker és EF Core alapok

### 1. `docker-compose.yml` – Miért Dockerben fut a PostgreSQL?
A repó gyökerében lévő `docker-compose.yml` egyetlen deklaratív fájlban írja le a fejlesztői adatbázist:
- **`image: postgres:17-alpine`**: könnyűsúlyú, hivatalos PostgreSQL 17 kép Alpine Linux alapokon. Bárki ugyanazt az adatbázis-verziót indítja el helyi telepítés nélkül.
- **`container_name: rezihub-db`**: olvasható név a `docker ps` / `docker logs` parancsokhoz.
- **`ports: "5432:5432"`**: a konténer belsejében futó 5432-es portot kivezeti a gépünk `localhost:5432` portjára, így az API innen éri el.
- **`environment`**: az első induláskor létrehozza a `rezihub` adatbázist, felhasználót és jelszót.
- **`volumes: postgres_data:/var/lib/postgresql/data`**: **named volume** – az adatok a konténer újraindítása vagy törlése (`docker compose down`) után is megmaradnak.

Indítás:
```powershell
docker compose up -d
```

### 2. Npgsql + EF Core – Hogyan kapcsolódik a .NET 10 API?
- Az **EF Core** (Entity Framework Core) a .NET ORM rétege: C# osztályokból (`Entities`) és LINQ lekérdezésekből generál SQL-t.
- Az **`Npgsql.EntityFrameworkCore.PostgreSQL`** a PostgreSQL provider, amely lefordítja az EF Core parancsokat PostgreSQL-specifikus SQL-re.
- A **`Microsoft.EntityFrameworkCore.Design`** csomag csak fejlesztéskor/migrációk generálásakor kell (`dotnet ef migrations add`).
- A **`Program.cs`** regisztrálja az `AppDbContext`-et a Dependency Injection (DI) konténerbe:
  ```csharp
  builder.Services.AddDbContext<AppDbContext>(options =>
      options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));
  ```
- A kapcsolat-karakterlánc az `appsettings.Development.json` fájlban van `"DefaultConnection"` kulcs alatt, hogy fejlesztői beállítás ne keveredjen éles konfigurációval.
- Nem használunk külön Repository réteget az EF Core fölé: maga a `DbContext` és a `DbSet<T>` már megvalósítja a Unit of Work és Repository mintát, felesleges absztrakció nélkül.

### 3. Fluent API (`OnModelCreating`)
Az entitások (`ExamSession`, `ExamResult`, `ResidencyOpening`, `SpotAllocation`, `ApiKey`) tiszta POCO osztályok maradnak. Minden adatbázis-szabályt az `AppDbContext.OnModelCreating` metódusában, **Fluent API**-val adunk meg:
- **`ExamSession.Year` unique index**: egy évhez csak egy vizsgaidőszak tartozhat.
- **`ApiKey.KeyHash` unique index**: ugyanaz a hashelt API kulcs nem szerepelhet kétszer (és gyors keresést ad hitelesítéskor).
- **Mezőhosszak és `IsRequired()`**: például `OpeningType` max 16 karakter (`"Loc"` vagy `"Post"`), `CountyCode` max 16, `KeyHash` max 128.
- **Kapcsolatok és törlési viselkedés (`DeleteBehavior`)**:
  - `ExamSession` -> `ExamResult` / `ResidencyOpening`: `Cascade` (ha törlünk egy vizsgaidőszakot, az eredményei és helyei is törlődnek).
  - `SpotAllocation` -> `ExamResult`: 1:1 kapcsolat (`Cascade`).
  - `SpotAllocation` -> `ResidencyOpening`: N:1 kapcsolat (`Restrict` – ne lehessen úgy törölni egy meghirdetett helyet, hogy már van hozzá kiosztott jelölt).

### 4. Miért kell kompozit index az `ExamResult(ExamSessionId, Position)` oszlopokra?
A **Keyset (cursor-alapú) lapozás** miatt:
- A hagyományos `OFFSET 5000 LIMIT 50` lassú, mert az adatbázisnak végig kell olvasnia és eldobnia az első 5000 sort (O(n)), ráadásul párhuzamos beszúrásnál csúszhatnak a lapok.
- Keyset lapozásnál az előző oldal utolsó pozícióját adjuk át:
  ```sql
  SELECT * FROM "ExamResults"
  WHERE "ExamSessionId" = @sessionId AND "Position" > @lastPosition
  ORDER BY "Position"
  LIMIT @pageSize;
  ```
- A `(ExamSessionId, Position)` kompozit B-tree index pont ebben a sorrendben tárolja a mutatókat, így a PostgreSQL közvetlenül a kurzorhoz ugrik (O(log n) keresés + csak `@pageSize` sor olvasása).
- Hasonlóan az `(ExamSessionId, CompetitionNumber)` index gyorsítja a vizsgázók versenyzői szám szerinti keresését egy adott éven belül.

### 5. Miért egyedi (unique) a `SpotAllocation.ExamResultId`?
Egy vizsgaeredményhez (egy jelölthöz) legfeljebb **egy** rezidens hely osztható ki. Ha ezt csak alkalmazáskódban ellenőriznénk (`if (alreadyAllocated) return 409;`), két egyidejű HTTP kérés (race condition) átcsúszhatna az ellenőrzésen és duplán foglalhatna. A PostgreSQL szintű `UNIQUE` index garantálja az adatintegritást minden körülmények között: a második beszúrást az adatbázis biztosan elutasítja.

### 6. Miért másolja a `.csproj` a CSV fájlokat a kimeneti mappába?
A `data/2023.csv`, `data/2024.csv`, `data/2025.csv` fájlok a repó gyökerében vannak, az API pedig a `bin/Debug/net10.0/` (vagy publish) mappából fut. Ha relatív útvonallal (`..\..\data\2025.csv`) hivatkoznánk rájuk, az eltörne publikálásnál, konténerben vagy tesztfuttatásnál.
A `.csproj`-ban a `<CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>` és `<Link>data\%(Filename)%(Extension)</Link>` gondoskodik róla, hogy:
- a fájlok mindig az alkalmazás saját `data/` mappájába kerüljenek (`AppContext.BaseDirectory/data`),
- csak akkor másolódjanak újra, ha valóban módosultak (gyorsabb build).

---

## Védési kérdések és jó válaszok

**1. Miért nem használtál Repository patternt az EF Core fölött?**
> Az EF Core `DbContext`-e már eleve Unit of Work, a `DbSet<T>` pedig Repository mintát valósít meg. Egy saját generic repository csak felesleges absztrakciós réteget és boilerplate kódot adna, miközben elrejtené az EF Core valódi képességeit (pl. projekció, `AsNoTracking`, PostgreSQL-specifikus operátorok).

**2. Miért jobb a Keyset lapozás és a `(ExamSessionId, Position)` kompozit index, mint az `OFFSET`?**
> `OFFSET` esetén az adatbázisnak minden kéréskor be kell járnia és el kell dobnia az előző sorokat, így a mély oldalak egyre lassabbak. Keyset lapozásnál az indexen közvetlenül a `Position > @lastPosition` pontra ugrunk az adott `ExamSessionId`-n belül, ezért a lekérdezés ideje nagy táblán is stabil és gyors marad.

**3. Miért fontos adatbázis-szinten `UNIQUE` indexet tenni a `SpotAllocation.ExamResultId` mezőre, ha a kódban is ellenőrizzük?**
> Az alkalmazásszintű ellenőrzés felhasználóbarát hibaüzenetre jó, de önmagában nem védi ki a párhuzamos kérésekből adódó race condition-t. A `UNIQUE` constraint az egyetlen atombiztos garancia arra, hogy egy jelölt soha ne kaphasson két rezidens helyet.

---

## 2. lépés – CQRS, saját Mediator minta és REST alapelvek

### 1. Miért választjuk szét az `ICommand<T>` és az `IQuery<T>` kéréseket? (CQRS)
A **CQRS** (*Command Query Responsibility Segregation*) alapelve, hogy az adatot **módosító** műveleteket (`Command`) és az adatot **csak olvasó** műveleteket (`Query`) külön kezeljük:
- **`IQuery<TResponse>`** (pl. `GetSessionsQuery`, `GetOpeningsQuery`): nincs mellékhatása, nem módosítja az adatbázist, bátran használhat `AsNoTracking()`-et és közvetlen DTO projekciót (`Select(...)`).
- **`ICommand<TResponse>`** (pl. `CreateSessionCommand`, `CreateOpeningCommand`): üzleti szabályokat ellenőriz, állapotot változtat, `SaveChangesAsync()`-et hív, és pontos eredmény-státuszt ad vissza (`Created`, `Invalid`, `Conflict`, `SessionNotFound`).
- Bár ugyanarra az `IRequest<TResponse>` alapra épülnek, a kód már az osztály nevéből és interfészéből egyértelművé teszi a szándékot, és később könnyű külön viselkedést (pl. naplózást vagy validációt) tenni rájuk.

### 2. Hogyan működik a saját `Mediator`? (Nincs varázslat!)
Harmadik féltől származó csomag (pl. MediatR) helyett egy ~50 soros, teljesen átlátható saját megoldást írtunk a `Common/Mediator/` mappában:
- **`MediatorExtensions.AddCustomMediator(...)`**: induláskor végigszkenneli az assembly osztályait, és minden nem absztrakt osztályt, amely megvalósítja az `IRequestHandler<TRequest, TResponse>` interfészt, `Scoped` élettartammal regisztrál a beépített .NET DI konténerbe (ugyanígy az `IMediator`-t is).
- **`Mediator.SendAsync(request, ct)`**:
  1. Futásidőben összerakja a keresett típust: `typeof(IRequestHandler<,>).MakeGenericType(request.GetType(), typeof(TResponse))`.
  2. Kikéri a megfelelő handlert a `IServiceProvider.GetRequiredService(...)` segítségével (így a handler konstruktorába automatikusan beinjektálódik az `AppDbContext`).
  3. Meghívja a handler `HandleAsync(request, ct)` metódusát, és visszaadja a `Task<TResponse>`-t.

### 3. Miért nem injektálnak a kontrollerek soha `AppDbContext`-et?
A kontrollerek kizárólag az `IMediator` interfészt ismerik:
- A kontroller **egyetlen felelőssége** a HTTP réteg: útvonal-/query-paraméterek fogadása, a kérés elküldése a mediátoron keresztül, majd az eredmény lefordítása HTTP státuszkódra.
- Minden adatbázis-hozzáférés, szűrés és validáció a Feature szelet (`Features/Sessions/`, `Features/Openings/`) handler osztályaiban él.
- Ezáltal a kontrollerek vékonyak, olvashatók, az üzleti logika pedig HTTP-független marad (tesztekből vagy más belépési pontról is könnyen hívható).

### 4. Miért fontos az `AsNoTracking()` az olvasó lekérdezéseknél?
Az EF Core alapértelmezetten **change tracking**-et tart fenn minden lekérdezett entitásról, hogy észlelje, ha módosítjuk őket a `SaveChangesAsync()` előtt. Csak olvasó lekérdezéseknél ez felesleges CPU- és memóriaterhelés:
- Az **`AsNoTracking()`** kikapcsolja a követési pillanatkép létrehozását, így a `GetSessionsQuery` és a `GetOpeningsQuery` gyorsabb és kevesebb memóriát foglal.
- DTO projekcióval (`.Select(s => new SessionDto(...))`) kombinálva eleve csak a szükséges oszlopok utaznak vissza a PostgreSQL-től.

### 5. REST HTTP státuszkódok a `Sessions` és `Openings` végpontokon
- **`200 OK`**: sikeres olvasás (`GET /api/sessions`, `GET /api/sessions/{id}`, `GET /api/sessions/{sessionId}/openings`).
- **`201 Created`**: sikeres erőforrás-létrehozás (`POST`); a `CreatedAtAction` beállítja a `Location` fejlécet is a létrehozott erőforrás (vagy lista) URL-jére.
- **`400 Bad Request`**: érvénytelen bemeneti adat (pl. `Year` kívül esik a `2000–2100` tartományon, üres `Domain`, `OpeningType` nem `"Loc"`/`"Post"`, `TotalSlots <= 0`).
- **`404 Not Found`**: a hivatkozott erőforrás nem létezik (nem létező `sessionId` lekérdezésnél vagy új `opening` létrehozásakor).
- **`409 Conflict`**: a kérés formailag helyes, de ütközik az aktuális állapottal (pl. már létezik vizsgaidőszak az adott `Year`-re).

---

## Védési kérdések és jó válaszok (2. lépés)

**1. Miért írtál saját Mediator-t MediatR helyett?**
> A minta lényege kevesebb mint 50 sor C# és a beépített DI konténer. Nincs szükség külső függőségre egy egyszerű `SendAsync` híváshoz, ráadásul pontosan el tudom magyarázni, hogyan találja meg és példányosítja a megfelelő handlert.

**2. Mi történik, ha egy kontrollerbe mégis beinjektálnánk az `AppDbContext`-et?**
> Összekeveredne a HTTP kezelés és az üzleti/adatbázis logika: a kontroller „kövérré” válna, nehezebb lenne tesztelni és karbantartani. A Vertical Slice + CQRS elv miatt minden adatbázis-művelet a saját handlerébe tartozik.

**3. Mi a különbség a `400 Bad Request`, `404 Not Found` és `409 Conflict` között?**
> A `400` hibás bemenetet jelez (pl. `TotalSlots <= 0`). A `404` azt jelenti, hogy a kért vagy szülő erőforrás nem létezik (pl. ismeretlen `sessionId`). A `409` érvényes kérés esetén jelzi, hogy az adatbázis aktuális állapota miatt ütközés történt (pl. duplikált vizsgaév).
