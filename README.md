# Notifier

Notifier je porodica Windows tray aplikacija koje prate dnevna obaveštenja — licence, MiniBiz stavke, ZK stavke — i obaveštavaju kada nešto **danas ističe važnost**. Svaka aplikacija je samostalan projekat sa svojim API endpointom, a sve dele isti koncept, API ugovor i način rada.

> Deo timskog zadatka (YuTeam). Ovaj repo trenutno sadrži **Licence Notifier** i njegov mock API; **MiniBiz Notifier** i **ZK Notifier** rade kolege u svojim delovima.

---

## 1. Projekti

| Projekat | Šta radi | Dokumentacija |
|---|---|---|
| **Licence Notifier** (`Notifier.Licence`) | Windows tray aplikacija za licence kojima danas ističe važnost | [Licence README](src/Notifier.Licence/README.md) |
| **Notifier.MockApi** (`Notifier.MockApi`) | ASP.NET Core minimal API za lokalni razvoj Licence aplikacije i simulaciju `/dev` ruta | [MockApi README](src/Notifier.MockApi/README.md) |
| **MiniBiz Notifier** | Notifier za `/api/notifications/minibiz` | Još nije u ovom repou — kolege rade u svojim delovima |
| **ZK Notifier** | Notifier za `/api/notifications/zk` | Još nije u ovom repou — kolege rade u svojim delovima |

Svaki projekat koji dođe u repo treba da ima svoj README u `src/Notifier.<Domen>/README.md` i link u tabeli iznad. Detalji za Licence (funkcionalnosti, podešavanja, mock rute, release i ručno testiranje) su u [Licence README](src/Notifier.Licence/README.md).

---

## 2. Zajednička ideja

Koncept koji dele Notifier aplikacije:

- **Tray aplikacija:** rade u Windows system tray-u, bez glavnog prozora; glavni UI je ikonica sa menijem i notifikacije.
- **Periodična provera:** na svom intervalu pozivaju svoj endpoint i prikazuju trenutni broj stavki koje ističu danas.
- **Detekcija po `itemIds`:** ne veruje se samo `count` polju; novo se prepoznaje poređenjem `itemIds` između dve provere. Tako se hvata i slučaj kada ukupan broj ostane isti, a jedna stavka ode i druga dođe.
- **Toast notifikacije:** kada se pojavi nova stavka, prikazuje se Windows toast; ponavljanje istog skupa se ne prijavljuje.
- **Klik otvara `targetUrl`:** notifikacija, meni i dvoklik vode na stranicu sa detaljima.
- **Greške bez lažnih notifikacija:** ako server nije dostupan, prikazuje se status greške, a prethodno stanje se čuva do oporavka.
- **Ista pravila za sve:** domen određuje endpoint, a ponašanje aplikacije ostaje isto.

---

## 3. Zajednički API ugovor

Svaka Notifier aplikacija proverava svoj endpoint:

```
GET /api/notifications/{domen}
```

Podržani/planirani domeni: `licence`, `minibiz`, `zk`.

```json
{
  "count": 3,
  "itemIds": [301, 302, 303],
  "targetUrl": "https://example.com/licence"
}
```

| Polje | Namena |
|---|---|
| `count` | trenutni broj stavki koje ističu danas |
| `itemIds` | identifikatori pojedinačnih stavki |
| `targetUrl` | stranica koja se otvara klikom |

Kriterijum „danas ističe“ računa server. Aplikacija prati šta je novo po `itemIds`, a ne samo po `count` polju. Konkretan primer za Licence je u [Licence README](src/Notifier.Licence/README.md#4-api-ugovor-licence).

---

## 4. Struktura repoa

```
Notifier.sln
├─ Directory.Build.props                 # zajednički build property-ji (Nullable, ImplicitUsings...)
├─ README.md                             # ovaj fajl — pregled svih Notifier projekata
├─ src/
│  ├─ Notifier.Licence/                  # Licence Notifier → src/Notifier.Licence/README.md
│  └─ Notifier.MockApi/                  # mock server za Licence → src/Notifier.MockApi/README.md
├─ tests/Notifier.Licence.Tests/         # xUnit testovi (Licence logika + Licence mock)
├─ tools/IconGenerator/                  # generiše app.ico iz iste umetnosti kao tray ikonica
└─ .github/
   ├─ CODEOWNERS
   └─ workflows/
      ├─ ci.yml                         # build + test na push/PR
      └─ release.yml                    # na tag v*: publish LicenceNotifier.exe i GitHub Release
```

Kada se MiniBiz ili ZK projekat dodaju u repo, dobijaju svoj folder u `src/` i svoj README, a ovaj spisak i tabela projekata se ažuriraju.

---

## 5. Pokretanje i razvoj

Preduslov: Windows + .NET 8 SDK (radi i sa novijim SDK-om uz .NET 8 runtime).

```powershell
# build cele solution
dotnet build Notifier.sln

# svi testovi
dotnet test tests\Notifier.Licence.Tests\Notifier.Licence.Tests.csproj

# 1) mock server (mora da radi za lokalni razvoj)
dotnet run --project src/Notifier.MockApi

# 2) Licence aplikacija (novi terminal)
dotnet run --project src/Notifier.Licence
```

Detaljna uputstva za Licence (podešavanja, mock rute, release, ručno testiranje) su u [Licence README](src/Notifier.Licence/README.md), a spisak svih mock ruta u [MockApi README](src/Notifier.MockApi/README.md).

---

## 6. GitHub workflow

- `main`: stabilna grana.
- `dusan-dev`: razvojna grana sa commitovima; izmene ulaze u `main` kroz Pull Request.
- `.github/CODEOWNERS` pokriva `src/Notifier.Licence/`, `src/Notifier.MockApi/` i testove.
- `.github/workflows/ci.yml`: na push/PR radi `dotnet build` + `dotnet test`.
- `.github/workflows/release.yml`: na push tag-a `v*` (npr. `v1.0.0`) pokrene testove, publikuje self-contained single-file `LicenceNotifier.exe` i napravi GitHub Release sa tim fajlom.
- Ručni release nije potreban: dovoljno je `git tag v1.0.0` i `git push origin v1.0.0`.
