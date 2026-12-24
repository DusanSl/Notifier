# Licence Notifier

[← Notifier — pregled svih projekata](../../README.md)

Windows tray aplikacija koja obaveštava o licencama kojima **danas ističe važnost**, plus mali mock API koji simulira serverski endpoint za razvoj i testiranje.

> Deo timskog zadatka (YuTeam). Ovaj projekat pokriva **aplikaciju Licence** i njen mock endpoint; MiniBiz i ZK aplikacije su odvojeni projekti (vidi [root README](../../README.md)).

---

## 1. Šta je projekat

- **`Notifier.Licence`**: Windows aplikacija koja radi u system tray-u, periodično proverava `GET /api/notifications/licence`, prikazuje broj licenci koje ističu danas i obaveštava kada se pojavi nova licenca.
- **`Notifier.MockApi`**: ASP.NET Core minimal API koji glumi server za vreme razvoja. Vraća istu JSON strukturu kao pravi servis i ima dodatne `/dev` rute za simulaciju promena i ispada. Detalji su u [MockApi README](../Notifier.MockApi/README.md).

Ključna ideja: aplikacija ne veruje `count` polju za detekciju novih stavki, već poredi `itemIds` između dve provere, pa se tako prepoznaje i situacija kada ukupan broj ostane isti a jedna licenca ode, druga dođe.

---

## 2. Zahtevi i kako su rešeni

| Zahtev | Kako je urađeno |
|---|---|
| Rad u Windows system tray-u | `NotifyIcon` u `Tray/TrayApplicationContext.cs`, bez glavnog prozora |
| Periodična provera licenci koje danas ističu | Polling loop na `IntervalSeconds`, poziva `/api/notifications/licence` |
| Prikaz trenutnog broja licenci | Broj u tray ikonici + „Broj licenci: N“ u meniju |
| Obaveštenje o novim stavkama | Windows toast notifikacija (Action Center) samo za nove `itemIds` (isti skup se ne ponavlja) |
| Otvaranje stranice Licence | Klik na notifikaciju (ili meni / double-click) otvara `targetUrl` u browseru |
| Obrada promene datuma preko noći | `DateRolloverWatcher`: prva provera novog dana je tiha (reset baseline-a) |
| Obrada nedostupnosti servera | Status „Server nedostupan“, siva ikonica `!`, bez lažnih notifikacija, prethodno stanje se čuva |
| Podešavanje intervala i URL-a | WPF prozor „Podešavanja...“ (interval kroz sate, minute i sekunde), čuva se u `settings.json`, primenjuje se odmah |
| Osvežavanje / provera po zahtevu | Meni „Osveži sada“ |
| Automatski start sa Windows-om | Checkbox u Podešavanjima (podrazumevano uključeno) → `HKCU\...\Run` (bez admin prava) |
| Pauza provera | Meni „Pauziraj provere“ / „Nastavi provere“ (ikona siva `II`) |
| Test notifikacije | Meni „Test notifikacije“ → 1 / 5 / 10 notifikacija ili „Prilagođeno...“ (1-50), šalje Windows toastove |
| Zakazana nova licenca (test) | Meni „Test notifikacije → Više...“: posle X minuta i Y sekundi doda novu licencu u mock (opciono ponavljanje); „Zaustavi zakazano“ prekida |
| Istorija notifikacija | Meni „Notifikacije (N)“: poslate notifikacije (vreme + tekst), klik otvara `targetUrl`, „Očisti istoriju“; čuva se u `history.json` (do 50) |
| Zvuk notifikacija | Podešavanja: „Zvuk notifikacija (Windows toast)“ (podrazumevano uključeno); isključeno = tihi toast |
| Quiet hours | Podešavanja: „Ne uznemiravaj (quiet hours)“ + opseg `HH:mm` (može preko ponoći); toast je tada bez zvuka, a test notifikacije i dalje rade normalno |
| Akcije na notifikaciji | Toast ima dugmiće „Otvori“, „Utišaj 1h“ i „Pauziraj provere“ / „Nastavi provere“ |
| Provera veze i reset | U Podešavanjima dugmad „Proveri vezu“ (odmah poziva API) i „Podrazumevano“ (vraća default vrednosti u formi) |
| Upozorenje za HTTP | Podešavanja: ako `BaseUrl` nije localhost i koristi `http://`, prikazuje se upozorenje (može da se sačuva ipak); URL sa kredencijalima, query-jem ili fragmentom se odbija |
| Onboarding bez servera | Ako nijedna provera još nije uspela, u meniju se pojavi „Server nedostupan: otvori Podešavanja...“ |
| O aplikaciji | Meni „O aplikaciji...“: naziv, verzija iz assembly-ja, autor, opis |
| Potpuno isključivanje notifikacija | Podešavanja: „Prikazuj notifikacije (Windows toast)“ ili u meniju „Utišaj notifikacije“ → „Isključi notifikacije (trajno)“; kad je isključeno, nema toastova (ni test), a postojeće Windows notifikacije se brišu iz Action Center-a |
| Sledeća provera | Meni „Sledeća provera: HH:mm:ss“ |
| Boje ikonice | 0 = zelena, 1-9 = narandžasta, 10+ = crvena; greška `!`; pauza `II` |
| Lokalni log | `%AppData%\LicenceNotifier\logs\licence-notifier.log` + meni „Otvori log“ |
| Utišaj notifikacije | 15/30 min, 1/2/4/8 sati, „Prilagođeno...“ (dani, sati i minuti odjednom, do 365 dana) i „Uključi notifikacije (trajno)“ |
| Jutarnji pregled | Checkbox u Podešavanjima (podrazumevano uključeno); najviše jednom dnevno posle 08:00 |

