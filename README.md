# SwordFish Windows Agent

An all-in-one maintenance app for Windows 11: health dashboard, startup apps, junk files and registry leftovers, built so that it can never damage the system it is trying to help.

> **Status: v0.1, read-only.** Every scanner only reads. Nothing is deleted, disabled or edited yet. Cleanup actions come next, and they will all go through the safety layer described below.

## What it does today

| Page | What it shows |
| --- | --- |
| **Health** | A 0–100 score with every deduction explained, plus drives, memory, uptime, Windows version and pending restarts. |
| **Startup apps** | Everything that launches at sign-in: `Run`/`RunOnce` keys for you and all users (64- and 32-bit) and both Startup folders, with the enabled/disabled state from Task Manager and a flag for entries whose program is gone. |
| **Junk files** | Size of your temp folder, Windows temp, the Windows Update download cache, thumbnail cache, crash dumps, error reports and the Delivery Optimization cache. Only files older than 24 hours count as reclaimable. |
| **Registry** | Startup entries pointing to missing programs, "installed" apps whose folder and uninstaller are both gone, broken App Paths and stale SharedDLLs references. Checks are conservative: a finding means the target really is missing. |
| **Safety** | Shows whether SwordFish is elevated, lets you create a restore point, and opens the backups folder. |

## Safety model

All changes must go through `SafeChangeExecutor` (`src/SwordFish.Core/Safety`):

1. It creates a **System Restore point** (WMI `SystemRestore.CreateRestorePoint`).
2. It **exports every registry key** the change touches with `reg.exe export` to `%LOCALAPPDATA%\SwordFish\Backups\<timestamp>\`, next to a `manifest.json`.
3. Only if both succeed does it run the change. If either fails, the change is refused and the reason is recorded.

The scanners can't change anything even by mistake: they receive `IRegistryReader` and `IFileSystem`, which have no write methods, and the real registry is opened read-only.

## Project layout

```
src/SwordFish.Core          Scanners, health scoring, safety layer (net10.0, no UI)
src/SwordFish.App           WPF app with the Windows 11 Fluent theme (net10.0-windows)
tests/SwordFish.Core.Tests  xUnit tests using an in-memory registry and file system
```

## Build and run

Requires Windows 11 and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
dotnet test
dotnet run --project src/SwordFish.App
```

Scans work without administrator rights. Run elevated (or use **Safety → Restart as administrator**) to measure system folders fully and to create restore points.

The core library and tests also build and run on Linux and macOS, so the scanning logic can be developed anywhere.

## Why WPF and not WinUI 3

WPF on .NET 10 ships the Windows 11 Fluent theme (`ThemeMode="System"`: Mica-style surfaces, accent colours, light/dark), runs unpackaged as a single `.exe` without the Windows App SDK runtime, and builds on any CI agent. The UI is thin over `SwordFish.Core`, so moving to WinUI 3 later would only replace `SwordFish.App`.

## Roadmap

- Startup: disable/enable apps (writes `StartupApproved`, same as Task Manager), with backup.
- Junk: clean selected categories, moving files to a quarantine folder first.
- Registry: remove selected leftovers, each backed up to a `.reg` file.
- Scheduled tasks and services in the startup view; startup impact from boot traces.
- Scheduled background scans with a tray icon.
