using QuickQR.App.Services;

namespace QuickQR.Tests;

public sealed class ClipboardCaptureTransactionTests
{
    [Fact]
    public async Task Empty_clipboard_is_cleared_after_capture_returns_no_text()
    {
        var clipboard = new FakeClipboard();

        var execution = await ClipboardCaptureTransaction.ExecuteAsync(
            restoreClipboard: true,
            snapshotAsync: _ => Task.FromResult(ClipboardSnapshot.Empty()),
            setMarkerAsync: (marker, _) =>
            {
                clipboard.Value = marker;
                return Task.CompletedTask;
            },
            restoreAsync: (value, _) =>
            {
                clipboard.Value = (string)value;
                return Task.CompletedTask;
            },
            clearAsync: token =>
            {
                Assert.False(token.IsCancellationRequested);
                clipboard.Value = null;
                return Task.CompletedTask;
            },
            isClipboardOwnedAsync: (_, _) => Task.FromResult(true),
            captureAsync: (_, _) => Task.FromResult(string.Empty),
            isSuccessful: text => !string.IsNullOrWhiteSpace(text),
            markerFactory: () => "marker");

        Assert.Equal(string.Empty, execution.Value);
        Assert.Null(clipboard.Value);
    }

    [Fact]
    public async Task Cancellation_after_marker_restores_original_clipboard_with_cleanup_token()
    {
        var clipboard = new FakeClipboard("original");
        using var cancellation = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            ClipboardCaptureTransaction.ExecuteAsync(
                restoreClipboard: false,
                snapshotAsync: _ => Task.FromResult(ClipboardSnapshot.DataObject(clipboard.Value!)),
                setMarkerAsync: (marker, _) =>
                {
                    clipboard.Value = marker;
                    return Task.CompletedTask;
                },
                restoreAsync: (value, token) =>
                {
                    Assert.False(token.IsCancellationRequested);
                    clipboard.Value = (string)value;
                    return Task.CompletedTask;
                },
                clearAsync: token =>
                {
                    Assert.False(token.IsCancellationRequested);
                    clipboard.Value = null;
                    return Task.CompletedTask;
                },
                isClipboardOwnedAsync: (_, _) => Task.FromResult(true),
                captureAsync: (_, token) =>
                {
                    cancellation.Cancel();
                    return Task.FromCanceled<string>(token);
                },
                isSuccessful: text => !string.IsNullOrWhiteSpace(text),
                cancellationToken: cancellation.Token,
                markerFactory: () => "marker"));

