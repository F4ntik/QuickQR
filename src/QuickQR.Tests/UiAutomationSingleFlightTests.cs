using QuickQR.App.Services;

namespace QuickQR.Tests;

public sealed class UiAutomationSingleFlightTests
{
    [Fact]
    public async Task Pre_cancelled_call_does_not_start_ui_automation_work()
    {
        var gate = new UiAutomationSingleFlight();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var starts = 0;

        await Assert.ThrowsAsync<OperationCanceledException>(() => gate.TryRunAsync(
            () =>
            {
                starts++;
                return Task.FromResult(string.Empty);
            },
            TimeSpan.FromSeconds(1),
            cancellation.Token));

        Assert.Equal(0, starts);
    }

    [Fact]
    public async Task Timed_out_operation_blocks_new_starts_until_it_actually_completes()
    {
        var gate = new UiAutomationSingleFlight();
        var completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var starts = 0;

        for (var index = 0; index < 100; index++)
        {
            var result = await gate.TryRunAsync(
                () =>
                {
                    starts++;
                    return completion.Task;
                },
                TimeSpan.Zero);

            Assert.Equal(string.Empty, result);
        }

        Assert.Equal(1, starts);
        completion.SetResult("selected text");
        Assert.Equal("selected text", await gate.TryRunAsync(
            () =>
            {
                starts++;
                return completion.Task;
            },
            TimeSpan.FromSeconds(1)));
        Assert.Equal(2, starts);
    }
}
