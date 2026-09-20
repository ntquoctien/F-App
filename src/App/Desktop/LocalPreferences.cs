using System.Text.Json;
using FarmDoku.Generator.Application;

namespace FarmDoku.Generator.Desktop;

public sealed class LocalPreferences
{
    public string Workspace { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "FarmDokuWorkspace");
    public GeneratorSettings Settings { get; set; } = new();
    public string[] CustomRegionColors { get; set; } = [];
    public static string Folder
    {
        get
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "--visual-check") >= 0)
            {
                var output = Array.IndexOf(args, "--output");
                if (output >= 0 && output + 1 < args.Length)
                    return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(args[output + 1]))!, "preferences");
            }
            var i = Array.IndexOf(args, "--smoke");
            return i >= 0 && i + 1 < args.Length ? Path.Combine(Path.GetFullPath(args[i + 1]), "preferences") :
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FarmDoku", "Generator");
        }
    }
    public static LocalPreferences Load()
    {
        var path = Path.Combine(Folder, "settings.json");
        if (!File.Exists(path)) return new();
        try { return JsonSerializer.Deserialize<LocalPreferences>(File.ReadAllText(path)) ?? new(); }
        catch (Exception ex) { Log("Settings could not be read: " + ex); return new(); }
    }
    public void Save()
    {
        Directory.CreateDirectory(Folder); var temp = Path.Combine(Folder, "settings.tmp");
        File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, Path.Combine(Folder, "settings.json"), true);
    }
    public static void Log(string message)
    {
        try { Directory.CreateDirectory(Folder); File.AppendAllText(Path.Combine(Folder, "generator.log"), DateTimeOffset.UtcNow.ToString("O") + " " + message + Environment.NewLine); }
        catch { /* Logging failure must not affect generation or committed documents. */ }
    }
}
