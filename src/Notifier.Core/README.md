# Notifier.Core

[← Notifier: pregled svih projekata](../../README.md)

Zajednička komponenta za Notifier aplikacije. Sadrži sve što je isto za svaki domen i nema prozora ni tray-a, pa cilja običan `net10.0`. Nastala je od koda iz Licence i ZK aplikacija. Koristi je MiniBiz, a Licence i ZK mogu da pređu na nju kad njihovim autorima odgovara.

## Šta sadrži

| Deo | Namena | Poreklo |
|---|---|---|
| `Api/NotificationApiClient` | GET na rutu domena, limit 1 MB, provera odgovora | ZK, uz provere iz Licence |
| `Logic/ChangeDetector` | nove stavke po `itemIds` | isti kod u obe, uz polazak od sačuvanih ID-jeva |
| `Logic/INotificationPolicy` | kada se korisnik obaveštava; svaka aplikacija ima svoje pravilo | novo |
| `Logic/PollService` | jedna provera: API, pa pravilo | ZK |
| `Logic/PollingLoop`, `PollingDelay` | ponavljanje provere, duže čekanje posle grešaka | Licence, izdvojeno iz tray klase |
| `Logic/ErrorClassifier` | nedostupan server ili greška | ZK |
| `Logic/DateRolloverWatcher` | prelazak na novi dan, za Licence i ZK | isti kod u obe |
| `Logic/UrlPolicy` | dozvoljene adrese | isti kod u obe |
| `Settings/NotifierSettings`, `SettingsStore`, `JsonFile` | podešavanja i upis u `%AppData%` | Licence i ZK |
| `Logging/AppLog` | lokalni log | Licence |

## Kako ga koristi aplikacija

```csharp
var pollService = new PollService(
    new NotificationApiClient(http, "/api/notifications/minibiz"),
    baseUrl => new MiniBizPolicy(seenInvoices.Load(baseUrl)), // pravilo ove aplikacije
    () => DateTimeOffset.Now);

var loop = new PollingLoop(
    CheckAsync, // poziva pollService.CheckAsync i prikazuje rezultat
    failures => PollingDelay.Compute(settings.IntervalSeconds, failures, Random.Shared.NextDouble()),
    ex => log.Write(ex.ToString()));

_ = loop.RunAsync(cancellationToken); // sa UI niti, pa CheckAsync sme da menja ikonicu
loop.CheckNow();                      // „Proveri sada“
```

Aplikacija sa više opcija nasleđuje `NotifierSettings`, dopuni `Validate` i koristi `SettingsStore<SvojaPodesavanja>`.

## Prelazak ZK i Licence aplikacije

1. Postojeće pravilo (`NotificationPolicy` u ZK, tihi početak dana u Licence) implementira `INotificationPolicy`.
2. Kopije klasa iz tabele se brišu, a `using` prebacuje na `Notifier.Core`.
3. Tray klasa zove `PollingLoop` umesto svog tajmera, odnosno petlje.

## Testovi

```powershell
dotnet test tests\Notifier.Core.Tests
```
