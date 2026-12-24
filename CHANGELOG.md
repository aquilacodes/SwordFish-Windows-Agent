# Changelog

Each `## v<version>` section becomes the notes of that GitHub Release. Add the section before pushing the tag; the release workflow refuses to run without it.

## v1.1.0

Find out what is filling up your drive, and delete it without leaving SwordFish.

### Downloads

- **SwordFish-1.1.0-win-x64.exe**: the one most people want. A single file with .NET built in; nothing to install, just run it.
- **SwordFish-1.1.0-win-x64-needs-dotnet10.exe**: a much smaller download for PCs that already have the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).
- **SHA256SUMS.txt**: checksums to verify your download.

SwordFish isn't code-signed yet, so Windows SmartScreen may say it "protected your PC". Choose **More info**, then **Run anyway**.

### What's new

- **Large files**: lists the 20 largest files in your user folder, a drive or any folder you choose. You can show up to 200.
- **Duplicate files**: finds files with exactly the same content, even if their names differ. It suggests which copy to keep and never deletes the last one.
- On both pages, tick files and choose **Move to Recycle Bin** or **Delete permanently**. SwordFish asks first, and nothing is ticked for you.

### Good to know

- Files deleted on these pages don't go to SwordFish's quarantine, so they can't be put back from the Safety page. Use the Recycle Bin instead. Permanent deletion can't be undone.
- If a file can't go to the Recycle Bin, for example because it's too big, SwordFish keeps it and tells you.
- Files that belong to Windows or installed programs are never listed. Online-only cloud files are skipped, because they take up no space.
- The duplicate finder also skips app data and developer folders such as `node_modules` and `.git`, where identical files are normal.

## v1.0.0

The first stable release. SwordFish can now fix what it finds from one button.

### Downloads

- **SwordFish-1.0.0-win-x64.exe**: the one most people want. A single file with .NET built in; nothing to install, just run it.
- **SwordFish-1.0.0-win-x64-needs-dotnet10.exe**: a much smaller download for PCs that already have the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).
- **SHA256SUMS.txt**: checksums to verify your download.

SwordFish isn't code-signed yet, so Windows SmartScreen may say it "protected your PC". Choose **More info**, then **Run anyway**.

### What's new

- **Tune up**: a button on the Health page that cleans junk files and removes registry leftovers in one go. You choose what to fix first, and see your score before and after. Everything it does can be undone from Safety.
- If many apps start at sign-in, the tune-up points you to them. It never turns any off for you.
- **App icon**: SwordFish has its own icon in File Explorer, the taskbar and the title bar.

### Fixed

- If SwordFish closed during a junk clean-up, the files it had already moved could not be put back from the app, and were never deleted. They now appear on the Safety page like any other clean-up.

## v0.3.0 (beta)

A fresher look that fits in with Windows 11. It uses only the styling built into Windows, so the download stays the same size. Scanning and the safety features are unchanged.

### Downloads

- **SwordFish-0.3.0-win-x64.exe**: the one most people want. A single file with .NET built in; nothing to install, just run it.
- **SwordFish-0.3.0-win-x64-needs-dotnet10.exe**: a much smaller download for PCs that already have the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0).
- **SHA256SUMS.txt**: checksums to verify your download.

SwordFish isn't code-signed yet, so Windows SmartScreen may say it "protected your PC". Choose **More info**, then **Run anyway**.

### What's new

- **Windows 11 look**: Mica window background and a custom title bar. Light mode, dark mode and your accent colour follow your Windows settings.
- **Cleaner sidebar** with a count next to each page: startup apps, junk you can clean and registry leftovers.
- **Grouped lists** on every page, laid out like Windows Settings.
- **Startup apps** now use on/off switches.
- **Junk files** shows the size of each category on the right and dims categories with nothing to clean.
- **Registry leftovers** shows an icon, a plain description and the key for each entry, with **Select all** and **Select none**.
- **Safety** groups your undo history, the junk quarantine and protection tools.
- Messages after a change appear in a bar you can dismiss.
- A short animation when you switch pages. It's skipped if you've turned off animations in Windows.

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
