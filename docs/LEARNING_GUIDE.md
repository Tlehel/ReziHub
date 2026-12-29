# ReziHub – Tanulási útmutató

## 1. lépés – PostgreSQL, Docker és EF Core alapok

### 1. `docker-compose.yml` – Miért Dockerben fut a PostgreSQL?
A repó gyökerében lévő `docker-compose.yml` egyetlen deklaratív fájlban írja le a fejlesztői adatbázist:
- **`image: postgres:17-alpine`**: könnyűsúlyú, hivatalos PostgreSQL 17 kép Alpine Linux alapokon. Bárki ugyanazt az adatbázis-verziót indítja el helyi telepítés nélkül.
- **`container_name: rezihub-db`**: olvasható név a `docker ps` / `docker logs` parancsokhoz.
- **`ports: "5434:5432"`**: a konténer belsejében futó 5432-es portot kivezeti a gépünk `localhost:5434` portjára (elkerülve az ütközést egy esetleges helyi PostgreSQL `5432` példánnyal), így a hostról futtatott API innen éri el.
- **`environment`**: az első induláskor létrehozza a `rezihub` adatbázist, felhasználót és jelszót.
- **`volumes: postgres_data:/var/lib/postgresql/data`**: **named volume** – az adatok a konténer újraindítása vagy törlése (`docker compose down`) után is megmaradnak.

Indítás (csak adatbázis / teljes stack):
```powershell
docker compose up -d db
# vagy teljes stack (PostgreSQL + API):
docker compose up --build -d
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


---

## 3. lépés – CSV importálás és Keyset Pagination (kurzoros lapozás)

### 1. Miért lassul le az `OFFSET` / `Skip()` lapozás nagy táblákon?
A hagyományos oldalszámozásnál (`OFFSET 5000 LIMIT 50` vagy EF Core `.Skip(5000).Take(50)`) a PostgreSQL-nek minden egyes kérésnél **végig kell olvasnia és el kell dobnia** az első 5000 sort, csak utána adhatja vissza a következő 50-et:
- Minél mélyebb oldalra lapozunk, annál több felesleges munkát végez az adatbázis (**O(n)**).
- Ha közben új sorok érkeznek vagy törlődnek, az `OFFSET` elcsúszik, így sorok kimaradhatnak vagy duplán jelenhetnek meg.

A **Keyset (kurzoros) lapozás** ehelyett az előző oldal utolsó elemének pozícióját adja át (`afterPosition`):
```sql
SELECT ...
FROM "ExamResults"
WHERE "ExamSessionId" = @sessionId
  AND "Position" > @afterPosition
