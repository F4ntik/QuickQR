# Changelog

All notable public changes to QuickQR are documented in this file.

The project uses SemVer: `MAJOR.MINOR.PATCH`. Release tags use the `vX.Y.Z` format.

## [0.3.0] - 2026-06-17

### Added

- Added a per-QR private action that keeps the current QR out of local history without changing global history settings.
- Added deletion of a single selected history entry from the History window.
- Added regression coverage for storage recovery, export write failures, hotkey diagnostics, clipboard sequence tracking, and capture timeout/cancellation paths.

### Changed

- Hardened settings and history persistence with atomic replacement, backup files, malformed JSON recovery, and safer concurrent history updates.
- Improved selected-text capture polling by tracking clipboard sequence changes before accepting copied text.
- Aligned CI and release workflows to the .NET 8 LTS SDK policy and added dependency vulnerability scanning.

### Fixed

- Export failures now report actionable PNG/SVG status messages instead of failing silently.
- Hotkey registration failures now surface clearer messages for occupied hotkeys, invalid window handles, access denial, and unknown Win32 errors.

## [0.2.1] - 2026-06-15

### Fixed

- Restored the QR payload field in expanded mode and adjusted the right panel so the payload text is no longer clipped.
- Improved compact payload editing: clearing the payload now keeps the apply checkmark enabled and clears the QR preview correctly.
- Fixed compact title bar sizing so the close button stays visible at startup.
- Reworked inline payload action icons to stay hidden until mouse hover, then appear semi-transparent like the QR overlay controls.
- Updated the QR type selector to a lighter link-style control with a themed dropdown that opens upward in compact mode.
- Improved payload text field sizing so long payloads remain readable instead of collapsing to a clipped line.

### Changed

- Added single-instance behavior so launching QuickQR again wakes the existing window instead of starting another app/tray instance.
- Added a legacy keyboard dispatch fallback after the SendInput copy strategies for stubborn selected-text capture targets.

## [0.2.0] - 2026-06-15

### Added

- Built-in template constructors for app links, phone, SMS, email, maps, messengers, Teams/Slack, cloud links, Wi-Fi, vCard, and calendar events.
- Templates window with categories, dynamic fields, live payload preview, and apply/reset/copy actions.

## [0.1.0] - 2026-06-15

### Added

- Initial public release of QuickQR.
- WPF desktop app for generating QR codes from selected text.
- Global hotkey capture with UI Automation and clipboard fallback.
- Automatic payload detection for text, phone numbers, email addresses, and URLs.
- QR export to PNG and SVG.
- Local settings and history storage under the Windows user profile.
- Privacy settings for clipboard restore, history, and sensitive data.
- GitHub Actions CI and tag-based release publishing.
