using System.Text.Encodings.Web;
using System.Text.Json;
using System.Collections.Concurrent;

namespace QuickQR.Core.Storage;

public sealed class JsonStorageService
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> FileLocks = new(StringComparer.OrdinalIgnoreCase);

    private readonly JsonSerializerOptions _options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public async Task<T> LoadAsync<T>(string path, T fallback, CancellationToken cancellationToken = default)
    {
        var fileLock = GetFileLock(path);
        await fileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await LoadUnlockedAsync(path, fallback, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            fileLock.Release();
        }
    }

    public async Task SaveAsync<T>(string path, T value, CancellationToken cancellationToken = default)
    {
        var fileLock = GetFileLock(path);
        await fileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await SaveUnlockedAsync(path, value, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            fileLock.Release();
        }
    }

    public async Task<T> UpdateAsync<T>(
        string path,
        T fallback,
        Func<T, T> update,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(update);

        var fileLock = GetFileLock(path);
        await fileLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var current = await LoadUnlockedAsync(path, fallback, cancellationToken).ConfigureAwait(false);
            var updated = update(current);
            await SaveUnlockedAsync(path, updated, cancellationToken).ConfigureAwait(false);
            return updated;
        }
        finally
        {
            fileLock.Release();
        }
    }

    private async Task<T> LoadUnlockedAsync<T>(string path, T fallback, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            return fallback;
        }

        var primary = await TryLoadFileAsync(path, fallback, cancellationToken).ConfigureAwait(false);
        if (primary.Loaded)
        {
            return primary.Value;
        }

        var backupPath = GetBackupPath(path);
        if (File.Exists(backupPath))
        {
            var backup = await TryLoadFileAsync(backupPath, fallback, cancellationToken).ConfigureAwait(false);
            if (backup.Loaded)
            {
                return backup.Value;
            }
        }

        return fallback;
    }

    private async Task SaveUnlockedAsync<T>(string path, T value, CancellationToken cancellationToken)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var tempPath = Path.Combine(
            string.IsNullOrWhiteSpace(directory) ? Directory.GetCurrentDirectory() : directory,
            $"{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");

        try
        {
            await using (var stream = new FileStream(
                tempPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.WriteThrough))
            {
                await JsonSerializer.SerializeAsync(stream, value, _options, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            if (File.Exists(path))
            {
                File.Replace(tempPath, path, GetBackupPath(path), ignoreMetadataErrors: true);
            }
            else
            {
                File.Move(tempPath, path);
            }
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    private async Task<(bool Loaded, T Value)> TryLoadFileAsync<T>(
        string path,
        T fallback,
        CancellationToken cancellationToken)
    {
        try
        {
            await using var stream = File.OpenRead(path);
            var value = await JsonSerializer.DeserializeAsync<T>(stream, _options, cancellationToken).ConfigureAwait(false);
            return value is null ? (false, fallback) : (true, value);
        }
        catch (JsonException)
        {
            return (false, fallback);
        }
        catch (NotSupportedException)
        {
            return (false, fallback);
        }
    }

    private static SemaphoreSlim GetFileLock(string path)
    {
        var fullPath = Path.GetFullPath(path);
        return FileLocks.GetOrAdd(fullPath, _ => new SemaphoreSlim(1, 1));
    }

    private static string GetBackupPath(string path)
    {
        return path + ".bak";
    }
}