ORDER BY "Position"
LIMIT @pageSizePlusOne;
```
Ez közvetlenül kihasználja az 1. lépésben létrehozott **`(ExamSessionId, Position)` kompozit B-tree indexet**: az adatbázis egyetlen indexkereséssel (**O(log n)**) rögtön a `@afterPosition` utáni első sorra ugrik, és csak `@pageSize + 1` sort olvas be.

### 2. Miért kérünk le `pageSize + 1` sort `COUNT(*)` helyett?
A lapozott válaszban (`KeysetPageResponse<T>`) jelezni kell, hogy van-e következő oldal (`HasMore`) és mi a következő kurzor (`NextAfterPosition`). Ha ezt külön `SELECT COUNT(*) ...` lekérdezéssel számolnánk ki, minden lapozás **két** adatbázis-lekérdezést jelentene, és nagy/szűrt táblán a `COUNT(*)` kifejezetten drága.

A `pageSize + 1` trükk sokkal olcsóbb:
- Ha a lekérdezés legfeljebb `pageSize` sort ad vissza → biztosan az utolsó oldalon vagyunk (`HasMore = false`, `NextAfterPosition = null`).
- Ha `pageSize + 1` sor jön vissza → tudjuk, hogy van még adat (`HasMore = true`), eldobjuk az extra utolsó sort, és `NextAfterPosition = items[^1].Position`.

### 3. Miért fontos a `CultureInfo.InvariantCulture` a CSV beolvasásnál?
A `data/2023.csv`–`2025.csv` fájlokban a `Scor_Ponderat` oszlop **tizedespontot** használ (pl. `699.850281`). Ha `double.TryParse(...)` híváskor nem adunk meg kultúrát, az aktuális gép/OS nyelvi beállítása (`CurrentCulture`) érvényesül:
- Magyar vagy román területi beállításnál a tizedeselválasztó a **vessző**, ezért a `"699.850281"` értelmezése hibára futna vagy rossz számot adna!
- A **`CultureInfo.InvariantCulture`** biztosítja, hogy a parser minden gépen, Docker konténerben és szerveren azonosan, tizedesponttal értelmezze a számokat.

### 4. Miért kapcsoljuk ki az `AutoDetectChangesEnabled`-et tömeges beszúrásnál?
A 3 évnyi CSV összesen közel **19 000 sor** (`5733` + `6243` + `6956`). Alapértelmezés szerint az EF Core `AddRange(...)` hívása minden egyes entitás hozzáadásakor lefuttatja a `DetectChanges()` műveletet a `ChangeTracker`-ben már lévő összes entitáson — ez nagy kötegnél négyzetesen (**O(n²)**) belassulhat.
- **`db.ChangeTracker.AutoDetectChangesEnabled = false`** egy `try/finally` blokkban kikapcsolja ezt a felesleges ellenőrzést, így a tömeges `INSERT` nagyságrendekkel gyorsabb.
- **`2000` soros batch-ekben** hívjuk a `SaveChangesAsync`-et, és minden batch után **`db.ChangeTracker.Clear()`**-t futtatunk, hogy a memória- és CPU-használat alacsony maradjon.
- A `finally` ág garantálja, hogy kivétel esetén is visszaálljon az eredeti beállítás.

### 5. Idempotencia és biztonságos CSV feldolgozás
- A `CsvResultParser` egy nulla külső függőségű, saját segédosztály: kezeli az idézőjelek közti vesszőket (pl. a `2023.csv` két sorában a jelölt neve tartalmaz vesszőt: `"BALOGH DE MANKO-BÜK C.P.F.M. AXEL, PAUL, LOUIS"`), levágja a felesleges szóközöket és idézőjeleket, beállítja az `IsAnonymous` flaget (`"cerere anonimat"`), a `source_file` oszlopot pedig figyelmen kívül hagyja.
- A `DbSeeder` csak akkor importálja az adott év CSV-jét, ha a fájl létezik ÉS még nincs egyetlen `ExamResult` sor sem ahhoz a `session.Id`-hez (így többszöri újraindítás sem duplikál).
- A `POST /api/sessions/{sessionId}/results/import` végpont ellenőriz minden `CompetitionNumber`-t a már létezők (és a fájlon belüli korábbi sorok) ellen, a duplikátumokat biztonságosan átugorja, és visszaadja az `ImportedCount` / `SkippedCount` értékeket.

---

## Védési kérdések és jó válaszok (3. lépés)

**1. Miért jobb a Keyset pagination a hagyományos `OFFSET` / `Skip()` lapozásnál?**
> Az `OFFSET` minden kéréskor beolvassa és eldobja az előző sorokat, így a mély oldalak lineárisan lassulnak, és adatváltozásnál csúszhatnak. A Keyset pagination a `WHERE Position > @afterPosition ORDER BY Position LIMIT N+1` lekérdezéssel közvetlenül a `(ExamSessionId, Position)` kompozit indexre támaszkodik, így nagy táblán is stabilan gyors (O(log n)).

**2. Miért `pageSize + 1` sort kérsz le a `HasMore` kiszámításához külön `COUNT(*)` helyett?**
> A `COUNT(*)` egy külön, gyakran költséges lekérdezést indítana minden lapozásnál. A `pageSize + 1` trükkel egyetlen SQL hívásból kiderül, van-e még következő oldal: ha `pageSize + 1` sor érkezik, eldobjuk az utolsót és `HasMore = true`.

**3. Mi történik, ha nem állítod át a `CultureInfo.InvariantCulture`-t vagy nem kapcsolod ki az `AutoDetectChangesEnabled`-et?**
> `InvariantCulture` nélkül magyar/román rendszerbeállításon a tizedespontos `Scor_Ponderat` értékek hibásan vagy sikertelenül parse-olódnának. `AutoDetectChangesEnabled = false` és batch-elés nélkül pedig az EF Core minden beszúrt sornál újra átvizsgálná a követett entitásokat, ami ~19 000 sornál jelentősen lelassítaná az indulási importot.


---

## 4. lépés – F# funkcionális modul és Output Caching

### 1. Discriminated Union (`ScoreBand`) és kimerítő Pattern Matching
Az F# egyik legnagyobb erőssége a **Discriminated Union** (diszkriminált unió):
```fsharp
type ScoreBand =
    | Top10Percent
    | Passed
    | Failed
