using QuickQR.Core.Models;

namespace QuickQR.Core.Storage;

public sealed class TemplateRepository
{
    private readonly JsonStorageService _storage;
    private readonly AppDataPaths _paths;

    public TemplateRepository(JsonStorageService storage, AppDataPaths paths)
    {
        _storage = storage;
        _paths = paths;
    }

    public Task<List<QrTemplate>> LoadAsync(CancellationToken cancellationToken = default)
    {
        return _storage.LoadAsync(_paths.TemplatesPath, new List<QrTemplate>(), cancellationToken);
    }

    public Task SaveAsync(List<QrTemplate> templates, CancellationToken cancellationToken = default)
    {
        return _storage.SaveAsync(_paths.TemplatesPath, templates, cancellationToken);
    }
}
