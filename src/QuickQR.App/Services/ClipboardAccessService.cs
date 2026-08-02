using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;
using Clipboard = System.Windows.Clipboard;

namespace QuickQR.App.Services;

public sealed class ClipboardAccessService
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(25);

    public Task<ClipboardAccessResult<bool>> TrySetTextAsync(string value, CancellationToken cancellationToken = default) =>
        TryExecuteAsync(() =>
        {
            Clipboard.SetText(value);
            return true;
        }, cancellationToken);

    public Task<ClipboardAccessResult<bool>> TrySetImageAsync(BitmapSource value, CancellationToken cancellationToken = default) =>
        TryExecuteAsync(() =>
        {
            Clipboard.SetImage(value);
            return true;
        }, cancellationToken);

    public Task<ClipboardAccessResult<string?>> TryGetTextAsync(CancellationToken cancellationToken = default) =>
        TryExecuteAsync(() => Clipboard.ContainsText() ? Clipboard.GetText() : null, cancellationToken);

    private static async Task<ClipboardAccessResult<T>> TryExecuteAsync<T>(Func<T> action, CancellationToken cancellationToken)
    {
        return await ExecuteWithRetryAsync(action, Task.Delay, cancellationToken).ConfigureAwait(true);
    }

    internal static async Task<ClipboardAccessResult<T>> ExecuteWithRetryAsync<T>(
        Func<T> action,
        Func<TimeSpan, CancellationToken, Task> delayAsync,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(action);
        ArgumentNullException.ThrowIfNull(delayAsync);

        const int attempts = 4;
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return new ClipboardAccessResult<T>(true, action(), null);
            }
            catch (COMException) when (attempt < attempts)
            {
                await delayAsync(RetryDelay, cancellationToken).ConfigureAwait(true);
            }
            catch (ExternalException) when (attempt < attempts)
            {
                await delayAsync(RetryDelay, cancellationToken).ConfigureAwait(true);
            }
            catch (COMException)
            {
                return ClipboardAccessResult<T>.Failure;
            }
            catch (ExternalException)
            {
                return ClipboardAccessResult<T>.Failure;
            }
        }

        return ClipboardAccessResult<T>.Failure;
    }
}

public readonly record struct ClipboardAccessResult<T>(bool Succeeded, T? Value, string? ErrorMessage)
{
    public static ClipboardAccessResult<T> Failure { get; } = new(false, default, "Буфер обмена временно недоступен. Повторите попытку.");
}
