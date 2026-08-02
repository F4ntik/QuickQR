# QuickQR reliability hardening — verification

Date: 2026-08-02

## Baseline and final source gates

| Check | Baseline (`cefe696`) | Final exact HEAD |
| --- | --- | --- |
| Restore | passed | passed |
| Vulnerable packages | none reported | none reported for App/Core/Tests |
| Build | 0 warnings, 0 errors | Release 0 warnings, 0 errors |
| Tests | 122 passed | 163 passed, 0 failed |

## QQR closure matrix

| Item | Status | Regression evidence |
| --- | --- | --- |
| QQR-01 | confirmed | CaptureGate busy/release tests |
| QQR-02 | confirmed | transactional clipboard snapshot, cancellation/error, ownership and competing-writer tests |
| QQR-03 | confirmed | private action awaits deletion and cancels pending history save |
| QQR-04 | confirmed | escaped separator masking and malformed Wi-Fi fail-closed tests |
| QQR-05 | confirmed | PNG/SVG write and generation error tests |
| QQR-06 | confirmed | clipboard retry/result boundary tests and user-visible failure path |
| QQR-07 | confirmed | structured per-field validation and all-template Reset applicability tests |
| QQR-08 | confirmed | hotkey-only rollback contract test |
| QQR-09 | confirmed | ambiguous local phone normalization/detection tests |
| QQR-10 | confirmed | UIA single-flight timeout/cancellation tests |
| QQR-11 | confirmed | missing/corrupt backup recovery and concurrent storage access tests |
| QQR-12 | confirmed | immutable history/policy snapshot and private-record removal tests |

## Runtime smoke

SOURCE-VERIFIED: yes. Clean, restore, vulnerability scan, Release build, full test and exact-HEAD review all passed for `d5d2166`.

RUNTIME-VERIFIED: partial only. The current Debug executable was launched from `src/QuickQR.App/bin/Debug/net8.0-windows/QuickQR.App.exe`; its `QuickQR` window was responsive, then the process started for this smoke was stopped. The remaining environment-sensitive matrix is Firefox/Chrome/Notepad/terminal capture, busy clipboard, and settings persistence after hotkey registration failure; these scenarios were not claimed as passed.

## Remaining limitations

UI Automation work that has already entered a third-party COM provider cannot be forcibly stopped safely; QuickQR permits only one outstanding UIA capture and falls back without creating further STA workers. Clipboard restoration is ownership-aware and intentionally leaves the clipboard untouched when ownership cannot be confirmed.