        Assert.Equal("original", clipboard.Value);
    }

    [Fact]
    public async Task Error_after_marker_restores_original_clipboard_when_restore_is_disabled()
    {
        var clipboard = new FakeClipboard("original");

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ClipboardCaptureTransaction.ExecuteAsync(
                restoreClipboard: false,
                snapshotAsync: _ => Task.FromResult(ClipboardSnapshot.DataObject(clipboard.Value!)),
                setMarkerAsync: (marker, _) =>
                {
                    clipboard.Value = marker;
                    return Task.CompletedTask;
                },
                restoreAsync: (value, token) =>
                {
                    Assert.False(token.IsCancellationRequested);
                    clipboard.Value = (string)value;
                    return Task.CompletedTask;
                },
                clearAsync: token =>
                {
                    Assert.False(token.IsCancellationRequested);
                    clipboard.Value = null;
                    return Task.CompletedTask;
                },
                isClipboardOwnedAsync: (_, _) => Task.FromResult(true),
                captureAsync: (_, _) => Task.FromException<string>(new InvalidOperationException("capture failed")),
                isSuccessful: text => !string.IsNullOrWhiteSpace(text),
                markerFactory: () => "marker"));

        Assert.Equal("original", clipboard.Value);
    }

    [Fact]
    public async Task Cleanup_failure_does_not_replace_capture_exception()
    {
        var clipboard = new FakeClipboard("original");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ClipboardCaptureTransaction.ExecuteAsync(
                restoreClipboard: false,
                snapshotAsync: _ => Task.FromResult(ClipboardSnapshot.DataObject(clipboard.Value!)),
                setMarkerAsync: (marker, _) =>
                {
                    clipboard.Value = marker;
                    return Task.CompletedTask;
                },
                restoreAsync: (_, _) => Task.FromException(new InvalidOperationException("restore failed")),
                clearAsync: token =>
                {
                    Assert.False(token.IsCancellationRequested);
                    clipboard.Value = null;
                    return Task.CompletedTask;
                },
                isClipboardOwnedAsync: (_, _) => Task.FromResult(true),
                captureAsync: (_, _) => Task.FromException<string>(new InvalidOperationException("capture failed")),
                isSuccessful: text => !string.IsNullOrWhiteSpace(text),
                markerFactory: () => "marker"));

        Assert.Equal("capture failed", exception.Message);
        Assert.Null(clipboard.Value);
    }

    [Fact]
    public async Task Successful_capture_keeps_real_text_when_restore_is_disabled()
    {
        var clipboard = new FakeClipboard("original");

        var execution = await ClipboardCaptureTransaction.ExecuteAsync(
            restoreClipboard: false,
            snapshotAsync: _ => Task.FromResult(ClipboardSnapshot.DataObject(clipboard.Value!)),
            setMarkerAsync: (marker, _) =>
            {
                clipboard.Value = marker;
                return Task.CompletedTask;
            },
            restoreAsync: (value, _) =>
            {
                clipboard.Value = (string)value;
                return Task.CompletedTask;
            },
            clearAsync: _ =>
            {
                clipboard.Value = null;
                return Task.CompletedTask;
            },
            isClipboardOwnedAsync: (_, _) => Task.FromResult(true),
            captureAsync: (_, _) =>
            {
                clipboard.Value = "selected";
                return Task.FromResult("selected");
            },
            isSuccessful: text => !string.IsNullOrWhiteSpace(text),
            markerFactory: () => "marker");

        Assert.Equal("selected", execution.Value);
        Assert.Equal("selected", clipboard.Value);
    }

    [Fact]
    public async Task Successful_capture_restores_original_clipboard_when_restore_is_enabled()
    {
        var clipboard = new FakeClipboard("original");

        await ClipboardCaptureTransaction.ExecuteAsync(
            restoreClipboard: true,
            snapshotAsync: _ => Task.FromResult(ClipboardSnapshot.DataObject(clipboard.Value!)),
            setMarkerAsync: (marker, _) =>
            {
                clipboard.Value = marker;
                return Task.CompletedTask;
            },
            restoreAsync: (value, token) =>
            {
                Assert.False(token.IsCancellationRequested);
                clipboard.Value = (string)value;
                return Task.CompletedTask;
            },
            clearAsync: _ =>
            {
                clipboard.Value = null;
                return Task.CompletedTask;
            },
            isClipboardOwnedAsync: (_, _) => Task.FromResult(true),
            captureAsync: (_, _) =>
            {
                clipboard.Value = "selected";
                return Task.FromResult("selected");
            },
            isSuccessful: text => !string.IsNullOrWhiteSpace(text),
            markerFactory: () => "marker");

        Assert.Equal("original", clipboard.Value);
    }

    [Fact]
    public async Task Competing_writer_is_not_overwritten_during_restore_cleanup()
    {
        var clipboard = new FakeClipboard("original");
        var currentSequence = 1u;
        var ownedSequence = 0u;

        await ClipboardCaptureTransaction.ExecuteAsync(
            restoreClipboard: true,
            snapshotAsync: _ => Task.FromResult(ClipboardSnapshot.DataObject(clipboard.Value!)),
            setMarkerAsync: (marker, _) =>
            {
                clipboard.Value = marker;
                ownedSequence = ++currentSequence;
                return Task.CompletedTask;
            },
            restoreAsync: (value, _) =>
            {
                clipboard.Value = (string)value;
                return Task.CompletedTask;
            },
            clearAsync: _ =>
            {
                clipboard.Value = null;
                return Task.CompletedTask;
            },
            isClipboardOwnedAsync: (_, _) => Task.FromResult(currentSequence == ownedSequence),
            captureAsync: (_, _) =>
            {
                clipboard.Value = "newer writer value";
                currentSequence++;
                return Task.FromResult("selected");
            },
            isSuccessful: text => !string.IsNullOrWhiteSpace(text),
            markerFactory: () => "marker");

        Assert.Equal("newer writer value", clipboard.Value);
    }

    [Fact]
    public async Task Retry_marker_write_that_throws_still_restores_owned_clipboard()
    {
        var clipboard = new FakeClipboard("original");
        var currentSequence = 0u;
        var ownedSequence = 0u;
        var ownedText = string.Empty;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ClipboardCaptureTransaction.ExecuteAsync(
                restoreClipboard: false,
                snapshotAsync: _ => Task.FromResult(ClipboardSnapshot.DataObject(clipboard.Value!)),
                setMarkerAsync: (marker, token) => TextCaptureService.SetClipboardMarkerWithOwnershipAsync(
                    marker,
                    (value, _) =>
                    {
                        clipboard.Value = value;
                        currentSequence++;
                        return Task.CompletedTask;
                    },
                    () => currentSequence,
                    (value, sequence) =>
                    {
                        ownedText = value;
                        ownedSequence = sequence;
                    },
                    token),
                restoreAsync: (value, token) =>
                {
                    Assert.False(token.IsCancellationRequested);
                    clipboard.Value = (string)value;
                    return Task.CompletedTask;
                },
                clearAsync: token =>
                {
                    Assert.False(token.IsCancellationRequested);
                    clipboard.Value = null;
                    return Task.CompletedTask;
                },
                isClipboardOwnedAsync: (_, _) => Task.FromResult(
                    currentSequence == ownedSequence &&
                    string.Equals(clipboard.Value, ownedText, StringComparison.Ordinal)),
                captureAsync: async (_, token) =>
                {
                    await TextCaptureService.SetClipboardMarkerWithOwnershipAsync(
                        "retry-marker",
                        (value, _) =>
                        {
                            clipboard.Value = value;
                            currentSequence++;
                            return Task.FromException(new InvalidOperationException("retry write failed"));
                        },
                        () => currentSequence,
                        (value, sequence) =>
                        {
                            ownedText = value;
                            ownedSequence = sequence;
                        },
                        token);
                    return string.Empty;
                },
                isSuccessful: text => !string.IsNullOrWhiteSpace(text),
                markerFactory: () => "marker"));

        Assert.Equal("original", clipboard.Value);
    }

    [Fact]
    public async Task Cleanup_rechecks_ownership_before_clear_fallback()
    {
        var clipboard = new FakeClipboard("original");
        var ownershipChecks = 0;

        var execution = await ClipboardCaptureTransaction.ExecuteAsync(
            restoreClipboard: false,
            snapshotAsync: _ => Task.FromResult(ClipboardSnapshot.DataObject(clipboard.Value!)),
            setMarkerAsync: (marker, _) =>
            {
                clipboard.Value = marker;
                return Task.CompletedTask;
            },
            restoreAsync: (_, token) =>
            {
                Assert.False(token.IsCancellationRequested);
                clipboard.Value = "newer writer value";
                return Task.FromException(new InvalidOperationException("restore failed"));
            },
            clearAsync: token =>
            {
                Assert.False(token.IsCancellationRequested);
                clipboard.Value = null;
                return Task.CompletedTask;
            },
            isClipboardOwnedAsync: (_, token) =>
            {
                Assert.False(token.IsCancellationRequested);
                ownershipChecks++;
                return Task.FromResult(ownershipChecks == 1);
            },
            captureAsync: (_, _) => Task.FromResult(string.Empty),
            isSuccessful: text => !string.IsNullOrWhiteSpace(text),
            markerFactory: () => "marker");

        Assert.IsType<InvalidOperationException>(execution.CleanupException);
        Assert.Equal(2, ownershipChecks);
        Assert.Equal("newer writer value", clipboard.Value);
    }

    private sealed class FakeClipboard(string? value = null)
    {
        public string? Value { get; set; } = value;
    }
}