```
Ez pontosan azt fejezi ki a típusrendszerben, hogy egy vizsgázó eredménye **csak és kizárólag** ezen három kategória valamelyike lehet — nincs „varázsszöveg” (`"top10"` vs `"Top10Percent"`) és nincs érvénytelen állapot.
A **`match ... with`** (pattern matching) használatakor (pl. `BandToString` vagy `EvaluateChances` feltételes őrökkel/`when`):
- a fordító ellenőrzi, hogy minden esetet lekezeltünk-e (exhaustiveness check),
- olvashatóan, beágyazott `if/else` láncok nélkül írható le a besorolási logika:
  - küszöb alatt → `"Ineligible"`,
  - `RemainingSlots <= 0` → `"Full"`,
  - percentilis `>= 75.0` → `"High"`,
  - percentilis `>= 50.0` → `"Borderline"`,
  - különben → `"Low"`.

### 2. Record típusok és tiszta (pure) függvények
A **`ResultSample`**, **`OpeningSample`**, **`CountySummary`**, **`SessionStatistics`** és **`ChanceAssessment`** **Record** típusok:
- alapértelmezés szerint **immutable** (megváltoztathatatlan) adatszerkezetek,
- szerkezeti egyenlőséget adnak, és C#-ból sima, csak olvasható tulajdonságokkal rendelkező osztályokként látszanak (a `System.Text.Json` gond nélkül JSON-ra szerializálja őket).
- A **`ScoringEngine`** osztály minden metódusa **tiszta függvény**: nincs adatbázis-hozzáférés, nincs mellékhatás, ugyanarra a bemenetre mindig ugyanazt a kimenetet adja — ezért nagyon könnyű megérteni és egységtesztelni.

### 3. Magasabb rendű függvények (`Seq.groupBy`, `Array.filter`, `Array.averageBy`, `Array.sortByDescending`)
Ciklusok (`for`/`foreach`) és ideiglenes számláló változók helyett **adatfolyam-pipeline**-t építünk a `|>` operátorral:
- `samples |> Seq.groupBy (fun s -> s.CountyCode)` → megyénként csoportosítja a vizsgaeredményeket,
- `Array.filter (fun s -> float s.SimpleScore >= threshold)` → kiszűri az átmenő jelölteket,
- `Array.averageBy (fun s -> float s.SimpleScore)` → kiszámolja a csoport átlagát,
- `Array.sortByDescending (fun c -> c.AverageSimpleScore)` → csökkenő sorrendbe rendezi a megyéket átlagos pontszám szerint.

### 4. Miért használunk `array`-t és `seq`-et a C#–F# átjárhatóságért?
Az F# saját `list` (`FSharpList<T>`) típusa nem természetes a C#-ból nézve, ezért a nyilvános `ScoringEngine` API határán:
- **`array` (`T[]`)** és primitívek (`int`, `float`, `string`) szerepelnek bemenetként és visszatérési értékként (pl. `ResultSample[]`, `CountySummary[]`, `ChanceAssessment[]`),
- belső átalakításokhoz pedig `seq` (`IEnumerable<T>`) műveleteket (`Seq.groupBy`, `Seq.map`) használunk, majd `Seq.toArray`-jel térünk vissza.
Így a C# handlerek közvetlenül `.ToArrayAsync(ct)`-tal tudják átadni a projekciót, minden extra konverziós réteg nélkül.

### 5. A 60%-os átmenő küszöb (valós román rezidensvizsga szabály)
A `PassingThreshold(maxScore)` metódus `maxScore * 0.6`-ot számol (pl. `944` max pontnál **`566.4`**). Erre támaszkodik:
- az össz- és megyei átmenési arány (`PassRatePercent`),
- a jelölt részletes találatában (`GET .../results/{competitionNumber}`) a `Passed` és `ScoreBand` mező,
- a felvételi esélybecslésben (`GET .../chances`) az `"Ineligible"` besorolás.

### 6. Szerveroldali Output Caching és tag-alapú invalidálás (`EvictByTagAsync`)
A `GET /api/sessions/{sessionId}/statistics` végpont minden hívásnál több ezer soron számol statisztikát, miközben az adatok ritkán változnak (jellemzően csak CSV importkor):
- A `Program.cs`-ben regisztráljuk az **`AddOutputCache`** szolgáltatást egy `"StatisticsPolicy"` nevű szabályzattal (**10 perc** lejárat, **`"statistics"`** tag).
- A **`app.UseOutputCache();`** middleware a `app.MapControllers();` elé kerül, hogy még a kontroller futása előtt kiszolgálhassa a cache-elt választ.
- A **`[OutputCache(PolicyName = "StatisticsPolicy")]`** attribútum aktiválja a cache-elést a statisztika végponton (ASP.NET Core automatikusan a `sessionId` útvonalparaméter szerint is elkülöníti a bejegyzéseket).
- Amikor a `POST /api/sessions/{sessionId}/results/import` valóban új sorokat importál (`ImportedCount > 0`), a `ResultsController` az injektált **`IOutputCacheStore`** segítségével meghívja az **`await cacheStore.EvictByTagAsync("statistics", ct);`** metódust, így az elavult statisztikák azonnal törlődnek a cache-ből.

---

## Védési kérdések és jó válaszok (4. lépés)

**1. Miért érdemes F# modult használni a számításokhoz egy C# Web API mellett?**
> A két nyelv ugyanazon a .NET futtatókörnyezeten él, így a projekt-hivatkozás közvetlen és nulla futási költségű. Az F# immutable Record típusai, a Discriminated Union (`ScoreBand`), a kimerítő pattern matching és a magasabb rendű függvények (`Seq.groupBy`, `Array.averageBy`) nagyon tömörré, mellékhatásmentessé és hibabiztossá teszik az analitikai logikát.

**2. Miért `array`-t (`T[]`) használtál az F# modul nyilvános metódusaiban F# `list` helyett?**
> A `T[]` és a primitív típusok a .NET közös nyelvén (CLR) természetesen illeszkednek a C#-hoz: az EF Core `.ToArrayAsync()` eredményét közvetlenül át tudjuk adni a `ScoringEngine`-nek, a `System.Text.Json` pedig külön konverter nélkül JSON tömbként szerializálja a visszatérő értékeket.

**3. Hogyan akadályozod meg, hogy az Output Cache elavult statisztikát adjon vissza új eredmények importálása után?**
> A `"StatisticsPolicy"` minden cache-elt statisztika választ a `"statistics"` tag-gel lát el (10 perces lejárat mellett). Amint a `ResultsController` sikeresen importál legalább egy új sort (`ImportedCount > 0`), meghívja az `IOutputCacheStore.EvictByTagAsync("statistics", ct)` metódust, amely azonnal érvényteleníti a régi bejegyzéseket.


---

## 5. lépés – API-kulcs autentikáció (SHA-256) és Repartiție foglalási tranzakciók

### 1. Miért tárolunk SHA-256 hash-t a sima API-kulcs helyett, és mire jó a `FixedTimeEquals`?
Az `ApiKeys` táblában **soha** nem mentjük el a nyers API-kulcsot (pl. `rezihub-dev-key-2026`), csak annak **`ApiKeyHasher.Hash(...)`** által számított kisbetűs hexadecimális **SHA-256 hash-ét**:
- A SHA-256 egyirányú kriptográfiai hash függvény: ha az adatbázis tartalma véletlenül kiszivárog (pl. backup, SQL dump), a támadó nem tudja visszafejteni az eredeti kulcsot és nem tud vele hitelesíteni.
- Bejövő kéréskor a `X-Api-Key` fejléc értékét újra hash-eljük, és a hash-t keressük meg a `KeyHash` unique indexen.
- A **`CryptographicOperations.FixedTimeEquals(...)`** konstans idejű bájtonkénti összehasonlítást végez: a hagyományos `==` hamarabb visszatér az első eltérő karakternél, ami elméletben időzítéses támadással (*timing attack*) kihasználható lenne. A `FixedTimeEquals` minden karaktert végignéz, függetlenül attól, hol van az eltérés.

### 2. Egyedi `AuthenticationHandler`, `401` vs `403`, és a middleware sorrend
Az **`ApiKeyAuthenticationHandler`** az ASP.NET Core `AuthenticationHandler<AuthenticationSchemeOptions>` osztályból örököl (`"ApiKey"` séma, `"X-Api-Key"` fejléc):
- Hiányzó vagy üres fejléc → **`AuthenticateResult.NoResult()`** (a kérés anonim marad; a publikus `GET` végpontok így zavartalanul működnek, a `[Authorize]` végpontoknál pedig a rendszer `401 Unauthorized`-dal elutasítja).
- Hibás vagy inaktív kulcs → **`AuthenticateResult.Fail(...)`** (`401 Unauthorized`).
- Érvényes kulcs → **`AuthenticateResult.Success(ticket)`** egy `ClaimsPrincipal`-lal (`ClaimTypes.Name = OwnerName`, `api_key_id`).

A **`401 Unauthorized`** vs **`403 Forbidden`** különbség:
- **`401 Unauthorized`:** nincs érvényes hitelesítés (nem tudjuk, ki a hívó — hiányzó, hibás vagy inaktív API-kulcs).
- **`403 Forbidden`:** a hívó hitelesített (tudjuk, ki ő), de nincs jogosultsága az adott erőforráshoz/művelethez.

A `Program.cs`-ben az **`app.UseAuthentication();`** hívásnak kötelezően meg kell előznie az **`app.UseAuthorization();`** hívást: először azonosítani kell a kérést (felépíteni a `HttpContext.User`-t), csak utána dönthet az autorizáció a `[Authorize]` attribútumokról.

### 3. Tranzakció + unique index + feltételes csökkentés a dupla foglalás ellen
A **repartiție** (helyfoglalás, `POST /api/allocations`) klasszikus versenyhelyzeti (*race condition*) probléma: két párhuzamos kérés ugyanazt a jelöltet vagy ugyanazt az utolsó szabad helyet próbálhatja lefoglalni. Háromszintű védelmet használunk:
1. **Adatbázis tranzakció (`BeginTransactionAsync`):** a helyszám csökkentése és a `SpotAllocation` sor beszúrása együtt sikerül (`CommitAsync`) vagy együtt vonódik vissza (`RollbackAsync`).
2. **Atomi, feltételes `RemainingSlots` csökkentés (`ExecuteUpdateAsync`):** a `WHERE Id = @id AND RemainingSlots > 0` frissítést maga a PostgreSQL hajtja végre egyetlen atomi SQL utasításként. Ha `0` sor módosult, már elfogyott a hely → rollback + **`409 Conflict`**.
3. **Unique index a `ExamResultId` oszlopon (`AppDbContext`):** még ha két kérés egyszerre jut is túl az előzetes `AnyAsync` ellenőrzésen, a PostgreSQL unique constraint hibát dob (**SQL state `23505`**). A handler elkapja a `DbUpdateException`-t (`PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }`), visszagörgeti a tranzakciót (így a `RemainingSlots` is visszaugrik!), és **`409 Conflict`** választ ad.

Törléskor (`DELETE /api/allocations/{id}`) szintén tranzakcióban töröljük a foglalást, majd a `RemainingSlots < TotalSlots` feltétellel növeljük vissza a szabad helyek számát, így sosem lépheti túl a `TotalSlots` értéket. Emellett a foglalás előtt az F# `ScoringEngine.PassingThreshold(session.MaxScore)` ellenőrzi a **60%-os román átmenő küszöböt** (`400 Bad Request`, ha alatta van).

---

## Védési kérdések és jó válaszok (5. lépés)

**1. Miért nem tároljuk sima szövegként az API-kulcsokat az adatbázisban, és miért használunk `FixedTimeEquals`-t?**
> Egyirányú SHA-256 hash tárolásával egy adatbázis-szivárgás esetén sem válnak ismertté a használható kulcsok. A `CryptographicOperations.FixedTimeEquals` konstans időben hasonlítja össze a hash-eket, így véd az időzítéses (*timing*) támadások ellen.

**2. Miért kell az `app.UseAuthentication()` hívásnak az `app.UseAuthorization()` előtt lennie, és miért ad vissza a hiányzó kulcs `NoResult()`-ot?**
> Az `UseAuthentication` állítja elő a `HttpContext.User` identitást, amire az `UseAuthorization` támaszkodik a `[Authorize]` ellenőrzéseknél; fordított sorrendben minden védett végpont elutasítaná az érvényes kulcsot is. A `NoResult()` azért kell, mert a publikus `GET` végpontokat fejléc nélkül is engedjük futni, míg a védett írási végpontokon az autorizáció `401 Unauthorized`-dal elutasítja az anonim kérést.

**3. Hogyan akadályozod meg, hogy párhuzamos kérések negatívba vigyék a `RemainingSlots`-ot vagy kétszer foglaljanak ugyanannak a jelöltnek?**
> Egy adatbázis tranzakción belül atomi `ExecuteUpdateAsync`-ot futtatunk `RemainingSlots > 0` feltétellel (ha `0` sor módosult → `409 Conflict`), a `SpotAllocations.ExamResultId` oszlopon pedig unique index van: ütközéskor a PostgreSQL `23505` hibát dob, amit elkapunk, visszagörgetjük a tranzakciót (a `RemainingSlots` csökkentéssel együtt), és `409 Conflict`-tal térünk vissza.


---

## 6. lépés – OpenAPI dokumentáció, XML kommentek és Scalar UI

### 1. Mi az OpenAPI specifikáció (`/openapi/v1.json`) és miért alapvető egy modern REST API-nál?
Az **OpenAPI** egy szabványos, géppel is olvasható JSON (vagy YAML) szerződés, amely pontosan leírja az API összes végpontját, HTTP metódusát, paraméterét, kérés-/válasz-sémáját, státuszkódjait és hitelesítési követelményeit.
- A .NET 10 beépített `Microsoft.AspNetCore.OpenApi` csomagja (`app.MapOpenApi()`) automatikusan generálja ezt a dokumentumot a **`/openapi/v1.json`** útvonalon.
- Erre épülhetnek az interaktív tesztelő felületek (pl. Scalar UI), automatikus kliensgenerálók (TypeScript/C# SDK-k), API gateway-ek és dokumentációs oldalak — mindig szinkronban a valódi kóddal.

### 2. Mire jók a `[ProducesResponseType]` attribútumok és a `GenerateDocumentationFile` XML kommentek?
- A **`<GenerateDocumentationFile>true</GenerateDocumentationFile>`** beállítás a fordítóval kigyűjteti a `/// <summary>` és `<param>` kommenteket egy XML fájlba, amelyet a .NET 10 OpenAPI forrásgenerátora automatikusan beemel a leírásokba. A **`<NoWarn>$(NoWarn);1591</NoWarn>`** azért kell, hogy a belső/mellékes típusok hiányzó kommentjei ne okozzanak felesleges build warningokat.
- A **`[ProducesResponseType]`** attribútumok explicit módon rögzítik, hogy egy végpont milyen HTTP státuszkódokat (`200`, `201`, `204`, `400`, `401`, `404`, `409`) és milyen válaszmodelleket adhat vissza. Ezek nélkül a dokumentáció nem látná a hibaágakat (pl. `404 NotFound`, `409 Conflict` vagy `401 Unauthorized`).
- A **`[Tags("...")]`** attribútummal feature-önként csoportosítjuk a végpontokat (`Sessions`, `Openings`, `Results`, `Statistics`, `Allocations`), a **`[Consumes("multipart/form-data")]`** pedig a CSV fájlfeltöltést jelzi helyesen a sémában.

