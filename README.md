# Notifier

Notifier je porodica Windows tray aplikacija za obaveštavanje. Licence i ZK javljaju šta **danas ističe**, a MiniBiz koje fakture **čekaju prihvatanje ili odbijanje**. Svaka aplikacija je samostalan projekat sa svojim API endpointom, a sve dele isti koncept, API ugovor i način rada.

> Deo timskog zadatka (YuTeam). Repo sadrži **Licence Notifier**, **ZK Notifier**, **MiniBiz Notifier**, zajedničku komponentu **Notifier.Core** i zajednički mock API.

---

## 1. Projekti

| Projekat | Šta radi | Dokumentacija |
|---|---|---|
| **Licence Notifier** (`Notifier.Licence`) | Windows tray aplikacija za licence kojima danas ističe važnost | [Licence README](src/Notifier.Licence/README.md) |
| **Notifier.MockApi** (`Notifier.MockApi`) | ASP.NET Core minimal API za lokalni razvoj sve tri aplikacije i simulaciju `/dev` ruta | [MockApi README](src/Notifier.MockApi/README.md) |
| **MiniBiz Notifier** (`Notifier.MiniBiz`) | Windows tray aplikacija za fakture koje čekaju prihvatanje ili odbijanje | [MiniBiz README](src/Notifier.MiniBiz/README.md) |
| **ZK Notifier** (`Notifier.Zk`) | Windows tray aplikacija za zadatke kojima danas ističe rok | [ZK README](src/Notifier.Zk/README.md) |
| **Notifier.Core** (`Notifier.Core`) | Zajednička komponenta: API klijent, detekcija novih stavki, petlja provere, podešavanja, log | [Core README](src/Notifier.Core/README.md) |

Svaki projekat koji dođe u repo treba da ima svoj README u `src/Notifier.<Domen>/README.md` i link u tabeli iznad. Detalji za Licence (funkcionalnosti, podešavanja, mock rute, release i ručno testiranje) su u [Licence README](src/Notifier.Licence/README.md).

---

## 2. Zajednička ideja

Koncept koji dele Notifier aplikacije:

- **Tray aplikacija:** rade u Windows system tray-u, bez glavnog prozora; glavni UI je ikonica sa menijem i notifikacije.
- **Periodična provera:** na svom intervalu pozivaju svoj endpoint i prikazuju trenutni broj stavki.
- **Detekcija po `itemIds`:** ne veruje se samo `count` polju; novo se prepoznaje poređenjem `itemIds` između dve provere. Tako se hvata i slučaj kada ukupan broj ostane isti, a jedna stavka ode i druga dođe.
- **Toast notifikacije:** kada se pojavi nova stavka, prikazuje se Windows toast; ponavljanje istog skupa se ne prijavljuje.
- **Klik otvara `targetUrl`:** notifikacija, meni i dvoklik vode na stranicu sa detaljima.
- **Greške bez lažnih notifikacija:** ako server nije dostupan, prikazuje se status greške, a prethodno stanje se čuva do oporavka.
- **Pravilo po domenu:** domen određuje endpoint i kada se korisnik obaveštava. Licence i ZK u ponoć kreću od novog skupa, a MiniBiz ne zavisi od datuma jer faktura čeka dok je neko ne obradi.
- **Zajednička komponenta:** ono što je isto za sve je u `Notifier.Core`. Trenutno ga koristi MiniBiz.

---

## 3. Zajednički API ugovor

Svaka Notifier aplikacija proverava svoj endpoint:

```
GET /api/notifications/{domen}
```

Domeni: `licence`, `minibiz`, `zk`.

```json
{
  "count": 3,
  "itemIds": [301, 302, 303],
  "targetUrl": "https://example.com/licence"
}
```

| Polje | Namena |
|---|---|
| `count` | trenutni broj stavki |
| `itemIds` | identifikatori pojedinačnih stavki |
| `targetUrl` | stranica koja se otvara klikom |

