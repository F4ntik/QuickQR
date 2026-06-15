using QuickQR.Core.Models;

namespace QuickQR.Core.Storage;

public sealed class HistoryRepository
{
    private readonly JsonStorageService _storage;
    private readonly AppDataPaths _paths;

    public HistoryRepository(JsonStorageService storage, AppDataPaths paths)
    {
        _storage = storage;
        _paths = paths;
    }

    public Task<List<QrHistoryItem>> LoadAsync(CancellationToken cancellationToken = default)
    {
        return _storage.LoadAsync(_paths.HistoryPath, new List<QrHistoryItem>(), cancellationToken);
    }

    public async Task AddAsync(QrHistoryItem item, int maxItems, CancellationToken cancellationToken = default)
    {
        var items = await LoadAsync(cancellationToken).ConfigureAwait(false);
        items.RemoveAll(existing => existing.Payload == item.Payload && existing.Type == item.Type);
        items.Insert(0, item);

        if (maxItems > 0 && items.Count > maxItems)
        {
            items = items.Take(maxItems).ToList();
        }

        await SaveAsync(items, cancellationToken).ConfigureAwait(false);
    }

    public Task SaveAsync(List<QrHistoryItem> items, CancellationToken cancellationToken = default)
    {
        return _storage.SaveAsync(_paths.HistoryPath, items, cancellationToken);
    }

    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        return SaveAsync(new List<QrHistoryItem>(), cancellationToken);
    }
}
