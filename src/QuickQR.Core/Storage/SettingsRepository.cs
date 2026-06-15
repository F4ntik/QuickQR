using QuickQR.Core.Models;

namespace QuickQR.Core.Storage;

public sealed class SettingsRepository
{
    private readonly JsonStorageService _storage;
    private readonly AppDataPaths _paths;

    public SettingsRepository(JsonStorageService storage, AppDataPaths paths)
    {
        _storage = storage;
        _paths = paths;
    }

    public Task<AppSettings> LoadAsync(CancellationToken cancellationToken = default)
    {
        return _storage.LoadAsync(_paths.SettingsPath, new AppSettings(), cancellationToken);
    }

    public Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        return _storage.SaveAsync(_paths.SettingsPath, settings, cancellationToken);
    }
}