### 3. Hogyan működik a `DocumentTransformer` / `OperationTransformer` és az `X-Api-Key` lakat?
Az **`ApiKeySecurityTransformer`** két .NET 10 OpenAPI interfészt valósít meg:
- **`IOpenApiDocumentTransformer`:** globálisan módosítja az `OpenApiDocument`-et — beállítja az API címét (`ReziHub API`), verzióját (`v1`), leírását, valamint regisztrálja a `"ApiKey"` nevű biztonsági sémát a `components.securitySchemes` részben (`SecuritySchemeType.ApiKey`, `ParameterLocation.Header`, `Name = "X-Api-Key"`).
- **`IOpenApiOperationTransformer`:** minden egyes végponton külön lefut. Megnézi a végpont metaadatait (`EndpointMetadata`): csak akkor csatolja az `OpenApiSecuritySchemeReference("ApiKey", context.Document)` követelményt az adott művelethez, ha van rajta **`[Authorize]`** (`IAuthorizeData`) és nincs **`[AllowAnonymous]`**. Így a Scalar UI-ban **kizárólag a védett írási végpontok** (`POST`, `DELETE`) kapnak lakat ikont, a publikus `GET` lekérdezések nem.

### 4. Mi a Scalar UI, és miért használjuk a régi Swashbuckle helyett?
A **Scalar** (`Scalar.AspNetCore`) egy modern, gyors és letisztult interaktív API-dokumentációs és kipróbálási felület, amely közvetlenül a .NET 10 beépített `/openapi/v1.json` dokumentumát olvassa be (elérhető fejlesztői módban a `/scalar` útvonalon, a `"ReziHub API"` címmel és előre kiválasztott `"ApiKey"` sémával).
- A korábbi **.NET** verziókban a **Swashbuckle** (Swagger UI) volt az alapértelmezett, de a Microsoft .NET 9/10-ben kivette a sablonból, és saját, natív OpenAPI generátort adott (`Microsoft.AspNetCore.OpenApi`).
- A beépített generátor + **Scalar** páros kevesebb külső függőséget igényel, jobban támogatja az OpenAPI 3.1-et és a Modern .NET / Minimal API / Controller funkciókat, és sokkal átláthatóbb, modernebb felületet ad.

