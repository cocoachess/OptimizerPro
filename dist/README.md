# OptimizerPro 1.2.2 — Windows build

Ready-to-run build for **Windows 11 (x64)**. Nothing to install.

## Run it

1. Download `OptimizerPro-1.2.2-win-x64.exe`.
2. Double-click it. Windows asks for administrator rights once, at launch, and the app then runs
   elevated for the whole session — services, scheduled tasks, restore points and volume optimisation
   all need it.
3. The first window is the dashboard; `1`–`8` switch pages.

The file is a self-contained single-file executable: the .NET runtime is bundled inside, so no
prerequisites are needed. It is unsigned, so Windows SmartScreen shows *"Windows protected your PC"* on
first launch — choose **More info → Run anyway**. You can verify the download with the `.sha256` file
next to it:

```powershell
Get-FileHash .\OptimizerPro-1.2.2-win-x64.exe -Algorithm SHA256
```

## New in 1.2.2

- **A new mark.** An outlined cog with a lightning bolt cutting through it, in near-black ink on warm
  paper. The bolt sits in a paper gap, so it reads as punching through the gear. It is used for the
  window, the executable and the desktop shortcut.
- The icon renders its small sizes separately, so the cog stays sharp in the taskbar at 32 px and
  legible at 16 px.

## New in 1.2.1

- A new mark: two four-pointed stars, one in paper ink and a smaller one in the accent green crossing
  its arm (replaced in 1.2.2). It is used for the window, the executable and the desktop shortcut.
- The README was rewritten around a download button, a quick start and an at-a-glance feature table,
  and its download link now points at this build.

## New in 1.2.0

- A logo and Windows icon: the interface's `[ ]` frame closed into a bold square around the block it
  holds, in the app's green and warm paper ink.
- Settings → shortcut → `[ create desktop shortcut ]` puts the app on your desktop.
- The app now starts elevated: one UAC prompt at launch instead of one per action, so services, tasks,
  restore points and volume optimisation are available immediately.

## New in 1.1.1

- **Create restore point works on stock Windows 11.** System Protection is off for `C:` on most installs,
  and Windows refuses every checkpoint until it is on — that was the "Windows could not create a restore
  point" failure. The button now turns System Protection on for the system drive, lifts the 24-hour
  checkpoint cadence for the length of the call, and falls back to the System Restore API when the
  PowerShell cmdlet fails. When something still blocks it, the message names the cause (disabled
  services, not enough reserved space, a Volume Shadow Copy error, a policy block) and the Windows
  detail is shown under the button.

## New in 1.1.0

- Every page is a title, one compact action row and the list — the breadcrumb, duplicate headers and
  oversized number blocks are gone.
- Every actionable row carries a safety signal: `[ safe ]`, `[ caution ]` or `[ protected ]` with a short
  note, on junk categories, debloat apps, startup entries, services, scheduled tasks, the review sheet and
  every Settings option.
- Debloat gained risk filters (`all` / `safe` / `caution`); Startup gained a search box.
- Each sidebar page has a single ASCII glyph, and light/dark share one footer row.

Full list: [../CHANGELOG.md](../CHANGELOG.md).

## What it does, and does not do

- Cleans disposable files (temp, update cache, thumbnails, crash dumps, browser caches), removes
  preinstalled applications you select, controls optional services / scheduled tasks / startup programs,
  and runs `Optimize-Volume` maintenance.
- Shows every step of the one-click plan — what it touches, how many items, how much space — before
  anything runs.
- Journals every change to `%LOCALAPPDATA%\OptimizerPro` and can reverse registry, service, task and
  startup changes. Application and file removals are permanent and labelled as such.
- Never removes Windows components, drivers, security features or input/network essentials, and never
  disables Windows Update, Defender, the firewall, audio or the service host.
- No account, no telemetry, no network activity, no registry "tweaks", no fake speed scores.

## Uninstall

Delete the `.exe`, then delete `%LOCALAPPDATA%\OptimizerPro` (settings and the change journal). Undo
everything you changed first, from the History page, if you want your PC exactly as it was.