Kriterijum (šta ističe danas, odnosno koje fakture čekaju) računa server. Aplikacija prati šta je novo po `itemIds`, a ne samo po `count` polju. Konkretan primer za Licence je u [Licence README](src/Notifier.Licence/README.md#4-api-ugovor-licence).

---

## 4. Struktura repoa

```
Notifier.sln
├─ Directory.Build.props                 # zajednički build property-ji (Nullable, ImplicitUsings...)
├─ README.md                             # ovaj fajl — pregled svih Notifier projekata
├─ src/
│  ├─ Notifier.Licence/                  # Licence Notifier → src/Notifier.Licence/README.md
│  ├─ Notifier.Zk/                       # ZK Notifier → src/Notifier.Zk/README.md
│  ├─ Notifier.MiniBiz/                  # MiniBiz Notifier → src/Notifier.MiniBiz/README.md
│  ├─ Notifier.Core/                     # zajednička komponenta → src/Notifier.Core/README.md
│  └─ Notifier.MockApi/                  # mock server za sve tri aplikacije → src/Notifier.MockApi/README.md
├─ tests/
│  ├─ Notifier.Licence.Tests/            # xUnit testovi (Licence logika + Licence mock)
│  ├─ Notifier.Zk.Tests/                 # xUnit testovi (ZK logika + ZK mock)
│  ├─ Notifier.MiniBiz.Tests/            # xUnit testovi (MiniBiz logika + MiniBiz mock)
│  └─ Notifier.Core.Tests/               # xUnit testovi (zajednička komponenta)
└─ .github/
   └─ workflows/
      ├─ ci.yml                         # build + test na push/PR
      └─ release.yml                    # na tag v*: publish LicenceNotifier.exe i GitHub Release
```

---

## 5. Pokretanje i razvoj

Preduslov: Windows + .NET 10 SDK (LTS).

```powershell
# build i svi testovi
dotnet build Notifier.sln
dotnet test Notifier.sln

# 1) mock server
dotnet run --project src/Notifier.MockApi

# 2) Licence aplikacija (novi terminal)
dotnet run --project src/Notifier.Licence

# 3) ZK aplikacija (novi terminal)
dotnet run --project src/Notifier.Zk

# 4) MiniBiz aplikacija (novi terminal)
dotnet run --project src/Notifier.MiniBiz
```

Za brzo pokretanje svega odjednom (mock server + sve tri tray aplikacije) dovoljno je dvoklikom pokrenuti `start-demo.bat` iz korena repoa; `stop-demo.bat` zaustavlja sve. Demo stranice su na `http://localhost:5170/licence`, `/zk` i `/minibiz`.

Detaljna uputstva za Licence (podešavanja, mock rute, release, ručno testiranje) su u [Licence README](src/Notifier.Licence/README.md), a spisak svih mock ruta u [MockApi README](src/Notifier.MockApi/README.md).

---

## 6. GitHub workflow

- `main`: stabilna grana.
- `dusan-dev`: razvojna grana sa commitovima; izmene ulaze u `main` kroz Pull Request.
- `aleksandar-dev`: razvojna grana za ZK Notifier.
- `david-dev`: razvojna grana za MiniBiz Notifier i Notifier.Core.
- `.github/workflows/ci.yml`: na push/PR radi `dotnet build` + `dotnet test`.
- `.github/workflows/release.yml`: na push tag-a `v*` (npr. `v1.0.0`) pokrene testove, publikuje self-contained single-file `LicenceNotifier.exe` i napravi GitHub Release sa tim fajlom.
- Ručni release nije potreban: dovoljno je `git tag v1.0.0` i `git push origin v1.0.0`.

## ZK rute

Isti mock glumi i ZK servis: `GET /api/notifications/zk`, demo stranica `/zk` i dev rute pod `/dev/zk/`. Spisak dev ruta je u [ZK README](../Notifier.Zk/README.md#mock-rute-za-probu).