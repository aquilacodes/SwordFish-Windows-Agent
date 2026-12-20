# Changelog

Each `## v<version>` section becomes the notes of that GitHub Release. Add the section before pushing the tag; the release workflow refuses to run without it.

## v0.2.0 (beta)

First public beta of SwordFish, an all-in-one maintenance app for Windows 11.

### Downloads

- **SwordFish-0.2.0-win-x64.exe**: the one most people want. A single file with .NET built in; nothing to install, just run it.
- **SwordFish-0.2.0-win-x64-needs-dotnet10.exe**: a much smaller download for PCs that already have the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).
- **SHA256SUMS.txt**: checksums to verify your download.

SwordFish isn't code-signed yet, so Windows SmartScreen may say it "protected your PC". Choose **More info → Run anyway**.

### What it does

- **Health score** from 0 to 100, with every deduction explained: disk space, memory, startup load, junk files, registry leftovers, pending restarts and uptime.
- **Startup apps**: see everything that starts at sign-in, and turn apps off or on the same way Task Manager does.
- **Junk files**: measure and clean temp files, the Windows Update cache, thumbnail cache, crash dumps, error reports and the Delivery Optimization cache. Cleaned files go to a quarantine for 3 days first, so you can put them back.
- **Registry leftovers**: find and remove entries left by apps you uninstalled: broken startup entries, orphaned uninstall entries, broken App Paths and stale shared-DLL records.

### Safety

- Scanning only reads; nothing changes until you click a fix.
- Removing registry entries first creates a System Restore point and saves a `.reg` backup of every key. If either fails, nothing is removed.
- Every change can be undone from the **Safety** page.

### Known limitations

- Removing registry leftovers and cleaning system folders (Windows temp, Update cache) need administrator rights. Use **Safety → Restart as administrator**.
- Windows creates at most one restore point per 24 hours by default, so several clean-ups in one day share a restore point. The `.reg` backups are always made.
- x64 only.

If SwordFish hits an error, details are saved to `%LOCALAPPDATA%\SwordFish\crash.log`. Please attach that file when you report a problem.