---

## Védési kérdések és jó válaszok (6. lépés)

**1. Miért cseréltük le a régi Swashbuckle-t a beépített .NET 10 OpenAPI + Scalar UI párosra?**
> A .NET 10 natívan támogatja az OpenAPI generálást (`Microsoft.AspNetCore.OpenApi`) külső Swagger könyvtár nélkül, így nincs verziókonfliktus és közvetlenül kihasználja a `Document`/`Operation` transformereket. A Scalar UI pedig modern, gyors felületen jeleníti meg ugyanezt a `/openapi/v1.json` szerződést.

**2. Miért csak az `OperationTransformer`-ben (és nem globálisan a dokumentumon) adtad hozzá a security requirement-et?**
> Ha globálisan a `document.Security`-re tennénk az `ApiKey`-t, minden végpont — köztük a publikus `GET` olvasások is — védettnek látszanának lakat ikonnal. Az `OperationTransformer` végpontonként ellenőrzi a `[Authorize]` metaadatot, így a dokumentáció pontosan tükrözi a valódi hozzáférési szabályokat.

**3. Miért fontosak a `[ProducesResponseType]` attribútumok és a `GenerateDocumentationFile` XML fájl?**
> Az XML kommentek emberi nyelven magyarázzák el a végpontokat és DTO-mezőket a Scalar UI-ban, a `[ProducesResponseType]` pedig géppel olvashatóan rögzíti az összes lehetséges választ és hibakódot (`200`, `201`, `204`, `400`, `401`, `404`, `409`), így a kliensek pontosan tudják, mire kell felkészülniük.



