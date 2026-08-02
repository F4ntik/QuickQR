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
        await _storage.UpdateAsync(
            _paths.HistoryPath,
            new List<QrHistoryItem>(),
            items =>
            {
                items.RemoveAll(existing => existing.Payload == item.Payload && existing.Type == item.Type);
                items.Insert(0, item);

                return maxItems > 0 && items.Count > maxItems
                    ? items.Take(maxItems).ToList()
                    : items;
            },
            cancellationToken).ConfigureAwait(false);
    }

    public Task SaveAsync(List<QrHistoryItem> items, CancellationToken cancellationToken = default)
    {
        return _storage.SaveAsync(_paths.HistoryPath, items, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await _storage.UpdateWithoutBackupAsync(
            _paths.HistoryPath,
            new List<QrHistoryItem>(),
            items =>
            {
                items.RemoveAll(item => item.Id == id);
                return items;
            },
            cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteMatchingAsync(
        QrPayloadType type,
        string payload,
        CancellationToken cancellationToken = default)
    {
        await _storage.UpdateWithoutBackupAsync(
            _paths.HistoryPath,
            new List<QrHistoryItem>(),
            items =>
            {
                items.RemoveAll(item => item.Type == type && item.Payload == payload);
                return items;
            },
            cancellationToken).ConfigureAwait(false);
    }

    public Task ClearAsync(CancellationToken cancellationToken = default)
    {
        return _storage.SaveWithoutBackupAsync(_paths.HistoryPath, new List<QrHistoryItem>(), cancellationToken);
    }
}
