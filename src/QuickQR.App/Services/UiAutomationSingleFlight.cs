namespace QuickQR.App.Services;

internal sealed class UiAutomationSingleFlight
{
    private readonly object _sync = new();
    private Task<string>? _activeOperation;

    public async Task<string> TryRunAsync(
        Func<Task<string>> startOperation,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Task<string> operation;
        lock (_sync)
        {
            if (_activeOperation is { IsCompleted: false })
            {
                return string.Empty;
            }

            operation = startOperation();
            _activeOperation = operation;
        }

        try
        {
            return await operation.WaitAsync(timeout, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            return string.Empty;
        }
    }
}
