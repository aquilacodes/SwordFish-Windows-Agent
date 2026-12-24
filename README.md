<img src="src/SwordFish.App/Assets/SwordFish.svg" alt="" width="96">

# SwordFish Windows Agent

An all-in-one maintenance app for Windows 11: health dashboard, startup apps, junk files, large and duplicate files, and registry leftovers, built so that it can never damage the system it is trying to help.

> **Status: v1.1.** Scans are read-only. Fixes run only when you click them, and are backed up first so you can undo them from the Safety page. The exception is deleting large or duplicate files you pick yourself: those go to the Recycle Bin or are deleted for good, whichever you choose.

## Download

Get the latest build from [Releases](https://github.com/aquilacodes/SwordFish-Windows-Agent/releases):

| File | For | Size |
| --- | --- | --- |
| `SwordFish-<version>-win-x64.exe` | Everyone. .NET is built in, nothing to install. | ~62 MB |
| `SwordFish-<version>-win-x64-needs-dotnet10.exe` | PCs that already have the .NET 10 Desktop Runtime. | ~0.8 MB |

The app isn't code-signed yet, so SmartScreen may warn on first launch (**More info → Run anyway**).

## What it does today

| Page | What you can fix |
| --- | --- |
| **Health** | **Tune up** cleans junk files and removes registry leftovers in one go, after you choose which. It uses the same backups as the pages below and shows your score before and after. |
| **Startup apps** | **Disable / Enable** any app, the same way Task Manager does (writes the `StartupApproved` flag; the app's own entry is never touched). `.reg` backup first. |
| **Junk files** | **Clean selected** categories. Files older than 24 hours are moved to a quarantine (`%LOCALAPPDATA%\SwordFish\Quarantine`) and deleted for good after 3 days, or when you empty it. Files in use are skipped. |
| **Large files**, **Duplicate files** | **Move to Recycle Bin** or **Delete permanently**, for the files you tick. Nothing is ticked for you, and one copy of a duplicate is always kept. |
| **Registry** | **Remove selected** leftovers. Needs a System Restore point *and* a `.reg` backup of every key; if either fails, nothing is removed. Only the locations the scanner checks can ever be touched. |
| **Safety** | **Undo** any registry change (imports its backup), **Put back** a junk clean-up, **Empty quarantine**. |

| Page | What it shows |
| --- | --- |
| **Health** | A 0–100 score with every deduction explained, plus drives, memory, uptime, Windows version and pending restarts. |
| **Startup apps** | Everything that launches at sign-in: `Run`/`RunOnce` keys for you and all users (64- and 32-bit) and both Startup folders, with the enabled/disabled state from Task Manager and a flag for entries whose program is gone. |
| **Junk files** | Size of your temp folder, Windows temp, the Windows Update download cache, thumbnail cache, crash dumps, error reports and the Delivery Optimization cache. Only files older than 24 hours count as reclaimable. |
| **Large files** | The 20 largest files (up to 200) in your user folder, a drive or a folder you choose. Runs when you press **Find**. |
| **Duplicate files** | Files with identical content (same size, then same SHA-256), grouped, with the copy to keep suggested. Files under 1 MB are left out unless you ask for them. |
| **Registry** | Startup entries pointing to missing programs, "installed" apps whose folder and uninstaller are both gone, broken App Paths and stale SharedDLLs references. Checks are conservative: a finding means the target really is missing. |
| **Safety** | Shows whether SwordFish is elevated, lets you create a restore point, and opens the backups folder. |

## Safety model

All registry changes go through `SafeChangeExecutor` (`src/SwordFish.Core/Safety`):

1. It creates a **System Restore point** (WMI `SystemRestore.CreateRestorePoint`). Registry removals require it. Startup toggles skip it: they are fully reversible from their `.reg` backup, and this keeps them instant and usable without admin rights.
2. It **exports every registry key** the change touches with `reg.exe export` to `%LOCALAPPDATA%\SwordFish\Backups\<timestamp>\`, next to a `manifest.json`. When a change adds a value that didn't exist before, an extra `.reg` that deletes it is saved too, so undo is exact.
3. Only if the backups succeed does it run the change. Otherwise the change is refused and the reason is recorded.

Junk files aren't covered by System Restore, so the junk cleaner moves them into a quarantine instead of deleting them (`Quarantine`, `JunkCleaner` in `src/SwordFish.Core/Actions`). Each move is written to a journal first, so a clean-up that was cut short can still be put back. It never cleans a drive root or a top-level folder, whatever a category says.

Large and duplicate files are deleted by `FileRemover`, which has no undo of its own. Just before deleting, it checks each file again and keeps it if:

- it belongs to Windows, an installed program or SwordFish itself (`FileGuard`),
- its size or date changed since the scan, or
- it is a duplicate and no unchanged copy would be left.

Windows deletes a file for good when it can't be recycled (too big for the bin, or a drive without one). `WindowsFileDeleter` checks the bin's size and stops the shell if it wouldn't recycle: the file is kept and the page says why. If Windows still can't recycle it, Windows asks first.

`RegistryCleaner` refuses any key outside the locations the scanner checks (`Run`/`RunOnce`, `Uninstall`, `App Paths`, `SharedDLLs`), so a bug elsewhere can't turn into deleting an arbitrary key.

The scanners can't change anything even by mistake: they receive `IRegistryReader`, `IFileSystem` and `IFileInventory`, which have no write methods, and the real registry is opened read-only.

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

## Releasing

1. Set `<Version>` in `Directory.Build.props` and add a `## v<version>` section to `CHANGELOG.md`. Those notes become the release page.
2. Merge to `main`, then tag and push: `git tag v1.0.0 && git push origin v1.0.0`.
3. The **Release** workflow runs the tests, builds both downloads, starts each one on a Windows runner to check it launches, and publishes a GitHub Release with the two `.exe` files and `SHA256SUMS.txt`. Versions starting with `0.` or containing `-` (e.g. `1.0.0-rc.1`) are marked as pre-releases.

If you create the release by hand on GitHub instead, that also creates the tag and starts the workflow, which then adds the downloads and notes to your release. To redo a release for an existing tag, run the **Release** workflow by hand from the Actions tab and enter the tag.

Pull requests that touch packaging run the same build without publishing; the downloads appear as workflow artifacts.

To build the downloads locally:

```powershell
dotnet publish src/SwordFish.App -p:PublishProfile=SelfContained       # artifacts/self-contained/SwordFish.exe
dotnet publish src/SwordFish.App -p:PublishProfile=FrameworkDependent  # artifacts/framework-dependent/SwordFish.exe
```

## Why WPF and not WinUI 3

WPF on .NET 10 ships the Windows 11 Fluent theme (`ThemeMode="System"`: Mica-style surfaces, accent colours, light/dark), runs unpackaged as a single `.exe` without the Windows App SDK runtime, and builds on any CI agent. The UI is thin over `SwordFish.Core`, so moving to WinUI 3 later would only replace `SwordFish.App`.

## Roadmap

- Scheduled tasks and services in the startup view; startup impact from boot traces.
- Browser caches and the Recycle Bin in the junk view.
- Scheduled background scans with a tray icon.
