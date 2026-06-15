namespace QuickQR.Core.Storage;

public sealed class AppDataPaths
{
    public AppDataPaths(string? root = null)
    {
        Root = root ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "QuickQR");
    }

    public string Root { get; }
    public string SettingsPath => Path.Combine(Root, "settings.json");
    public string HistoryPath => Path.Combine(Root, "history.json");
    public string TemplatesPath => Path.Combine(Root, "templates.json");
}