---

## 7. lépés – Automatizált tesztelés xUnit-tal

### 1. Unit teszt vs integrációs/handler teszt és az AAA minta
A teszteket két jól elkülöníthető kategóriára osztottuk:
- **Unit tesztek** (`ScoringEngineTests`, `CsvResultParserTests`, `ApiKeyHasherTests`, `MediatorTests`): izoláltan, külső rendszer (adatbázis, fájlrendszer, hálózat) nélkül vizsgálnak egy-egy osztályt vagy függvényt. Ezredmásodpercek alatt lefutnak.
- **Handler / integrációs tesztek** (`ResultsAndAllocationHandlerTests`): valódi EF Core `AppDbContext`-szel, valódi SQL lekérdezésekkel, tranzakciókkal és relációs megszorításokkal együtt futtatják a CQRS handlereket (`GetResultsHandler`, `CreateSessionHandler`, `CreateAllocationHandler`).

Minden teszt követi az **AAA (Arrange – Act – Assert)** mintát:
1. **Arrange:** előkészítjük a bemeneti adatokat (pl. `ResultSample[]`, `MemoryStream` vagy SQLite táblákba beszúrt tesztsorok).
2. **Act:** meghívjuk a tesztelt metódust vagy handlert.
3. **Assert:** ellenőrizzük az elvárt eredményt, állapotkódot vagy mellékhatást (pl. `RemainingSlots` csökkenése).

### 2. Miért SQLite in-memory adatbázis az EF Core `InMemory` provider helyett?
A `tests/ReziHub.Tests/ReziHub.Tests.csproj` projektbe (és **kizárólag** a tesztprojektbe!) felvettük a `Microsoft.EntityFrameworkCore.Sqlite` csomagot, és minden tesztben egy nyitva tartott `DataSource=:memory:` `SqliteConnection`-t adunk az `AppDbContext`-nek (`EnsureCreated()`):
- **Valódi tranzakciók:** a `CreateAllocationHandler` meghívja a `BeginTransactionAsync` / `CommitAsync` / `RollbackAsync` metódusokat — az EF Core `InMemory` provider nem támogatja a tranzakciókat, a SQLite viszont igen.
- **`ExecuteUpdateAsync` támogatás:** a szabad helyek atomi csökkentése (`RemainingSlots - 1 WHERE RemainingSlots > 0`) valódi SQL `UPDATE`-ként fut le, ami a `InMemory` providerrel hibát dobna.
- **Valódi relációs kényszerek:** a unique indexek és idegen kulcsok ténylegesen érvényesülnek.
- **Zéró Docker-függőség:** a `dotnet test` önállóan, másodpercek alatt lefut bármilyen gépen vagy CI környezetben PostgreSQL konténer nélkül is.

*(Megjegyzés: a `CreateAllocationHandler`-ben lévő PostgreSQL-specifikus `23505` unique-violation `catch` ág a párhuzamos éles versenyhelyzeteket kezeli; a SQLite tesztek a pre-check ütközést, a tranzakciót és az atomi `ExecuteUpdateAsync` csökkentést ellenőrzik változtatás nélkül a produkciós kódon.)*

### 3. F# `ScoringEngine` és kulcsos `Mediator` közvetlen tesztelése
- **F# interop (`ScoringEngineTests`):** mivel az F# projekt ugyanahhoz a .NET futtatókörnyezethez fordul és tiszta (mellékhatásmentes) függvényeket ad ki C#-barát tömbökkel (`T[]`) és Record típusokkal, C#-ból egyenesen meghívhatók a statikus metódusok (`PassingThreshold`, `ClassifyScore`, `CalculatePercentile`, `ComputeStatistics`, `EvaluateChances`) minden mock vagy adapter nélkül.
- **Custom Mediator (`MediatorTests`):** nem használtunk mock könyvtárat (Moq/NSubstitute). Egy valódi `ServiceCollection`-ön meghívtuk a `services.AddCustomMediator(typeof(MediatorTests).Assembly)` bővítőmetódust: egy kis teszt `PingRequest` + `PingHandler` igazolta a sikeres DI feloldást és hívást, egy regisztrálatlan `UnregisteredRequest` pedig azt, hogy hiányzó handler esetén `InvalidOperationException` dobódik.

---

## Védési kérdések és jó válaszok (7. lépés)

**1. Miért használtál SQLite in-memory adatbázist a handler tesztekhez az EF Core `InMemory` provider helyett?**
> A `InMemory` provider nem relációs adatbázis: nem támogatja sem a tranzakciókat (`BeginTransactionAsync`), sem az atomi `ExecuteUpdateAsync` utasítást, és nem érvényesíti a unique indexeket. A SQLite `:memory:` valódi SQL motor, támogatja ezeket a funkciókat, mégis Docker és PostgreSQL nélkül, pillanatok alatt lefut a `dotnet test`-tel.

**2. Miért nem használtál Moq vagy NSubstitute mock könyvtárat a tesztekben?**
> A `ScoringEngine` tiszta függvényekből áll, a `CsvResultParser` sima `Stream`-et olvas (`MemoryStream`), a `Mediator` valódi DI konténerrel (`ServiceCollection`) tesztelhető, a handlerek pedig valódi SQLite adatbázissal futnak. Így nem a belső implementációt, hanem a valódi viselkedést teszteljük, külső mock függőség nélkül.

