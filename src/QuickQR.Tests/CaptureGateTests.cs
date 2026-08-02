using QuickQR.App.Services;

namespace QuickQR.Tests;

public sealed class CaptureGateTests
{
    [Fact]
    public void Capture_gate_allows_only_one_owner_until_released()
    {
        var gate = new CaptureGate();

        Assert.True(gate.TryEnter());
        Assert.False(gate.TryEnter());

        gate.Exit();

        Assert.True(gate.TryEnter());
    }
}
