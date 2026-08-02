using System.Runtime.ExceptionServices;

namespace QuickQR.App.Services;

internal enum ClipboardSnapshotState
{
    Empty,
    DataObject,
    Unavailable
}

internal sealed record ClipboardSnapshot(ClipboardSnapshotState State, object? Data)
{
    public static ClipboardSnapshot Empty() => new(ClipboardSnapshotState.Empty, null);

    public static ClipboardSnapshot DataObject(object data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return new(ClipboardSnapshotState.DataObject, data);
    }

    public static ClipboardSnapshot Unavailable() => new(ClipboardSnapshotState.Unavailable, null);
}

internal readonly record struct ClipboardCaptureTransactionResult<T>(T Value, Exception? CleanupException);

internal sealed class ClipboardSnapshotUnavailableException : Exception
{
    public ClipboardSnapshotUnavailableException()
        : base("Unable to snapshot the clipboard before capture.")
    {
    }
}

internal static class ClipboardCaptureTransaction
{
    public static async Task<ClipboardCaptureTransactionResult<T>> ExecuteAsync<T>(
        bool restoreClipboard,
        Func<CancellationToken, Task<ClipboardSnapshot>> snapshotAsync,
        Func<string, CancellationToken, Task> setMarkerAsync,
        Func<object, CancellationToken, Task> restoreAsync,
        Func<CancellationToken, Task> clearAsync,
        Func<string, CancellationToken, Task<bool>> isClipboardOwnedAsync,
        Func<string, CancellationToken, Task<T>> captureAsync,
        Func<T, bool> isSuccessful,
        CancellationToken cancellationToken = default,
        Func<string>? markerFactory = null)
    {
        ClipboardSnapshot? snapshot = null;
        var markerWasSet = false;
        var captureSucceeded = false;
        var value = default(T)!;
        Exception? primaryException = null;
        Exception? cleanupException = null;
        string? marker = null;

        try
        {
            snapshot = await snapshotAsync(cancellationToken).ConfigureAwait(true);
            if (snapshot.State == ClipboardSnapshotState.Unavailable)
            {
                throw new ClipboardSnapshotUnavailableException();
            }

            marker = markerFactory?.Invoke() ?? "__QuickQR_CAPTURE_MARKER_" + Guid.NewGuid().ToString("N") + "__";
            // Set this before invoking the platform clipboard API: a COM call may
            // mutate the clipboard and then throw, so the finally path must still
            // attempt to remove the marker.
            markerWasSet = true;
            await setMarkerAsync(marker, cancellationToken).ConfigureAwait(true);

            value = await captureAsync(marker, cancellationToken).ConfigureAwait(true);
            captureSucceeded = isSuccessful(value);
        }
        catch (Exception exception)
        {
            primaryException = exception;
        }

        finally
        {
            if (markerWasSet && marker is not null && snapshot is not null && (restoreClipboard || !captureSucceeded))
            {
                cleanupException = await TryCleanupAsync(
                    marker,
                    snapshot,
                    isClipboardOwnedAsync,
                    restoreAsync,
                    clearAsync,
                    cancellationToken).ConfigureAwait(true);
            }
        }

        if (primaryException is not null)
        {
            ExceptionDispatchInfo.Capture(primaryException).Throw();
        }

        return new(value, cleanupException);
    }

    private static async Task<Exception?> TryCleanupAsync(
        string marker,
        ClipboardSnapshot snapshot,
        Func<string, CancellationToken, Task<bool>> isClipboardOwnedAsync,
        Func<object, CancellationToken, Task> restoreAsync,
        Func<CancellationToken, Task> clearAsync,
        CancellationToken cancellationToken)
    {
        bool clipboardIsOwned;
        try
        {
            // Ownership is checked immediately before cleanup. A competing
            // writer must win over restoration: never overwrite a newer value.
            clipboardIsOwned = await isClipboardOwnedAsync(marker, CancellationToken.None).ConfigureAwait(true);
        }
        catch (Exception ownershipFailure)
        {
            return ownershipFailure;
        }

        if (!clipboardIsOwned)
        {
            return null;
        }

        try
        {
            if (snapshot.State == ClipboardSnapshotState.DataObject && snapshot.Data is not null)
            {
                await restoreAsync(snapshot.Data, CancellationToken.None).ConfigureAwait(true);
            }
            else
            {
                await clearAsync(CancellationToken.None).ConfigureAwait(true);
            }

            return null;
        }
        catch (Exception cleanupFailure)
        {
            // Re-check ownership immediately before the clear fallback. A
            // competing writer may have replaced the clipboard while the
            // restore attempt was in flight; never erase that newer value.
            bool clipboardIsStillOwned;
            try
            {
                clipboardIsStillOwned = await isClipboardOwnedAsync(marker, CancellationToken.None).ConfigureAwait(true);
            }
            catch
            {
                return cleanupFailure;
            }

            if (!clipboardIsStillOwned)
            {
                return cleanupFailure;
            }

            try
            {
                await clearAsync(CancellationToken.None).ConfigureAwait(true);
            }
            catch
            {
                // Preserve the first cleanup failure for the caller; never let a
                // second cleanup failure replace the capture exception.
            }

            return cleanupFailure;
        }
    }
}
