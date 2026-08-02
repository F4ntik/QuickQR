using QuickQR.App.Services;
using System.Runtime.InteropServices;

namespace QuickQR.Tests;

public sealed class ClipboardAccessServiceTests
{
    [Fact]
    public async Task Execute_with_retry_returns_a_user_safe_failure_after_clipboard_stays_busy()
    {
        var attempts = 0;
        var delays = 0;

        var result = await ClipboardAccessService.ExecuteWithRetryAsync<bool>(
            () =>
            {
                attempts++;
                throw new ExternalException("clipboard busy");
            },
            (_, _) =>
            {
                delays++;
                return Task.CompletedTask;
            });

        Assert.False(result.Succeeded);
        Assert.False(result.Value);
        Assert.NotNull(result.ErrorMessage);
        Assert.Equal(4, attempts);
        Assert.Equal(3, delays);
    }

    [Fact]
    public async Task Execute_with_retry_recovers_from_a_transient_clipboard_com_exception()
    {
        var attempts = 0;

        var result = await ClipboardAccessService.ExecuteWithRetryAsync(
            () => ++attempts < 3 ? throw new COMException("clipboard busy") : "copied",
            (_, _) => Task.CompletedTask);

        Assert.True(result.Succeeded);
        Assert.Equal("copied", result.Value);
        Assert.Equal(3, attempts);
    }
}
