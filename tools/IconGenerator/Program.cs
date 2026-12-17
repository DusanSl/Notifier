using Notifier.Licence.Tray;

namespace IconGenerator;

internal static class Program
{
    private static int Main(string[] args)
    {
        var outputPath = args.Length > 0
            ? Path.GetFullPath(args[0])
            : FindDefaultOutputPath();

        var bytes = IconFile.Create(TrayIconState.Initial);
        var directory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        File.WriteAllBytes(outputPath, bytes);
        Console.WriteLine(
            $"Upisano: {outputPath} ({bytes.Length} bajtova, {IconFile.ProjectIconSizes.Count} veličina)");
        return 0;
    }

    private static string FindDefaultOutputPath()
    {
        foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "Notifier.sln")))
                {
                    return Path.Combine(
                        dir.FullName,
                        "src",
                        "Notifier.Licence",
                        "Assets",
                        "app.ico");
                }
            }
        }

        return Path.GetFullPath(Path.Combine("src", "Notifier.Licence", "Assets", "app.ico"));
    }
}
