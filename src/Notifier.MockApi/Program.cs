using Notifier.MockApi;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<LicenceState>();

var app = builder.Build();

app.MapGet("/", () => Results.Ok(new
{
    name = "Notifier Mock API",
    endpoints = new[]
    {
        "GET /api/notifications/licence",
        "GET /licence                        (lokalna demo HTML stranica za targetUrl)",
        "GET /api/notifications/zk",
        "GET /zk                             (demo stranica)",
        "GET /api/notifications/minibiz",
        "GET /minibiz                        (demo stranica sa dugmadima za simulaciju)"
    },
    dev = new[]
    {
        "GET  /dev/licence/state",
        "POST /dev/licence/set            body: { \"itemIds\": [301,302], \"targetUrl\": \"https://...\" }",
        "POST /dev/licence/replace?remove=301&add=302",
        "POST /dev/licence/add                              (dodaje jednu novu licencu, max+1)",
        "POST /dev/licence/availability?available=false",
        "POST /dev/reset                                    (samo licence)",
        "GET  /dev/zk/state",
        "POST /dev/zk/add, /dev/zk/remove?id=101, /dev/zk/next-day",
        "POST /dev/zk/availability?available=false, /dev/zk/reset",
        "GET  /dev/minibiz/state",
        "POST /dev/minibiz/add, /dev/minibiz/resolve?id=201",
        "POST /dev/minibiz/replace?remove=201&add=204",
        "POST /dev/minibiz/availability?available=false, /dev/minibiz/reset"
    }
}));

// --- Lokalna demo stranica koju otvara klik na notifikaciju (targetUrl) ---
app.MapGet("/licence", (LicenceState state) =>
{
    var snapshot = state.Get();
    var refreshSeconds = ClientSettingsReader.GetRefreshIntervalSeconds();
    return Results.Content(LicencePage.Build(snapshot, refreshSeconds), "text/html; charset=utf-8");
});

// --- Zajednicki API ugovor (Licence deo) ---
app.MapGet("/api/notifications/licence", (LicenceState state) =>
{
    var snapshot = state.Get();

    if (!snapshot.Available)
        return Results.Json(new { error = "Servis je privremeno nedostupan (simulacija)." }, statusCode: 503);

    return Results.Ok(new NotificationResponse(
        snapshot.ItemIds.Count,
        snapshot.ItemIds,
        snapshot.TargetUrl));
});

// --- Dev rute za simulaciju (nisu deo ugovora) ---
app.MapGet("/dev/licence/state", (LicenceState state) =>
{
    var snapshot = state.Get();
    return Results.Ok(new
    {
        available = snapshot.Available,
        count = snapshot.ItemIds.Count,
        itemIds = snapshot.ItemIds,
        targetUrl = snapshot.TargetUrl
    });
});

// Dodaje jednu novu licencu (sledeći ID) - koristi ga i aplikacija za zakazanu simulaciju.
app.MapPost("/dev/licence/add", (LicenceState state) =>
{
    var added = state.AddNextItem();
    var snapshot = state.Get();
    return Results.Ok(new
    {
        added,
        count = snapshot.ItemIds.Count,
        itemIds = snapshot.ItemIds,
        targetUrl = snapshot.TargetUrl
    });
});

app.MapPost("/dev/licence/set", (SetRequest? request, LicenceState state) =>
{
    if (request is null || (request.ItemIds is null && request.TargetUrl is null))
        return Results.BadRequest(new { error = "Posalji bar itemIds ili targetUrl." });

    state.Set(request.ItemIds, request.TargetUrl);
    var snapshot = state.Get();
    return Results.Ok(new
    {
        count = snapshot.ItemIds.Count,
        itemIds = snapshot.ItemIds,
        targetUrl = snapshot.TargetUrl
    });
});

app.MapPost("/dev/licence/replace", (long remove, long add, LicenceState state) =>
{
    var result = state.Replace(remove, add);
    return result switch
    {
        ReplaceResult.Ok => Results.Ok(new
        {
            removed = remove,
            added = add,
            state = state.Get()
        }),
        ReplaceResult.ItemNotFound => Results.Conflict(new { error = $"Stavka {remove} ne postoji u skupu." }),
        ReplaceResult.ItemAlreadyExists => Results.Conflict(new { error = $"Stavka {add} vec postoji u skupu." }),
        _ => Results.BadRequest(new { error = "remove i add moraju biti razliciti." })
    };
});

app.MapPost("/dev/licence/availability", (bool available, LicenceState state) =>
{
    state.SetAvailability(available);
    return Results.Ok(new { available });
});

app.MapPost("/dev/reset", (LicenceState state) =>
{
    state.Reset();
    return Results.Ok(new { reset = true });
});

app.MapZkEndpoints();
app.MapMiniBizEndpoints();

app.Run();

public sealed record NotificationResponse(int Count, IReadOnlyList<long> ItemIds, string TargetUrl);

public sealed record SetRequest(IReadOnlyList<long>? ItemIds, string? TargetUrl);
