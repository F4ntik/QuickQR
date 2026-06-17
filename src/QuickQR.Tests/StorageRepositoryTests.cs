using QuickQR.Core.Models;
using QuickQR.Core.Storage;
using System.Text.Json;

namespace QuickQR.Tests;

public sealed class StorageRepositoryTests
{
    [Fact]
    public async Task Settings_load_returns_defaults_when_json_is_malformed()
    {
        var paths = CreatePaths();
        Directory.CreateDirectory(paths.Root);
        await File.WriteAllTextAsync(paths.SettingsPath, "{ invalid json");

        var repository = new SettingsRepository(new JsonStorageService(), paths);

        var settings = await repository.LoadAsync();

        Assert.Equal("Ctrl+Shift+Q", settings.Hotkey);
        Assert.True(settings.SaveHistory);
    }

    [Fact]
    public async Task History_load_returns_empty_list_when_json_is_truncated()
    {
        var paths = CreatePaths();
        Directory.CreateDirectory(paths.Root);
        await File.WriteAllTextAsync(paths.HistoryPath, "[{\"payload\":\"unfinished\"");

        var repository = new HistoryRepository(new JsonStorageService(), paths);

        var history = await repository.LoadAsync();

        Assert.Empty(history);
    }

    [Fact]
    public async Task Load_uses_backup_when_primary_json_is_malformed()
    {
        var paths = CreatePaths();
        Directory.CreateDirectory(paths.Root);
        await File.WriteAllTextAsync(paths.SettingsPath, "{ broken");
        await File.WriteAllTextAsync(
            paths.SettingsPath + ".bak",
            JsonSerializer.Serialize(new AppSettings { Hotkey = "Ctrl+Alt+F12" }));

        var repository = new SettingsRepository(new JsonStorageService(), paths);

        var settings = await repository.LoadAsync();

        Assert.Equal("Ctrl+Alt+F12", settings.Hotkey);
    }

    [Fact]
    public async Task Save_creates_backup_and_does_not_leave_fixed_temp_file()
    {
        var paths = CreatePaths();
        var repository = new SettingsRepository(new JsonStorageService(), paths);

        await repository.SaveAsync(new AppSettings { Hotkey = "Ctrl+Alt+F10" });
        await repository.SaveAsync(new AppSettings { Hotkey = "Ctrl+Alt+F11" });

        Assert.True(File.Exists(paths.SettingsPath));
        Assert.True(File.Exists(paths.SettingsPath + ".bak"));
        Assert.False(File.Exists(paths.SettingsPath + ".tmp"));

        var loaded = await repository.LoadAsync();
        Assert.Equal("Ctrl+Alt+F11", loaded.Hotkey);
    }

    [Fact]
    public async Task Concurrent_history_adds_do_not_lose_updates()
    {
        var paths = CreatePaths();
        var repository = new HistoryRepository(new JsonStorageService(), paths);

        var tasks = Enumerable.Range(0, 40)
            .Select(index => repository.AddAsync(
                new QrHistoryItem
                {
                    Type = QrPayloadType.Text,
                    DisplayName = $"Item {index}",
                    SourceText = $"source {index}",
                    Payload = $"payload {index}"
                },
                maxItems: 100))
            .ToArray();

        await Task.WhenAll(tasks);

        var history = await repository.LoadAsync();

        Assert.Equal(40, history.Count);
        Assert.Equal(40, history.Select(item => item.Payload).Distinct().Count());
    }

    [Fact]
    public async Task Delete_removes_only_matching_history_item()
    {
        var paths = CreatePaths();
        var repository = new HistoryRepository(new JsonStorageService(), paths);
        var removedId = Guid.NewGuid();
        var keptId = Guid.NewGuid();

        await repository.SaveAsync(
            [
                new QrHistoryItem
                {
                    Id = removedId,
                    Type = QrPayloadType.Text,
                    DisplayName = "Remove",
                    Payload = "remove"
                },
                new QrHistoryItem
                {
                    Id = keptId,
                    Type = QrPayloadType.Url,
                    DisplayName = "Keep",
                    Payload = "https://example.com"
                }
            ]);

        await repository.DeleteAsync(removedId);

        var history = await repository.LoadAsync();

        var item = Assert.Single(history);
        Assert.Equal(keptId, item.Id);
        Assert.Equal("https://example.com", item.Payload);
    }

    private static AppDataPaths CreatePaths()
    {
        return new AppDataPaths(Path.Combine(Path.GetTempPath(), "QuickQR.Tests", Guid.NewGuid().ToString("N")));
    }
}
