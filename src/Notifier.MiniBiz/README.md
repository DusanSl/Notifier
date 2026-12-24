# MiniBiz Notifier

[← Notifier: pregled svih projekata](../../README.md)

Windows tray aplikacija koja obaveštava o fakturama koje čekaju prihvatanje ili odbijanje.

## Pokretanje

Preduslov: Windows i .NET 10 SDK. Svaka komanda ide u svoj prozor:

```powershell
dotnet run --project src\Notifier.MockApi
dotnet run --project src\Notifier.MiniBiz
```

Ikonica se pojavljuje pored sata. Na `http://localhost:5170/minibiz` je demo stranica sa dugmadima za dodavanje i obradu faktura i za simulaciju ispada servera.

## Šta radi

- Periodično poziva `GET /api/notifications/minibiz`.
- Broj faktura je u ikonici, u tooltip-u i u meniju. Plava ikonica znači da ima faktura, zelena da ih nema, a siva sa `!` da poslednja provera nije uspela.
- Windows obaveštenje stiže samo za nove `itemIds`, i kad je ukupan broj ostao isti.
- Klik na obaveštenje, dvoklik na ikonicu i „Otvori MiniBiz“ otvaraju `targetUrl` (samo http i https).
- „Proveri sada“ proverava odmah, bez čekanja intervala.
- Greška servera ne briše prethodno stanje i ne pravi lažna obaveštenja. Posle uzastopnih neuspeha čeka se 2, 4, pa najviše 8 puta duže. Povratak mreže i buđenje računara pokreću proveru odmah.

## Kada obaveštava

Licence i ZK prate šta ističe danas, pa u ponoć kreću od novog skupa. Faktura čeka dok je neko ne obradi, i zato je pravilo ovde drugačije (`Logic/MiniBizPolicy.cs`):

| Situacija | Obaveštenje |
|---|---|
| Prvo pokretanje ili nova adresa servisa | Jedno zbirno, npr. „3 fakture čekaju odluku.“ |
| Nova faktura, i kad je ukupan broj isti (3 → 3) | „1 nova faktura čeka odluku. Ukupno na čekanju: 3.“ |
| Faktura stigla dok je aplikacija bila ugašena ili server nedostupan | Isto kao nova, na prvoj uspešnoj proveri |
| Ponoć, restart ili faktura koja je obrađena | Nema |

## Fajlovi

Sve je u `%AppData%\MiniBizNotifier`:

| Fajl | Sadržaj |
|---|---|
| `settings.json` | adresa servisa (podrazumevano `http://localhost:5170`) i interval (podrazumevano 60 s, od 5 do 86400 s) |
| `state.json` | poslednje viđene fakture i adresa servisa na koji se odnose |
| `minibiz-notifier.log` | pokretanja, obaveštenja i greške; preko 1 MB prelazi u `.old` |

Stvarno vreme između provera odstupa do ±10% od intervala, da svi klijenti ne bi zvali server u istom trenutku.

## Mock rute za probu

| Ruta | Šta radi |
|---|---|
| `GET /dev/minibiz/state` | prikazuje stanje |
| `POST /dev/minibiz/add` | dodaje novu fakturu |
| `POST /dev/minibiz/resolve?id=201` | faktura je prihvaćena ili odbijena |
| `POST /dev/minibiz/replace?remove=201&add=204` | jedna ode, druga dođe (3 → 3) |
| `POST /dev/minibiz/availability?available=false` | simulira nedostupan server |
| `POST /dev/minibiz/reset` | vraća početno stanje: 201, 202, 203 |

## Struktura

Provera, poređenje ID-jeva, petlja, podešavanja i log su u zajedničkom projektu [`Notifier.Core`](../Notifier.Core/README.md). Ovde je samo ono što je MiniBiz:

- `Logic`: pravilo obaveštavanja, tekstovi i pamćenje viđenih faktura
- `Settings`: prozor za podešavanja
- `Tray`: ikonica, meni i obaveštenja

## Testovi

```powershell
dotnet test tests\Notifier.MiniBiz.Tests
```

`MiniBizFlowTests` prolazi ceo put od mock stanja do teksta obaveštenja, uključujući ponoć, restart i ispad servera.

## Ograničenja

- Ako server vrati drugačiji ID za istu fakturu, aplikacija je vidi kao novu.
- Servis se poziva bez prijave, jer je ugovor ne predviđa.