---

## 3. Struktura projekta

Kompletan repo (Licence projekat, njegov mock i testovi):

```
Notifier.sln
├─ Directory.Build.props                 # zajednički build property-ji (Nullable, ImplicitUsings...)
├─ README.md
├─ .github/
│  └─ workflows/
│     ├─ ci.yml                         # build + test na push/PR
│     └─ release.yml                    # na tag v*: publish single-file exe i GitHub Release
├─ tests/Notifier.Licence.Tests/        # xUnit testovi (Licence logika + Licence mock)
└─ src/
   ├─ Notifier.Licence/                  # Windows tray aplikacija (WPF + NotifyIcon)
   │  ├─ Assets/app.ico                  # ikonica aplikacije (exe, taskbar, prozori)
   │  ├─ Program.cs                      # ulaz, globalni exception log, single-instance mutex, tray loop
   │  ├─ Models/
   │  │  ├─ NotificationPayload.cs       # JSON model: count, itemIds, targetUrl
   │  │  └─ PollResult.cs                # rezultat provere (Ok / ServerUnavailable / Error)
   │  ├─ Api/
   │  │  ├─ NotificationApiClient.cs     # HTTP GET + limit odgovora 1 MB + JSON deserijalizacija
   │  │  └─ NotificationApiException.cs  # greška sa HTTP statusom
   │  ├─ Logic/
   │  │  ├─ ChangeDetector.cs            # HashSet diff nad itemIds; baseline; Reset()
   │  │  ├─ DateRolloverWatcher.cs       # detekcija prelaska na novi dan
   │  │  ├─ MorningSummaryPolicy.cs      # pravilo za jutarnji pregled (posle 08:00, jednom dnevno)
   │  │  ├─ QuietHoursPolicy.cs          # quiet hours opseg, uključujući prelazak preko ponoći
   │  │  ├─ UrlPolicy.cs                 # validacija servisnog URL-a i bezbednih browser URL-ova
   │  │  ├─ InputValidation.cs           # parsiranje/validacija unosa iz dijaloga (testabilno)
   │  │  ├─ AppVersion.cs                # verzija iz assembly-ja za About dijalog
   │  │  ├─ AppStateStore.cs             # stanje koje preživljava restart (jutarnji pregled, pauza, mute)
   │  │  └─ NotificationHistory.cs       # istorija notifikacija (max 50) + JSON perzistencija
   │  ├─ Logging/
   │  │  └─ AppLog.cs                    # lokalni log sa rotacijom na 1 MB
   │  ├─ Settings/
   │  │  ├─ AppSettings.cs               # BaseUrl, IntervalSeconds, auto-start, notifikacije, zvuk, quiet hours
   │  │  ├─ SettingsStore.cs             # load/save JSON (atomski upis) + validacija + HTTP upozorenja
   │  │  └─ AutoStartManager.cs          # HKCU Run key za start sa Windows-om
   │  └─ Tray/
   │     ├─ TrayApplicationContext.cs    # polling loop, meni, Windows toast notifikacije, status
   │     ├─ TrayIconFactory.cs           # crta tray ikonicu (ključ + broj, boje po broju, !, II)
   │     ├─ MenuIcons.cs                 # keširane ikonice za stavke tray menija (Segoe MDL2 Assets)
   │     ├─ AppIcon.cs                   # učitava app.ico za WPF prozore
   │     ├─ SettingsWindow.cs            # WPF prozor za URL, interval, auto-start, notifikacije, zvuk, quiet hours, test veze
   │     ├─ MuteDialog.cs                # WPF dijalog za prilagođeno utišavanje (dani/sati/minuti)
   │     ├─ TestNotificationDialog.cs    # WPF dijalog za prilagođeni broj test notifikacija (1-50)
   │     ├─ ScheduleLicenceDialog.cs     # WPF dijalog za zakazanu novu licencu (minuti/sekundi, ponavljanje)
   │     └─ AboutWindow.cs               # "O aplikaciji" dijalog
   └─ Notifier.MockApi/                  # mock server (ASP.NET Core minimal API)
      ├─ Program.cs                      # endpoint + /dev rute + /licence stranica
      ├─ LicenceState.cs                 # thread-safe stanje u memoriji
      ├─ LicencePage.cs                  # lokalna HTML demo stranica (targetUrl)
      ├─ Properties/launchSettings.json  # http://localhost:5170
      └─ appsettings*.json
```

