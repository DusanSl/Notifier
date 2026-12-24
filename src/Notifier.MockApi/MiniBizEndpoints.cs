namespace Notifier.MockApi;

public static class MiniBizEndpoints
{
    private const string TargetUrl = "http://localhost:5170/minibiz";

    public static void MapMiniBizEndpoints(this IEndpointRouteBuilder app)
    {
        var state = new MiniBizState();

        // --- Zajednički API ugovor (MiniBiz deo) ---
        app.MapGet("/api/notifications/minibiz", () =>
        {
            var snapshot = state.Get();

            if (!snapshot.Available)
                return Results.Json(new { error = "Servis je privremeno nedostupan (simulacija)." }, statusCode: 503);

            return Results.Ok(new NotificationResponse(snapshot.ItemIds.Count, snapshot.ItemIds, TargetUrl));
        });

        // --- Demo stranica koju otvara klik na obaveštenje (targetUrl) ---
        app.MapGet("/minibiz", () => Results.Content(MiniBizPage.Build(state.Get()), "text/html; charset=utf-8"));

        // --- Dev rute za simulaciju (nisu deo ugovora) ---
        app.MapGet("/dev/minibiz/state", () => Results.Ok(state.Get()));

        app.MapPost("/dev/minibiz/add", () =>
        {
            state.Add();
            return Results.Ok(state.Get());
        });

        app.MapPost("/dev/minibiz/resolve", (long id) =>
            state.Resolve(id)
                ? Results.Ok(state.Get())
                : Results.NotFound(new { error = $"Faktura {id} ne čeka obradu." }));

        app.MapPost("/dev/minibiz/replace", (long remove, long add) => state.Replace(remove, add) switch
        {
            ReplaceResult.Ok => Results.Ok(state.Get()),
            ReplaceResult.ItemNotFound => Results.Conflict(new { error = $"Faktura {remove} ne čeka obradu." }),
            ReplaceResult.ItemAlreadyExists => Results.Conflict(new { error = $"Faktura {add} već čeka obradu." }),
            _ => Results.BadRequest(new { error = "remove i add moraju biti različiti." })
        });

        app.MapPost("/dev/minibiz/availability", (bool available) =>
        {
            state.SetAvailability(available);
            return Results.Ok(state.Get());
        });

        app.MapPost("/dev/minibiz/reset", () =>
        {
            state.Reset();
            return Results.Ok(state.Get());
        });
    }
}
