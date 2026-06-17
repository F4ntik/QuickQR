# QuickQR

QuickQR is a local Windows desktop utility for turning selected text into a QR code with one hotkey.

The app is built with WPF on .NET 8. QR generation happens locally; QuickQR does not send text or QR payloads to a remote service.

## Features

- Global hotkey for selected text capture. The default hotkey is `Ctrl+Shift+Q`.
- Hybrid capture strategy: Windows UI Automation first, clipboard copy fallback when an app does not expose selected text.
- Automatic payload detection for plain text, phone numbers, email addresses, and URLs.
- Manual payload editing when the generated QR content needs adjustment.
- Built-in template constructors for app links, phone, SMS, email, maps, messengers, Teams/Slack, cloud links, Wi-Fi, vCard, and calendar events.
- QR preview with readability feedback.
- Export QR codes as PNG or SVG.
- Copy QR PNG, source text, or final payload to the clipboard.
- Local history window and local settings window.
- Tray behavior, minimize-to-tray support, always-on-top option, and optional Windows startup registration.
- Light, dark, and system theme modes.
- Privacy options for restoring the clipboard, avoiding sensitive history entries, and masking Wi-Fi passwords.

## Privacy and Local Storage

QuickQR stores settings and history in the current Windows user profile:

```text
%AppData%\QuickQR\settings.json
%AppData%\QuickQR\history.json
%AppData%\QuickQR\templates.json
```

QR generation is local. No network call is required to create a QR code.

Selected text capture is best-effort. Some elevated, protected, terminal, browser, or custom UI windows may block UI Automation or clipboard access.

## Requirements

For development:

- Windows 10 or Windows 11
- .NET SDK 8.x LTS

For running a framework-dependent debug build:

- .NET Desktop Runtime 8

CI and release workflows pin the .NET SDK to `8.0.x` to match the `net8.0-windows` target framework. CI also runs `dotnet list QuickQR.sln package --vulnerable --include-transitive` after restore.

Release builds are published as a self-contained Windows x64 executable.

## Build From Source

```powershell
dotnet restore
dotnet build
dotnet test
```

Run the app from source:

```powershell
dotnet run --project src/QuickQR.App/QuickQR.App.csproj
```

## Publish Standalone Windows Build

```powershell
dotnet publish src/QuickQR.App/QuickQR.App.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist/QuickQR-win-x64
```

The standalone executable is written to:

```text
dist\QuickQR-win-x64\QuickQR.App.exe
```

## Releases and Versioning

QuickQR uses SemVer: `MAJOR.MINOR.PATCH`.

Release tags use the `vX.Y.Z` format. Pushing a tag such as `v0.1.0` runs the GitHub Actions release workflow, publishes the Windows x64 standalone build, and creates a GitHub Release with:

- `QuickQR-win-x64.zip`
- `QuickQR.App.exe`

The current public version is defined in `Directory.Build.props`.

## Project Structure

```text
src/
  QuickQR.App/      WPF desktop app, tray, hotkey, capture, windows
  QuickQR.Core/     QR detection, payload building, generation, storage models
  QuickQR.Tests/    xUnit tests

QuickQR.sln
Directory.Build.props
.github/workflows/
```

## Known Limitations

- Windows only.
- No installer is included yet.
- Selected text capture depends on what the foreground application exposes or allows through clipboard copy.
- Custom user-saved template management is not included yet; the current template window provides built-in constructors only.

## License

MIT. See [LICENSE](LICENSE).
