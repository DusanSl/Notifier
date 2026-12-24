# Notifier.MockApi

[← Notifier — pregled svih projekata](../../README.md) · [Licence Notifier](../Notifier.Licence/README.md)

ASP.NET Core minimal API koji glumi server za vreme razvoja **Licence**, **ZK** i **MiniBiz** Notifier aplikacija. Vraća istu JSON strukturu kao pravi servis i ima dodatne `/dev` rute za simulaciju promena i ispada. Mock i `/dev` rute nisu deo API ugovora.

---

## 1. Pokretanje

Preduslov: Windows + .NET 10 SDK (LTS). Iz korena repoa:

```powershell
dotnet run --project src/Notifier.MockApi
```

Server se podrazumevano podiže na `http://localhost:5170` (podešeno u `Properties/launchSettings.json`). `GET /` vraća spisak dostupnih ruta.

---

## 2. API rute

| Ruta | Opis |
|---|---|
| `GET /api/notifications/licence` | Glavni endpoint koji aplikacija proverava. Vraća `{ "count", "itemIds", "targetUrl" }`, ili `503` dok je simuliran ispad. |
| `GET /licence` | Lokalna demo HTML stranica (broj licenci i ID-jevi). Služi kao `targetUrl` da klik na notifikaciju otvori stranicu koja stvarno postoji. |

Podrazumevano stanje je `itemIds: [301]` i `targetUrl: http://localhost:5170/licence`. Stanje je samo u memoriji, pa se restartom servera resetuje.

Demo stranica se osvežava na intervalu podešenom u aplikaciji (`IntervalSeconds` iz `%AppData%\LicenceNotifier\settings.json`; ako fajl ne postoji ili je neispravan, koristi se 60 s, uz ograničenje 5–86400 s).

---

## 3. Dev rute

Rute ispod služe samo za simulaciju:

```powershell
# trenutno stanje
Invoke-RestMethod http://localhost:5170/dev/licence/state

# scenario 3 -> 3: #301 zamenjen sa #302
Invoke-RestMethod -Method Post "http://localhost:5170/dev/licence/replace?remove=301&add=302"

# ručno postavljanje skupa i targetUrl
Invoke-RestMethod -Method Post http://localhost:5170/dev/licence/set `
  -ContentType "application/json" `
  -Body '{"itemIds":[301,302,303],"targetUrl":"http://localhost:5170/licence"}'

# simulacija nedostupnog servera (endpoint vraća 503)
Invoke-RestMethod -Method Post "http://localhost:5170/dev/licence/availability?available=false"
Invoke-RestMethod -Method Post "http://localhost:5170/dev/licence/availability?available=true"

# reset Licence dela na početno stanje (ZK i MiniBiz imaju svoje reset rute)
Invoke-RestMethod -Method Post http://localhost:5170/dev/reset

# dodaj jednu novu licencu (sledeći ID, npr. [301] -> [301, 302])
Invoke-RestMethod -Method Post http://localhost:5170/dev/licence/add
```

- `POST /dev/licence/set` prihvata bar jedno od polja `itemIds` ili `targetUrl`; `itemIds` se čisti od duplikata.
- `POST /dev/licence/replace` vraća `409` ako `remove` ne postoji ili `add` već postoji, odnosno `400` ako su isti.
- `POST /dev/licence/add` dodaje `max + 1` (ili `301` ako je lista prazna) i koristi ga i Licence aplikacija za zakazanu simulaciju iz menija *Test notifikacije → Više...*.

---

## 4. Testovi

Licence deo mock-a (`LicenceState`, `LicencePage`) pokriven je testovima u `tests/Notifier.Licence.Tests`. Iz korena repoa:

```powershell
dotnet test tests\Notifier.Licence.Tests\Notifier.Licence.Tests.csproj
```

Preostale napomene i detalje o integraciji sa aplikacijom pogledaj u [Licence Notifier README](../Notifier.Licence/README.md).

## ZK rute

Isti mock glumi i ZK servis: `GET /api/notifications/zk`, demo stranica `/zk` i dev rute pod `/dev/zk/`. Spisak dev ruta je u [ZK README](../Notifier.Zk/README.md#mock-rute-za-probu).

## MiniBiz rute

Isti mock glumi i MiniBiz servis: `GET /api/notifications/minibiz`, demo stranica `/minibiz` sa dugmadima za simulaciju i dev rute pod `/dev/minibiz/`. Spisak dev ruta je u [MiniBiz README](../Notifier.MiniBiz/README.md#mock-rute-za-probu).
