# ZK Notifier

Windows tray aplikacija koja obaveštava o zadacima kojima danas ističe rok. Demo za praksu, radi sa lokalnim mock serverom.

## Pokretanje

Preduslov: Windows i .NET 10 SDK.

```
dotnet run --project src\Notifier.MockApi
dotnet run --project src\Notifier.Zk
```

Svaka komanda ide u svoj prozor. Ikona se pojavljuje pored sata.

## Šta radi

- Periodično poziva `GET /api/notifications/zk`.
- Meni: broj zadataka, poslednja provera, „Proveri sada“, „Otvori ZK“, „Podešavanja“, „Izlaz“.
- Obaveštava samo o novim `itemIds`. Isti zadatak se ne prijavljuje dvaput.
- Prva provera posle pokretanja je tiha.
- Novi dan: prva uspešna provera daje jedno zbirno obaveštenje (ako ima zadataka).
- Greška servera ne briše prethodno stanje i ne pravi lažna obaveštenja.

## Podešavanja

Čuvaju se u `%AppData%\ZkNotifier\settings.json`.

| Podešavanje | Podrazumevano | Ograničenje |
|---|---|---|
| Adresa servisa | `http://localhost:5170` | samo http/https |
| Interval provere | 60 s | 5 do 86400 s |

## Mock rute za probu

| Ruta | Šta radi |
|---|---|
| `POST /dev/zk/add` | dodaje zadatak za danas |
| `POST /dev/zk/remove?id=101` | uklanja zadatak |
| `POST /dev/zk/next-day` | pomera datum na serveru |
| `POST /dev/zk/availability?available=false` | simulira nedostupan server |
| `POST /dev/zk/reset` | vraća početno stanje |
| `GET /dev/zk/state` | prikazuje stanje |

`next-day` menja samo datum na serveru. Aplikacija novi dan prepoznaje po satu računara, pa to pravilo proveravaju testovi.

## Struktura

- `Api` – poziv servisa
- `Logic` – pravila: nove stavke, novi dan, greške, URL
- `Models` – podaci
- `Settings` – podešavanja i njihov prozor
- `Tray` – ikona, meni i obaveštenja

## Testovi

```
dotnet test tests\Notifier.Zk.Tests
```

## Ograničenja

- Pretpostavlja se da su server i računar u istoj vremenskoj zoni.
- Obaveštenje u ponoć korisnik može da previdi; broj ostaje vidljiv u meniju.

## ZK rute

Isti mock glumi i ZK servis: `GET /api/notifications/zk`, demo stranica `/zk` i dev rute pod `/dev/zk/`. Spisak dev ruta je u [ZK README](../Notifier.Zk/README.md#mock-rute-za-probu).