**3. Miért különítettél el unit teszteket és SQLite handler teszteket, és mi az AAA minta?**
> A unit tesztek (F# számítások, CSV parser, SHA-256 hasher, Mediator) teljesen izoláltak és villámgyorsak, míg a handler tesztek az adatbázis-réteggel való együttműködést (keyset lapozás, duplikátum-kezelés, tranzakciós foglalás) ellenőrzik. Az AAA (Arrange–Act–Assert) szerkezet minden tesztnél tisztán elválasztja az előkészítést, a végrehajtást és az ellenőrzést.



---

## 8. lépés – Multi-stage Dockerfile, Docker Compose és védelem előtti összefoglaló

### 1. Miért használunk multi-stage Dockerfile-t?
A `Dockerfile` két elkülönített szakaszra (`build` és `runtime`) bomlik:
- **`build` (`mcr.microsoft.com/dotnet/sdk:10.0`):** tartalmazza a teljes C# és F# fordítót (`dotnet restore`, `dotnet publish`). Először csak a `.csproj` / `.fsproj` fájlokat másoljuk be, hogy a NuGet csomagok letöltése külön Docker layer-ben cache-elődjön (gyorsabb újraépítés, ha csak a kód változott). Utána másoljuk be a forráskódot és a **`data/`** mappát, hogy a `.csproj` `..\..\data\*.csv` szabálya a publish kimenetbe tegye a CSV fájlokat.
- **`runtime` (`mcr.microsoft.com/dotnet/aspnet:10.0`):** csak a futtatáshoz szükséges ASP.NET Core futtatókörnyezetet és a lefordított `/app/publish` tartalmat tartalmazza — nincs benne SDK, forráskód vagy ideiglenes build fájl. Ez **sokkal kisebb image-méretet** és **kisebb támadási felületet** jelent.

### 2. `.dockerignore`, nem-root `USER $APP_UID`, `healthcheck` és a `db:5432` vs `localhost:5434`
- **`.dockerignore`:** kizárja a build kontextusból a felesleges vagy érzékeny fájlokat (`**/bin/`, `**/obj/`, `.vs/`, `.vscode/`, `.git/`, `.gitignore`, `docs/`, `tests/`, `*.pdf`, `**/*.user`, `README.md`, `Dockerfile*`, `docker-compose*.yml`). Fontos: a **`data/`** mappát szándékosan **nem** zárjuk ki, mert a `DbSeeder` innen importálja a 2023–2025-ös CSV eredményeket.
- **Nem-root futtatás (`USER $APP_UID`):** a .NET 10 runtime image beépített alacsony jogosultságú felhasználójával futtatjuk a `dotnet ReziHub.Api.dll` folyamatot, így egy esetleges sérülékenység esetén sem `root` jogokkal fut a támadó a konténerben.
- **`healthcheck` + `condition: service_healthy`:** a `depends_on: db` önmagában csak a konténer elindulását várja meg, azt nem, hogy a PostgreSQL már fogad-e SQL kapcsolatokat. A `pg_isready -U rezihub -d rezihub` biztosítja, hogy az `api` konténer (és a `DbSeeder`) csak a valóban kész adatbázisra csatlakozzon.
- **Miért `db:5432` és nem `localhost:5434`?**
  - A **Docker Compose belső hálózatán** a konténerek szolgáltatásnévvel (`db`) és a konténer saját belső portján (`5432`) érik el egymást.
  - A `localhost` az `api` konténeren belül saját magát jelentené (nem a PostgreSQL konténert), az `5434` pedig csak a **host gép** felé kivezetett külső port (`"5434:5432"`), amelyet a `dotnet run` használ az `appsettings.Development.json`-ban a helyi Windows PostgreSQL (`5432`) elkerülése miatt.

---

## Védési kérdések és jó válaszok (8. lépés)

**1. Miért multi-stage buildet használsz egyetlen `sdk:10.0` image helyett?**
> Az `sdk:10.0` image nagy és fordítóeszközöket, forráskódot tartalmaz, amire éles futtatáskor nincs szükség. Multi-stage builddel a végső `aspnet:10.0` image csak a publikált binárisokat és a `data/` CSV-ket viszi magával, ezért lényegesen kisebb, gyorsabban telepíthető és biztonságosabb.

**2. Miért `Host=db;Port=5432` van a `docker-compose.yml`-ben, miközben az `appsettings.Development.json`-ban `Host=localhost;Port=5434`?**
> A `docker-compose.yml` `api` konténere a belső Docker bridge hálózaton keresztül a `db` szolgáltatásnéven és a PostgreSQL natív `5432`-es portján éri el az adatbázist. A `5434`-es port csak a host gép felé irányított porttérképezés (`"5434:5432"`), hogy a helyi gépen futó `dotnet run` ne ütközzön a lokális PostgreSQL `5432`-vel.

**3. Miért fontos a `healthcheck` a `db` szolgáltatáson és a `USER $APP_UID` a `Dockerfile`-ban?**
> A `healthcheck` (`pg_isready`) + `condition: service_healthy` megakadályozza, hogy az `api` és a `DbSeeder` túl korán próbáljon csatlakozni egy még inicializálódó adatbázishoz. A `USER $APP_UID` pedig nem-root felhasználóként futtatja a webalkalmazást (least privilege elv), csökkentve a konténerből való kitörés kockázatát.

---

## Védési gyorspuska (100p)

> A [NET_projekt_Pontrendszer_vegleges.pdf](../NET_projekt_Pontrendszer_vegleges.pdf) **12.1-es pontja** alapján minden pontozott tételnél el kell tudni mondani: (1) mi a követelmény **lényege**, (2) **miért** fontos szakmailag, és (3) **hogyan / hol** valósult meg a kódban.

| Kód | Pont | Lényeg & megvalósítás 1 mondatban |
| --- | ---: | --- |
| `1.7 a` | 5 | **Git repó:** 9 egymásra épülő, érdemi commit (`2eaf265` → `0ad7ec8`) követi a fejlesztést az adatfájloktól a Dockerfile-ig és tesztekig. |
| `1.7 b` | 5 | **README:** a [README.md](../README.md) tartalmazza az architektúrát, a mappafát, a futtatási módokat (Docker / helyi `5434` / teszt), a CSV- és kulcsinfót, valamint a végpont- és 100p táblázatot. |
| `2.1 a` | 8 | **REST alapelvek:** az 5 kontroller (`Sessions`, `Openings`, `Results`, `Statistics`, `Allocations`) helyes HTTP-metódusokkal (`GET`/`POST`/`DELETE`), erőforrás-URL-ekkel és explicit státuszkódokkal (`200`/`201`/`204`/`400`/`401`/`404`/`409`) dolgozik. |
| `2.2 a` | 5 | **OpenAPI leíró:** a natív .NET 10 `AddOpenApi`/`MapOpenApi` (`/openapi/v1.json`) az XML kommentek (`GenerateDocumentationFile`), `[ProducesResponseType]`, `[Tags]` és az `ApiKeySecurityTransformer` segítségével pontos szerződést ad. |
| `2.2 b` | 3 | **Scalar UI:** a `Scalar.AspNetCore` (`MapScalarApiReference` a `/scalar` útvonalon, fejlesztői módban) interaktív felületen jeleníti meg az API-t, lakattal csak a `[Authorize]` végpontokon. |
| `3.1 g` | 8 | **API-kulcs auth:** az `X-Api-Key` fejlécet az `ApiKeyAuthenticationHandler` SHA-256 hash (`ApiKeyHasher`) + `FixedTimeEquals` összevetéssel ellenőrzi az `ApiKeys` táblán (`UseAuthentication` → `UseAuthorization`, nyers kulcs sosem kerül DB-be). |
| `5.1 b` | 8 | **PostgreSQL + EF Core:** SQL Server / SQLite helyett `postgres:17-alpine` (`docker-compose.yml`) és `Npgsql.EntityFrameworkCore.PostgreSQL` `10.0.4` fut az `AppDbContext` Fluent API indexeivel (`(ExamSessionId, Position)`, unique `Year`, `ExamResultId`, `KeyHash`), Repository réteg nélkül. |
| `5.2 d` | 8 | **Keyset pagination:** a `GetResultsQuery` az `OFFSET` és `COUNT(*)` helyett `Position > afterPosition` + `Take(pageSize + 1)` lekérdezéssel közvetlenül a kompozit B-tree indexre ugrik (`KeysetPageResponse<T>`). |
| `9 i` | 5 | **Output Caching:** a `"StatisticsPolicy"` (10 perc, `"statistics"` tag) cache-eli a statisztika végpontot (`Program.cs`, `StatisticsController`), és a `ResultsController.Import` `EvictByTagAsync`-kel azonnal invalidál új soroknál. |
| `7 a` | 8 | **CQRS:** minden olvasás `IQuery<T>` (`AsNoTracking` + DTO projekció), minden írás `ICommand<T>` (`Features/*`), szétválasztva a HTTP rétegtől. |
| `7 b` | +5 | **Saját Mediator:** a ~40 soros `Common/Mediator/Mediator.cs` és `MediatorExtensions.cs` a beépített DI konténerből oldja fel a handlereket (`ExceptionDispatchInfo`-val), így a kontrollerek kizárólag `IMediator`-t látnak. |
| `6.3 a` | 12 | **Automatizált tesztek:** `tests/ReziHub.Tests/` — 16 xUnit tesztmetódus (21 eset) Docker és mock könyvtár nélkül; a handlerek valódi SQLite `:memory:` relációs adatbázissal (tranzakció + `ExecuteUpdateAsync` + unique index) futnak. |
| `10 a` | 8 | **Docker:** multi-stage `Dockerfile` (`sdk:10.0` → `aspnet:10.0`, `data/` bemásolva, nem-root `USER $APP_UID`), `.dockerignore`, valamint `docker-compose.yml` (`db` healthcheck, belső `db:5432` vs host `localhost:5434`). |
| `11 b` | 12 | **F# modul:** a `ScoringEngine.fs` tiszta funkcionális modul (`ScoreBand` Discriminated Union, immutable Record típusok, `match ... with`, `Seq.groupBy`/`Array.averageBy`, 60%-os küszöb) közvetlenül C#-ból hívva 4 handlerből. |

**Kiegészítő technikai támpontok (védésnél jól jönnek, dupla pontozás nélkül):**
- **CSV import & `DbSeeder`:** nulla külső függőségű `CsvResultParser` (`InvariantCulture`, idézőjeles vesszők), 2000-es batch + `AutoDetectChangesEnabled = false`, idempotens seedelés.
- **Tranzakcionális foglalás (`CreateAllocation`, `DeleteAllocation`):** DB tranzakció + atomi `ExecuteUpdateAsync` (`RemainingSlots > 0`) + unique index (`23505` → `409 Conflict`).
- **Docker Compose hálózat:** `api` → `db:5432` (belső hálózat), host `dotnet run` → `localhost:5434` (`"5434:5432"`), hogy ne ütközzön a helyi PostgreSQL `5432`-vel.
