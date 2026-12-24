namespace Notifier.MockApi;

/// <summary>
/// Demo stranica na /minibiz. Dugmad pozivaju /dev/minibiz rute, pa se ceo tok
/// (nova faktura, obrada, ispad servera) može probati bez PowerShell-a.
/// </summary>
public static class MiniBizPage
{
    public static string Build(MiniBizSnapshot snapshot)
    {
        var items = string.Concat(snapshot.ItemIds.Select(id => $"""
            <li>
              <span>Faktura #{id}</span>
              <button data-post="/dev/minibiz/resolve?id={id}">Prihvati</button>
              <button data-post="/dev/minibiz/resolve?id={id}">Odbij</button>
            </li>
            """));

        var list = snapshot.ItemIds.Count == 0
            ? "<p>Nema faktura koje čekaju odluku.</p>"
            : $"<ul>{items}</ul>";

        var availability = snapshot.Available
            ? """<button data-post="/dev/minibiz/availability?available=false">Simuliraj ispad servera</button>"""
            : """<button data-post="/dev/minibiz/availability?available=true">Vrati server</button>""";

        var offline = snapshot.Available
            ? string.Empty
            : """<p class="offline">Simuliran ispad: endpoint vraća 503.</p>""";

        return $$"""
            <!doctype html>
            <html lang="sr-Latn">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <title>MiniBiz demo</title>
              <style>
                body { font-family: "Segoe UI", system-ui, sans-serif; max-width: 560px; margin: 48px auto; padding: 0 24px; color: #1e293b; }
                h1 { font-size: 24px; }
                ul { list-style: none; padding: 0; }
                li { display: flex; gap: 8px; align-items: center; padding: 10px 0; border-bottom: 1px solid #e2e8f0; }
                li span { flex: 1; }
                button { font: inherit; padding: 6px 12px; border: 1px solid #94a3b8; border-radius: 6px; background: #fff; cursor: pointer; }
                button:hover { background: #f1f5f9; }
                .offline { color: #b91c1c; }
                .note { color: #64748b; font-size: 14px; }
              </style>
            </head>
            <body>
              <h1>Fakture koje čekaju odluku: {{snapshot.ItemIds.Count}}</h1>
              {{offline}}
              {{list}}
              <p>
                <button data-post="/dev/minibiz/add">Dodaj novu fakturu</button>
                {{availability}}
              </p>
              <p class="note">Demo stranica mock servera. Podaci su u memoriji i nestaju kad se server ugasi.</p>
              <script>
                document.querySelectorAll('[data-post]').forEach(button =>
                  button.addEventListener('click', async () => {
                    await fetch(button.dataset.post, { method: 'POST' });
                    location.reload();
                  }));
              </script>
            </body>
            </html>
            """;
    }
}
