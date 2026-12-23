# Codex Taskbar Monitor

Windows taskbar widget (C# / WPF / .NET 10, `net10.0-windows`) that shows remaining
quota for **Codex**, **Claude**, and **Antigravity** (5-hour and 7-day windows). The user can show or hide
each provider. Widget on the taskbar, system tray menu, and a details window.

The user writes in Thai. Reply in Thai unless asked otherwise.

## Status
- Builds with no errors. The provider toggles and the Codex row were tested on the real machine
  and work (right-click menu, tray menu, details window stay in sync; settings persist).
- The Claude usage call works against the real API (2026-11-06): the widget and details window
  matched the raw `five_hour` / `seven_day` response, including reset times in local time.
- **Claude token refresh:** the token in `.credentials.json` lasts about 8 hours. On expiry or
  HTTP 401, `ClaudeUsageService` now auto-refreshes by invoking the user's `claude` CLI
  (`--safe-mode --no-session-persistence --effort low -p "hi"`, 15-minute cooldown)
  so Claude Code itself updates `.credentials.json` safely without the app ever writing the file.

## Architecture
- `Services/UsageMonitor.cs` - single source of truth: settings, latest snapshot per provider,
  `Changed` event, `RefreshAsync()`. Widget, tray menus and details window all read from it.
  Call it from the UI thread only.
- `Services/IUsageProvider.cs` - `IUsageProvider` + `ProviderIds` (`codex`, `claude`, `antigravity`).
- `Services/CodexUsageService.cs` - runs `cmd /c codex app-server`, JSON over stdin/stdout,
  method `account/rateLimits/read`. Expects windows of 300 and 10080 minutes.
- `Services/ClaudeUsageService.cs` - reads the OAuth token from `%USERPROFILE%\.claude\.credentials.json`
  (or `$CLAUDE_CONFIG_DIR`), then `GET https://api.anthropic.com/api/oauth/usage` with header
  `anthropic-beta: oauth-2025-04-20`. Fields: `five_hour` / `seven_day` with `utilization`
  (percent used) and `resets_at`. **Unofficial endpoint, may change.**
  It never writes `.credentials.json` itself and never logs or displays the token; on expiry/401
  it invokes `claude` CLI (`$CLAUDE_CLI_PATH`, PATH, or `~/.local/bin/claude.exe`) with a 15-min
  cooldown so Claude Code refreshes the credentials file itself.
- `Services/AntigravityUsageService.cs` - runs `agy -p "/usage" --output-format json` (Antigravity CLI,
  found via `$ANTIGRAVITY_CLI_PATH`, PATH, then `%LOCALAPPDATA%\Microsoft\WinGet\Links\agy.exe`) and reads
  the **Gemini Models** group: buckets with `window` `5h` / `weekly`, `remaining_fraction` (0-1),
  `reset_time` (ISO-8601; `1970-01-01` means unused -> null). The slash command runs locally:
  tested with agy 1.5.18, `num_turns` 0 and `total_tokens` 0. If a response ever reports turns or
  tokens, the service stops calling agy until restart so it never spends the user's quota.
  The local `language_server` was tried first: Antigravity 2.34 passes its token on stdin, so every
  call returned 401. Do not try to read that token.
  It sets `AGY_CLI_DISABLE_AUTO_UPDATE=true` for its own agy call: otherwise agy spawns a background
  updater with its own console every 15+ minutes, which flashes a Windows Terminal window
  (found 2026-11-29; the value `1` is ignored, only `true` works).
- `Services/AppSettings.cs` - `%LOCALAPPDATA%\CodexTaskbarMonitor\settings.json`
  (`ShowCodex`, `ShowClaude`, `ShowAntigravity`, `RefreshIntervalMinutes`, `WidgetOpacity`,
  `StartWithWindows`, `NotifyBelowTenPercent`). At least one provider must stay enabled.
- `Services/StartupService.cs` - Start with Windows via a shortcut `Codex Taskbar Monitor.lnk` in the
  user's Startup folder (respects a Task Manager "disabled" flag). Each change also deletes the old
  `HKCU\...\Run\CodexTaskbarMonitor` value written by earlier versions.
  **Gotcha for Claude sessions:** registry writes from Claude Code's sandboxed shell are virtualized:
  they show up when read back from that shell but never reach the real registry (found 2026-12-11).
  Change startup settings through the app, or verify from a process started outside the sandbox.
- `Models/UsageData.cs` (remaining %, reset times may be null), `Models/ProviderSnapshot.cs`.
- `Models/LastUsage.cs` + `Services/LastUsageStore.cs` - last successful numbers per provider, saved to
  `%LOCALAPPDATA%\CodexTaskbarMonitor\last-usage.json` (percentages and times only). On a failed fetch
  `ProviderSnapshot.Data` stays null and `LastKnown` carries them, shown dimmed with their time. A window
  whose reset time has passed shows `--%`. Never use `LastKnown` for alerts or the Connected status.
- UI: `TaskbarWindow` (widget window, tray icon with fallback, right-click menu, `< 10%`
  balloon alerts), `Widgets/TaskbarWidget` (three `ProviderRow`s; two columns when all 3 enabled),
  `MainWindow` (resizable details window, three `ProviderCard`s + countdown + status badges + low/empty alerts),
  `SettingsWindow` (interval, live opacity, autostart, notify `< 10%`).

## Conventions and gotchas
- Source files use **CRLF** line endings. Keep them.
- Both `UseWPF` and `UseWindowsForms` are on (tray `NotifyIcon`), so many type names are
  ambiguous (`Button`, `CheckBox`, `ProgressBar`, `Brushes`, `MessageBox`, `Application`,
  `HorizontalAlignment`...). Fully qualify them in C# code, e.g. `System.Windows.Controls.CheckBox`.
- Single-instance mutex `Local\CodexTaskbarMonitor.SingleInstance`: a second copy exits
  silently. Exit the tray instance before running a new build.
- `publish/` is gitignored and may hold an old exe. Re-publish after changes.
- Never modify or hook `explorer.exe`. Do not steal focus from other apps.
- Do not commit credentials, tokens, or `.env`.

## Run and test
```
dotnet build
dotnet run
```
Check: Codex row shows numbers, Claude row shows numbers (needs Claude Code logged in with a
Pro/Max account), toggles in right-click menu / tray / details window stay in sync, settings
persist after restart, hovering a `--%` row shows the reason.

## Roadmap (from the user's plan)
- **Phase 7 - widget click reliability.** Done, pending real-world use. The `#01000000` background
  makes the whole widget clickable. Added: restore a minimized details window on click, 2 s timer
  that re-asserts topmost and position, focus returned to the previous app after the menu or
  details closes, tray reserve 260 so the widget no longer covers the `^` button. Do not use
  `WS_EX_NOACTIVATE`: the menu stops closing on outside clicks and details opens without focus.
  Simulated only, not reproduced for real: taskbar covering the widget, DPI/resolution change,
  sleep/wake.
- **Phase 8 - details window.** Done and verified (countdown to reset, Connected/Partial/Offline/
  Refreshing badges, low/empty quota alerts, resizable layout with auto-fit initial height,
  Codex free-plan Thai error message).
- **Phase 9 - settings.** Done and verified. Refresh interval (1/2/5/10 min), live widget opacity
  (applied to inner `ContentPanel` to preserve `#01000000` hitbox), start with Windows
  (Startup folder shortcut), notify below 10% (deduplicated balloon tip).
- **Phase 10 - release.** Done. Icon fallback (`Assets` -> embedded exe icon -> `SystemIcons`),
  v1.0.0 metadata, `README.md` (install, use, uninstall), `publish/` v1.0.0 exe, and GitHub backup.

## Tried and removed: Claude status line
A status line script that saved `rate_limits` to a file for the widget was tried on 2026-11-06 and
removed at the user's request. The file did not update from the desktop app: not while a session
kept working, nor after a message in a new session (one test). Its numbers also lagged the API
(24% used vs 30%). An interactive CLI session was never tested.