---

## 4. API ugovor (Licence)

Opšti ugovor koji dele sve Notifier aplikacije opisan je u [root README](../../README.md#3-zajednički-api-ugovor). Konkretan Licence endpoint i polja su:

```
GET /api/notifications/licence
```

```json
{
  "count": 3,
  "itemIds": [301, 302, 303],
  "targetUrl": "https://example.com/licence"
}
```

| Polje | Namena |
|---|---|
| `count` | trenutni broj licenci koje ističu danas |
| `itemIds` | identifikatori pojedinačnih licenci |
| `targetUrl` | stranica koja se otvara klikom |

Kriterijum „danas ističe“ računa server; mock vraća zadati skup, a aplikacija prati šta je novo po `itemIds`.

---

## 5. Mock API i dev rute

Za lokalni razvoj koristi se **`Notifier.MockApi`**, ASP.NET Core minimal API koji glumi server i vraća istu JSON strukturu kao pravi servis. Podrazumevano vraća `itemIds: [301]` i `targetUrl: http://localhost:5170/licence`; na `GET /licence` služi lokalnu demo HTML stranicu (broj licenci i ID-jevi) koju otvara klik na notifikaciju, umesto `example.com` placeholdera.

Mock treba da radi pre pokretanja aplikacije:

```powershell
dotnet run --project src/Notifier.MockApi
```

Sve `/dev` rute za simulaciju (trenutno stanje, zamena ID-ja, ručno postavljanje skupa, nedostupan server, dodavanje nove licence, reset) i detalji o demo stranici su u [Notifier.MockApi README](../Notifier.MockApi/README.md).

`POST /dev/licence/add` koristi i aplikacija za zakazanu simulaciju iz menija *Test notifikacije → Više...* (vidi §6.9): posle zadatog broja minuta i sekundi aplikacija pozove ovu rutu (samo ako je `BaseUrl` localhost), odmah uradi proveru i prikaže toast za novu licencu. Ako je uključeno „Ponavljaj“, to radi svakih N; *Zaustavi zakazano* prekida simulaciju.

---

## 6. Kako radi

### 6.1 Pokretanje i single instance
`Program.Main` uzima mutex (`Local\LicenceNotifier`) da spreči duplo pokretanje, učitava podešavanja i pravi tray ikonicu. Aplikacija nema glavni prozor; samo tray ikonicu i meni.

### 6.2 Polling loop
`TrayApplicationContext.PollingLoopAsync` odmah radi prvu proveru, pa čeka izračunati interval. Kad se sačuvaju podešavanja, posle sleep/resume-a ili vraćanja mreže, čekanje se prekida (`_delayCts.Cancel()`) i provera kreće odmah.

- **Pauza:** kad je uključena, loop stoji i čeka; *Osveži sada* i dalje radi ručno.
- **Backoff:** kad server nije dostupan, interval se množi (2×, 4×, 8×), a uspešna provera ga resetuje.
- **Jitter:** ±10% na interval da više klijenata ne udara server u istom trenutku.

### 6.3 Provera i validacija odgovora
`NotificationApiClient` radi `GET {BaseUrl}/api/notifications/licence` sa timeout-om 10 s. Odgovor je ograničen na **1 MB** (proverava se `Content-Length` i stream čitanje), a payload se validira: `count >= 0`, najviše 10.000 `itemIds`, i ne sme `count > 0` uz prazan `itemIds`. Ako se URL promeni dok je zahtev u toku, zastareo rezultat se ignoriše.

### 6.4 Detekcija novih stavki
`ChangeDetector`:
- prva provera je **baseline** → ništa se ne prijavljuje;
- svaka sledeća: `newIds = currentIds − previousIds` (HashSet diff);
- zato radi i scenario `3 → 3` (`#301` otišao, `#302` došao → javlja se `#302`), a iste stavke se ne ponavljaju.

### 6.5 Notifikacija i klik
Ako ima novih ID-jeva, prikazuje se prava **Windows toast notifikacija** (`CommunityToolkit.WinUI.Notifications`, vidljiva u Windows Notifications / Action Center): „Novih licenci kojima danas ističe važnost: N (ukupno M).“. Toast ima dugmiće **Otvori**, **Utišaj 1h** i **Pauziraj provere** / **Nastavi provere**; klik na telo ili „Otvori“ aktivira aplikaciju preko `ToastNotificationManagerCompat.OnActivated`, parsira argumente i otvara `targetUrl` preko `Process.Start` (samo `http`/`https`). Ako je u Podešavanjima isključeno „Prikazuj notifikacije“, toast se ne šalje (samo se upiše u log); ako toast iz nekog razloga ne uspe, fallback je `NotifyIcon.ShowBalloonTip`. U quiet hours toast je bez zvuka (test notifikacije i dalje poštuju samo „Zvuk notifikacija“).

### 6.6 Prelazak datuma
U ponoć se kriterijum „danas ističe“ promeni, pa bi običan diff prijavio lažne „nove“ stavke. Zato `DateRolloverWatcher` na prelasku dana poziva `ChangeDetector.Reset()`: prva provera novog dana je tiha, bez notifikacije; sve što stvarno dođe kasnije tokom dana se normalno javlja.

### 6.7 Nedostupan server i druge greške
- `HttpRequestException`, timeout, `5xx`/`408`/`429` → `ServerUnavailable`;
- `4xx` (osim 408/429), neispravan JSON, prevelik/nekonzistentan odgovor → `Error`.

U oba slučaja: nema notifikacije, ne briše se prethodni skup, meni pokazuje status i stavku „Greška: …“ sa kratkim opisom (ceo tekst je u tooltip-u), ikonica je siva `!`; kad se server vrati, detekcija nastavlja od poslednjeg uspešnog stanja.

### 6.8 Podešavanja
- **URL** servisa i **interval** (unos kroz sate, minute i sekunde; od 5 sekundi do 24 sata; u JSON-u se čuva kao `IntervalSeconds`): čuvaju se u `%AppData%\LicenceNotifier\settings.json`.
- **Auto-start** (podrazumevano uključeno): checkbox upisuje/briše `LicenceNotifier` u `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` = `"…\LicenceNotifier.exe"` (bez admin prava). Usklađuje se i na startu aplikacije.
- **Jutarnji pregled** (podrazumevano uključeno): opciono, može da se isključi u Podešavanjima.
- **Prikazuj notifikacije (Windows toast)** (podrazumevano uključeno): kad se isključi, nijedna notifikacija se ne šalje u Windows (nove licence, jutarnji pregled, test), a postojeće notifikacije ove aplikacije se brišu iz Action Center-a. Provere, broj i ikonica rade normalno.
- **Zvuk notifikacija (Windows toast)** (podrazumevano uključeno): kad se isključi, toast se šalje kao tih (`ToastAudio.Silent = true`).
- **Ne uznemiravaj (quiet hours)** (podrazumevano isključeno): opseg `HH:mm`–`HH:mm`, može preko ponoći (npr. `22:00`–`07:00`). U tom opsegu toast je bez zvuka; notifikacije se i dalje prikazuju.
- **Proveri vezu**: dugme u Podešavanjima odmah poziva `GET /api/notifications/licence` sa unetim URL-om (bez čuvanja) i prikaže broj licenci ili grešku. **Podrazumevano** vraća default vrednosti u formu, a primenjuju se tek klikom na „Sačuvaj“.
- **Upozorenje za HTTP**: ako je `BaseUrl` `http://` ka ne-lokalnom hostu, pri čuvanju podešavanja izlazi upozorenje (može da se nastavi); isto se beleži u logu, kao i kod otvaranja takvog `targetUrl`-a. URL sa korisničkim imenom/lozinkom, query-jem ili fragmentom (`#`) se ne prihvata.
- **Isključi notifikacije (trajno)** u podmeniju „Utišaj notifikacije“: ista stvar kao checkbox u Podešavanjima (menja `NotificationsEnabled` u `settings.json`, briše Windows notifikacije); **Uključi notifikacije (trajno)** ih vraća (i skida privremeno utišavanje). Dok su trajno isključene, u meniju piše „Notifikacije trajno isključene“.

Interval i URL **nisu** deo odgovora servera.

### 6.9 Pauza, utišavanje, test, sledeća provera
- **Pauziraj / Nastavi provere**: checkable stavka menija; pauza zaustavlja automatski polling, ikonica je siva `II`, status „Provere pauzirane“. Stanje pauze se čuva u `state.json` i preživljava restart.
- **Utišaj notifikacije**: 15 min, 30 min, 1, 2, 4, 8 sati ili **Prilagođeno...** (unos dana, sati i minuta odjednom, do 365 dana). Dok je utišano, preskaču se toastovi i jutarnji pregled, ali provere, broj i ikonica rade normalno. U meniju piše „Notifikacije utišane do HH:mm“ (ili `dd.MM. HH:mm` ako je drugi dan). Utišavanje se čuva u `state.json` i preživljava restart; istekom roka se automatski briše.
- **Toast akcije**: „Utišaj 1h“ odmah utišava notifikacije na sat vremena, a „Pauziraj provere“ / „Nastavi provere“ menja stanje pauze bez otvaranja menija. Akcije se obrađuju i kad se toast klikne dok aplikacija nije pokrenuta.
- **Test notifikacije**: podmeni sa 1 / 5 / 10 notifikacija, „Prilagođeno...“ (1-50), „Više...“ i „Zaustavi zakazano“. Prve stavke šalju više Windows toastova redom („Test notifikacija i/N: sve radi.“), svaki sa jedinstvenim Tag-om da svi ostanu u Action Center-u; radi i kad je utišano.
- **Više... (zakazana nova licenca)**: dijalog sa poljima Minuta i Sekundi i opcijom „Ponavljaj“. Kad istekne vreme, aplikacija pozove mock `POST /dev/licence/add` (samo ako je `BaseUrl` localhost), odmah uradi proveru i prikaže pravi toast „Novih licenci… 1“. Dok je zakazano, u meniju stoji status sa odbrojavanjem („Nova licenca za 00:42“) ili „Nova licenca: ponavlja se svakih …“, a „Zaustavi zakazano“ prekida i jednokratno i ponavljanje.
- **Notifikacije (N)**: podmeni u tray meniju sa istorijom poslatih notifikacija (najnovije prve, do 50): vreme, tekst i klik koji otvara `targetUrl`; sadrži i „Očisti istoriju“. Istorija se čuva u `%AppData%\LicenceNotifier\history.json` i preživljava restart. Tu se vide i sve test notifikacije, ne samo u Windows Action Center-u.
- **Sledeća provera**: „Sledeća provera: HH:mm:ss“ ili „pauzirano“.
- **Otvori stranicu licenci**: omogućeno je samo kada je `targetUrl` validan; prazan ili nevažeći URL se briše iz memorije (i kada se promeni `BaseUrl`).
- **Otvori Windows obaveštenja**: otvara Windows stranicu obaveštenja (`ms-settings:notifications`). Ako Windows potisne toast (Focus Assist, isključene notifikacije), aplikacija to ne može pouzdano da detektuje, pa je ovo najbrži put da se proveri sistemsko podešavanje.

### 6.10 Jutarnji pregled
Ako je uključen: najviše jednom dnevno, na prvoj uspešnoj proveri posle 08:00 prikaže „Jutarnji pregled: danas ističe licenci: N.“. Ako ta provera već ima novih stavki, ide normalna notifikacija umesto pregleda. Dan se označava kao „prikazan“ samo ako je toast zaista poslat (ne i kad su notifikacije isključene/utišane) i pamti se u `state.json`, pa se pregled ne ponavlja ni posle restarta aplikacije istog dana.

### 6.11 Ikonica
`TrayIconFactory` crta **zaobljenu pločicu u boji sa belim ključem preko gornjeg dela i velikim belim brojem ispod**: **0 = zelena**, **1-9 = narandžasta**, **10+ = crvena**. Greška = siva pločica sa `!`; pauza = siva pločica sa `II`. Tako su i ključ i broj vidljivi na maloj ikonici, a ikonica se razlikuje od običnih krugova sa brojem. Ikonica se kešira i ponovo crta samo kad se promeni broj ili stanje; tooltip je „Licence Notifier: N (ističe danas)“, a meni na vrhu ima naslov „Licence Notifier“.

### 6.12 Log
`AppLog` upisuje u `%AppData%\LicenceNotifier\logs\licence-notifier.log` (rotacija na 1 MB, `.old`). Linije sadrže vreme, status, `count`, `new` i error poruku, bez osetljivih podataka. Meni „Otvori log“ otvara fajl.

### 6.13 Izlazak
*Izlaz* otkazuje `CancellationToken`, prekida in-flight HTTP zahtev i sačeka polling loop najviše 2 sekunde pre gašenja.

---

## 7. Fajlovi na disku

```
%AppData%\LicenceNotifier\settings.json   # podešavanja
%AppData%\LicenceNotifier\state.json      # stanje (jutarnji pregled, pauza, utišavanje do)
%AppData%\LicenceNotifier\history.json    # istorija notifikacija (poslednjih 50)
%AppData%\LicenceNotifier\logs\licence-notifier.log      # log
%AppData%\LicenceNotifier\logs\licence-notifier.log.old  # rotirani log
HKCU\Software\Microsoft\Windows\CurrentVersion\Run\LicenceNotifier  # samo ako je auto-start uključen
```

Primer `settings.json`:

```json
{
  "BaseUrl": "http://localhost:5170",
  "IntervalSeconds": 60,
  "StartWithWindows": true,
  "MorningSummaryEnabled": true,
  "NotificationsEnabled": true,
  "SoundEnabled": true,
  "QuietHoursEnabled": false,
  "QuietHoursStartMinutes": 1320,
  "QuietHoursEndMinutes": 420
}
```

---

## 8. Pokretanje

Preduslov: Windows + .NET 10 SDK (LTS).

```powershell
# 1) mock server (mora da radi)
dotnet run --project src/Notifier.MockApi

# 2) aplikacija (novi terminal)
dotnet run --project src/Notifier.Licence
```

Ili direktno izgrađen `.exe` (bez konzole):

```
src\Notifier.Licence\bin\Debug\net10.0-windows10.0.19041.0\LicenceNotifier.exe
```

Build i testovi:

```powershell
dotnet build Notifier.sln
dotnet test tests\Notifier.Licence.Tests\Notifier.Licence.Tests.csproj
```

Testovi pokrivaju `ChangeDetector`, `DateRolloverWatcher`, `MorningSummaryPolicy`, `QuietHoursPolicy`, `UrlPolicy`, `InputValidation`, `AppVersion`, `NotificationHistory`, `AppStateStore`, `SettingsStore`, `NotificationApiClient` i Licence deo `MockApi`-ja (`LicenceState`, `LicencePage`).

### Release: jedan `.exe` za deljenje

Za korisnike koji nemaju instaliran .NET pravi se self-contained single-file Release build (jedan `LicenceNotifier.exe` od ~74 MB, radi na Windows 10/11 bez instalacije):

```powershell
dotnet publish src\Notifier.Licence\Notifier.Licence.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=none `
  -o publish\win-x64
```

Rezultat je jedan fajl: `publish\win-x64\LicenceNotifier.exe` (`publish/` je u `.gitignore`, ne komituje se).

- Na GitHub-u se napravi **Release** (npr. tag `v1.0.0`) i na njega se uploaduje `LicenceNotifier.exe`; u README se doda link za download.
- `.exe` ima metadata: proizvod/opis „Licence Notifier“, autor „Dusan Slankamenac“, verzija `1.0.0`, ikonicu `Assets/app.ico`; u Task Manageru se prikazuje kao „Licence Notifier“.
- Napomena: podrazumevani `BaseUrl` je `http://localhost:5170` (mock, koji se ne deli). Na tuđem računaru se u Podešavanjima upiše prava adresa servisa.
- Nepotpisan `.exe` može da izazove SmartScreen upozorenje; potpisivanje koda zahteva sertifikat.

---

## 9. Ručno testiranje

1. Pokreni mock i aplikaciju → u tray-u (strelica pored sata) pojavi se narandžasta ikonica sa `1`; meni kaže „Broj licenci: 1“.
2. **Nova stavka, isti broj:** `POST /dev/licence/replace?remove=301&add=302` → sačekaj proveru ili *Osveži sada* → toast „Novih licenci… 1 (ukupno 1)“. Klik otvara `http://localhost:5170/licence` (lokalnu demo stranicu sa brojem i ID-jevima). Ponovi *Osveži sada* → nema nove notifikacije.
3. **Dodavanje:** `POST /dev/licence/set` sa `{"itemIds":[302,303]}` → toast za 1 novu, broj u tray-u postaje 2.
4. **Podešavanja:** meni → *Podešavanja...*; nevalidan URL/interval se odbijaju; interval 0 sati, 0 minuta, 10 sekundi i URL `http://localhost:5999` → ikonica siva `!`, „Server nedostupan“; vrati URL na `http://localhost:5170` → oporavak.
5. **Server down:** `POST /dev/licence/availability?available=false` → „Server nedostupan“ bez lažnih notifikacija; `?available=true` → nastavlja.
6. **Promena datuma:** logika je u `DateRolloverWatcher` + `ChangeDetector.Reset()` (prva provera novog dana je tiha); za pravi test ostavi aplikaciju preko noći ili privremeno pomeri sistemski datum.
7. **Perzistencija:** *Izlaz* pa ponovo pokreni → podešavanja su zapamćena.
8. **Auto-start:** *Podešavanja...* → uključi „Pokreni automatski sa Windows-om“ → u Registry Editoru se pojavi `LicenceNotifier` = `"C:\...\LicenceNotifier.exe"`; isključi → nestane.
9. **Pauza / test / sledeća provera:** *Pauziraj provere* → ikonica siva `II`, „Sledeća provera: pauzirano“; *Test notifikacije → 10 notifikacija* prikaže 10 toastova u Action Center-u i meni „Notifikacije (10)“ ih sve izlista (log beleži svaki); *Nastavi provere* odmah radi proveru.
10. **Utišavanje:** *Utišaj notifikacije → 30 minuta* (ili *Prilagođeno...* → npr. 1 dan 2 sata 30 minuta) → u meniju piše „Notifikacije utišane do HH:mm“; novi ID ne pravi toast, ali broj/ikona se ažuriraju; *Uključi notifikacije (trajno)* vraća toastove.
11. **Boje ikonice:** sa mock-om postavi 0 stavki (`/dev/licence/set` sa `{"itemIds":[]}`) → zelena; 5 stavki → narandžasta; 10+ → crvena.
12. **Jutarnji pregled:** uključi checkbox u Podešavanjima, sačekaj proveru posle 08:00 (ili pomeri sistemski sat) → toast „Danas ističe licenci: N.“ jednom dnevno.
13. **Log:** meni → *Otvori log* → fajl sadrži linije tipa `OK count=1 new=0` ili `ServerUnavailable error=...`.
14. **Isključivanje notifikacija:** u meniju *Utišaj notifikacije → Isključi notifikacije (trajno)* (ili u Podešavanjima isključi „Prikazuj notifikacije (Windows toast)“) → postojeće notifikacije nestanu iz Windows Action Center-a, u meniju piše „Notifikacije trajno isključene“; novi ID i *Test notifikacije* ne prikazuju toast (test javi da su isključene), a u logu piše da je toast preskočen. *Uključi notifikacije (trajno)* ih vraća.
15. **Zakazana nova licenca:** *Test notifikacije → Više...* → npr. 0 minuta, 10 sekundi → posle 10 s mock dobije novu licencu, aplikacija odmah prikaže toast „Novih licenci… 1“ i broj u tray-u se poveća. Sa uključenim „Ponavljaj“ ponavlja se; *Test notifikacije → Zaustavi zakazano* prekida.
16. **Zvuk / upozorenje / onboarding / o aplikaciji:** u Podešavanjima isključi „Zvuk notifikacija“ → toast je tih; upiši `http://example.com` kao URL → pri čuvanju izlazi upozorenje (može da se nastavi); ako nijedna provera nije uspela, u meniju se pojavi „Server nedostupan: otvori Podešavanja...“; *O aplikaciji...* prikazuje naziv, verziju i autora.
17. **Istorija posle restarta:** pošalji test notifikaciju, izađi i ponovo pokreni aplikaciju → *Notifikacije (N)* i dalje sadrži prethodne stavke (`history.json`).

---

## 10. Ograničenja i napomene

- MiniBiz i ZK Notifier su odvojene aplikacije u istom repou; API ugovor za njih je isti, sa svojim endpointima (`/api/notifications/minibiz`, `/api/notifications/zk`). Pregled svih projekata je u [root README](../../README.md).
- Test projekat `tests/Notifier.Licence.Tests` pokriva Licence logiku i Licence mock; UI dijalog i same Windows toast notifikacije se proveravaju ručno (sekcija 9).
- `http` je dozvoljen pored `https` (zbog lokalnog mock-a), ali za ne-lokalni host se prikazuje upozorenje.
- Jutarnji pregled, pauza i utišavanje se pamte u `state.json` (preživljavaju restart); istorija notifikacija se čuva u `history.json`.
