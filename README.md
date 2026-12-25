# Codex Taskbar Monitor

A small Windows widget that shows how much of your AI coding quota is left, right on the taskbar.

![Widget on the taskbar with the quota left for Claude and Antigravity](docs/screenshots/taskbar-widget.png)

## What problem does it solve?

Codex, Claude and Antigravity limit how much you can use in 5 hours and in 7 days. Checking each one separately interrupts your work. This app shows all of them in one place and warns you before you run out. The details and settings windows are in Thai.

## Screenshots

| Details | When data is not available | Settings |
|:---:|:---:|:---:|
| <img src="docs/screenshots/details.png" width="250" alt="Details window with quota left, reset time and countdown"> | <img src="docs/screenshots/offline.png" width="250" alt="Details window with the last known numbers dimmed and the reason for the error"> | <img src="docs/screenshots/settings.png" width="250" alt="Settings window with refresh interval, opacity, notifications and start with Windows"> |

## Main features

- Shows the 5-hour and 7-day quota left, with green, gold and red colors.
- Shows the reset time with a live countdown.
- Lets you show or hide each service.
- Sends a Windows notification when less than 10% is left.
- If an update fails, keeps the last known numbers in a dimmed color and shows the reason.
- Settings for refresh interval, widget opacity and start with Windows.

## Tech stack

C#, WPF and .NET 10. No third-party NuGet packages.

## How it works

```text
Codex CLI ─────────┐
Claude usage API ──┼──> UsageMonitor ──> taskbar widget, tray menu, details window
Antigravity CLI ───┘    (one shared state)
```

- `Services/` gets the data. Each service has its own class behind the `IUsageProvider` interface.
- `Widgets/` and the window files show the data.
- The app reads the Claude Code login token but never changes the token file. It does not modify Windows Explorer.

## Run it locally

You need 64-bit Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). To see real numbers, install and log in to at least one of these: Claude Code (Pro or Max), Codex CLI, or Antigravity CLI.

```powershell
git clone https://github.com/Chayakorn05/CodexTaskbarMonitor.git
cd CodexTaskbarMonitor
dotnet run
```

Only one copy can run at a time. If it is already running, close it from the tray icon first.

To create an `.exe` that works without installing .NET:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish
```

Keep the whole `publish` folder together. The `.exe` does not start without the `.dll` files next to it.

## Tests

There are no automated tests yet. `dotnet build` checks that the code compiles, and the features are tested by hand on a real computer.

## Current limitations

- Windows only, and tested on Windows 11.
- The Claude numbers come from an unofficial API, so they may stop working if it changes.
- For Antigravity, only the Gemini models quota is shown.
- There is no ready-made download. You need to build the app yourself.

More details (in Thai): [user guide](docs/user-guide-th.md)
