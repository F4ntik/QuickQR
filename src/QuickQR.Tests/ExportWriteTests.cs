using QuickQR.App.ViewModels;

namespace QuickQR.Tests;

public sealed class ExportWriteTests
{
    [Fact]
    public void TryWritePng_writes_file_and_returns_success_status()
    {
        var path = Path.Combine(CreateTempDirectory(), "quickqr.png");

        var result = MainViewModel.TryWritePng(path, [1, 2, 3], out var statusMessage);

        Assert.True(result);
        Assert.Equal("PNG сохранен.", statusMessage);
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(path));
    }

    [Fact]
    public void TryWriteSvg_writes_file_and_returns_success_status()
    {
        var path = Path.Combine(CreateTempDirectory(), "quickqr.svg");

        var result = MainViewModel.TryWriteSvg(path, "<svg />", out var statusMessage);

        Assert.True(result);
        Assert.Equal("SVG сохранен.", statusMessage);
        Assert.Equal("<svg />", File.ReadAllText(path));
    }

    [Fact]
    public void TryWritePng_returns_actionable_status_when_path_is_not_writable()
    {
        var directoryPath = CreateTempDirectory();

        var result = MainViewModel.TryWritePng(directoryPath, [1, 2, 3], out var statusMessage);

        Assert.False(result);
        Assert.Equal("Не удалось сохранить PNG. Проверьте доступ к папке и свободное место.", statusMessage);
    }

    [Fact]
    public void TryWriteSvg_returns_actionable_status_when_path_is_not_writable()
    {
        var directoryPath = CreateTempDirectory();

        var result = MainViewModel.TryWriteSvg(directoryPath, "<svg />", out var statusMessage);

        Assert.False(result);
        Assert.Equal("Не удалось сохранить SVG. Проверьте доступ к папке и свободное место.", statusMessage);
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "QuickQR.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
