<div align="center">

<img src="docs/logo.png" width="180" alt="OptimizerPro">

# OptimizerPro

**Clean up Windows 11 without handing the keys to a black box.** Every file, app, service and startup
entry is listed with its size and a `[ safe ]` or `[ caution ]` label before anything runs — and
everything reversible is journalled, so it can be undone from one page.

<img alt="Build" src="https://github.com/qebyx/OptimizerPro/actions/workflows/build.yml/badge.svg">
<img alt="Version" src="https://img.shields.io/badge/version-1.2.2-1D6B42?style=flat-square">
<img alt="License" src="https://img.shields.io/badge/license-MIT-1D6B42?style=flat-square">
<img alt="Windows 11" src="https://img.shields.io/badge/Windows%2011-x64-1D6B42?style=flat-square&logo=windows11&logoColor=F3F1E9">
<img alt=".NET" src="https://img.shields.io/badge/.NET-8-1D6B42?style=flat-square&logo=dotnet&logoColor=F3F1E9">
<img alt="No telemetry" src="https://img.shields.io/badge/telemetry-none-1D6B42?style=flat-square">

**[Download for Windows 11 →](dist/OptimizerPro-1.2.2-win-x64.exe)** · 43 MB, one file, no installer ·
[SHA-256](dist/OptimizerPro-1.2.2-win-x64.exe.sha256)

<sub>43 engine tests · zero network calls · unsigned, so Windows SmartScreen asks once — [verify the download](#verify-the-download) first if you want to.</sub>

[How it works](#how-it-works) · [Screenshots](#screenshots) · [Safety model](#safety-model) · [How it compares](#how-it-compares) · [Building](#building) · [What changed](CHANGELOG.md)

</div>

<img src="docs/how-it-works.gif" alt="OptimizerPro: every page of the app in both palettes, captioned" width="820">

## How it works

Four steps, and three of them are yours:

1. **Scan.** The dashboard measures what is actually reclaimable on this PC — not a marketing
   estimate — and lists what is running, installed and scheduled.
2. **Review the plan.** One-click optimisation builds a plan and stops. Every step shows what it
   touches, how many items it affects, how much space it recovers and its own checkbox. Nothing runs
   until you press the button, and nothing is folded into a summary you cannot open.
3. **Apply.** One UAC prompt at launch, then the work happens with a per-step report: what was
   changed, what was skipped, what failed and why. A file held open by a running program is reported
   as skipped.
4. **Undo.** Every registry value, service start type, startup entry and scheduled task change is
   journalled with its previous value. The History page reverses any of them. Application and file
   removals are permanent, and are labelled permanent before you can trigger them.

The 15-second tour above is not a mock-up: the frames are captured by the app's own headless
renderer (`docs/how-it-works.gif` is rebuilt by `tools/make-demo-gif.py`), so it cannot drift from
the interface you download.

## Quick start

1. **Download** the executable above — one self-contained file, nothing to install.
2. **Run it.** Windows asks for administrator rights once, at launch, and then leaves you alone.
3. **Look, then choose.** Every page lists what it found with sizes, risk signals and what each item
   touches.
4. **Undo if you want.** Startup entries, services, scheduled tasks and registry values are journalled
   on the History page, so any of them can be reverted later.

> **Before your first run**, create a restore point — Settings → safety has a one-click checkpoint, and
> the Performance page has `[ create restore point ]`. System Protection is enabled for you if it is off.

### Verify the download

The build is unsigned, so Windows shows *"Windows protected your PC"* on first launch (More info →
Run anyway). Check the file instead of trusting the prompt:

```powershell
Get-FileHash .\OptimizerPro-1.2.2-win-x64.exe -Algorithm SHA256
```

The result must be `51ebe56a9e5171fb10c2ffcdfd9bba47e270857625dafe37b09878a81cca4628`, and the same value
is in [the `.sha256` file](dist/OptimizerPro-1.2.2-win-x64.exe.sha256). If it differs, do not run the
file. If you would rather not trust a binary at all, [build it yourself](#building) — the source in
this repository is the whole program.

## At a glance

|  | What it does |
| --- | --- |
| **One-click, reviewed** | Measures what is actually reclaimable, then builds a plan: every step with what it touches, how many items and how much space, each with its own checkbox. |
| **Junk cleaning** | 44 rules in twelve categories, limited to data Windows or an app regenerates — with the exact folders listed before anything is deleted. |
| **Debloat** | Detected Appx packages by publisher, size and install date, with `[ safe ]` / `[ caution ]` / `[ protected ]` signals and a risk filter. |
| **Startup** | The same `StartupApproved` mechanism Task Manager uses. Nothing is deleted; entries are switched off and can be switched back on. |
| **Performance** | A short, hand-reviewed list of optional services and scheduled tasks with trade-off notes — Windows Update, Defender, networking and audio are blocked in code. |
| **Storage** | Folder sizes, largest files, drive selection and `Optimize-Volume` maintenance that picks retrim or defragment by media type. |
| **History** | A local journal of every change, with undo for everything reversible. |
| **No network** | No account, no telemetry, no analytics, no updater. Every scan and change happens on your PC. |

---

## Screenshots

| Light | Dark |
| --- | --- |
| ![Dashboard](docs/dashboard.png) | ![Dashboard in the dark theme](docs/dashboard-dark.png) |
| ![Junk files](docs/junk.png) | ![Debloat](docs/debloat.png) |

![History and undo](docs/history.png)

<sub>Captured by the headless renderer on the build machine, which is Linux — that is why the host
panel reads Ubuntu. On Windows it reads your own machine.</sub>

## What it does

### One-click optimisation
The dashboard measures what is actually reclaimable on your PC, then builds a plan. Nothing runs until you
have seen the plan: each step with what it touches, how many items it affects and how much space it will
recover, each with its own checkbox. The selection can be configured once in Settings.

### Junk cleaning
Twelve hand-written categories, each limited to data Windows or an application regenerates:

| Category | What it touches |
| --- | --- |
| User temporary files | `%TEMP%` |
| System temporary files | `%SystemRoot%\Temp` |
| Windows Update cache | `SoftwareDistribution\Download` |
| Delivery Optimization cache | the peer-to-peer download cache |
| Thumbnail and icon cache | `thumbcache_*.db`, `iconcache_*.db` |
| Crash dumps | `CrashDumps`, `Minidump`, `LiveKernelReports` |
| Error report queue | WER `ReportQueue`, `ReportArchive`, `Temp` |
| Old Windows logs | `*.etl`, `*.log`, `*.cab` under `Windows\Logs` and `Panther` |
| Graphics shader caches | `D3DSCache`, NVIDIA and AMD caches |
| Browser caches | Chrome, Edge, Brave, Vivaldi, Opera and Firefox cache folders only |
| Chat app caches | Discord and Slack cache folders |
| Recycle Bin | explicit, warned action — it cannot be undone |

Never touched: documents, pictures, downloads, profiles, cookies, history, saved passwords, bookmarks,
sessions, application data, or anything outside a fixed set of disposable roots.

### Debloating
Installed Store and OEM applications are matched against a reviewed catalogue with a plain-language
description, a "what still works afterwards" note and a safety rating. Windows components, drivers,
runtimes, security features, media codecs and the Store itself are blocked in the engine, not merely hidden
in the UI: `DebloatService.IsRemovalAllowed` is the single authority, and it always refuses them.

Removal is per user by default and needs no elevation. Removing the machine-wide provisioned copy is a
separate administrator action.

### Startup management
Registry `Run`/`RunOnce` keys and both Startup folders are listed with publisher, scope and an assessment.
Disabling writes to the same `StartupApproved` values Task Manager uses — the entry is never deleted, so it
can always be switched back on.

### Performance
A short, curated list of optional services (telemetry, fax, remote registry, consumer features, and clearly
explained trade-offs such as Search indexing or SysMain) and optional scheduled tasks. Windows Update,
Defender, the firewall, networking, audio, storage and the service host are protected in code
(`ProtectedComponents`) and never appear as changeable.

### Storage
Real disk usage per folder, the largest files over 100 MB with their age, and disk type detection. Maintenance
uses the Windows-native `Optimize-Volume`, which trims SSDs and defragments hard disks — no hand-rolled disk
manipulation.

### History and undo
Every registry value, service start type, startup entry and scheduled task change is written to a local
journal with its previous value, and can be reversed from the History page. Application and file removals are
permanent and labelled as such rather than pretending otherwise.

---

## Safety model

1. **One deletion gate.** Every file deletion passes `SafePath.IsDeletable`: it must sit inside one of a
   fixed set of disposable roots, must not be a root itself, must not be a symbolic link or junction, and
   must not live under a personal folder name (`Documents`, `Desktop`, `Downloads`, `Pictures`, …). Rules are
   re-validated at deletion time, so a stale scan can never reach something it should not.
2. **Windows is never debloated.** A hard-coded prefix list plus the catalogue's protected list block Windows
   components regardless of what the user selects or what a future catalogue edit says. Both are covered by
   tests.
3. **Reversible by default.** Startup, service and task changes are stored as "previous value" records and
   undone from History. Nothing is deleted to make a change.
4. **Restore point first.** Optionally, a System Restore checkpoint is created before the first change of a
   session. System Protection is switched on for the system drive if it is off (the default state on most
   Windows 11 installs, and the reason a checkpoint is otherwise refused), and Windows' 24-hour checkpoint
   throttle is lifted only for the duration of that call.
5. **Elevated at launch.** The manifest requests `requireAdministrator`, so Windows shows a single UAC
   prompt when the app opens and every scan, service change and restore point works without asking again.
   Actions that need administrator rights still check for it and are excluded from the one-click plan when
   it is not available.
6. **Honest report.** Every step reports what it scanned, what it changed, what succeeded, what failed and
   why. Files held open by a running program are reported as skipped, not silently ignored.

## How it compares

The honest version, checked against each project's own documentation in December 2026:

|  | OptimizerPro | CCleaner Free | BleachBit | Win11Debloat |
| --- | --- | --- | --- | --- |
| Cleans disposable files | Yes | Yes | Yes | No |
| Removes preinstalled apps | Yes, reviewed catalogue | Uninstaller only | No | Yes, scripted |
| Startup, services and scheduled tasks | All three | Startup only | No | Some, scripted |
| Per-change undo journal | Every reversible change | No | No — preview only | Scripted revert |
| Open source | Yes | No | Yes | Yes |
| No account, no network, no usage data | Yes | Usage data | Yes | Yes |
| Interface | Terminal-style GUI | GUI | GUI | PowerShell script + GUI |

**When something else is the better choice** — and the README should say so:

- **You want one button and no decisions.** Use BleachBit with recommended cleaners, or accept
  CCleaner's health check. OptimizerPro always stops for a review, by design.
- **You are debloating a fleet, unattended.** Win11Debloat is a script with command-line parameters and
  audit-mode support; this app is a desktop program.
- **You want 300 Windows privacy settings toggled.** O&O ShutUp10 does that and does it well; OptimizerPro
  keeps a short, reviewed list of services and tasks instead.
- **You are on Windows 10.** Win11Debloat supports it; OptimizerPro targets Windows 11.

**Status, honestly:** 1.2.2, first published 1 December 2026, built by one person. There are no users to
quote yet and no logos to show, so the things worth checking are the code, the 43 tests and the hash above —
all of which you can inspect before running anything.

## What it deliberately does not do

No registry "tweaks", no prefetch deletion, no disabling of services beyond the curated list, no fake
performance scores, no RAM "booster", no cleaning of anything that is not regenerable. If an operation has no
measurable benefit it is not in the application.

## Privacy

There is no server, no account and no analytics. `OptimizerPro` makes no network requests for any feature and
ships no advertising, tracking or crash-reporting SDK. Settings and the change journal live in
`%LOCALAPPDATA%\OptimizerPro` and never leave the machine.

---

## Building

Requires the .NET 8 SDK. Building the Windows executable itself is best done on Windows, but the core engine,
its tests, and even the UI (through a headless Skia renderer) build and run on macOS and Linux.

```bash
dotnet build OptimizerPro.sln -c Release
dotnet test tests/OptimizerPro.Core.Tests
dotnet run --project src/OptimizerPro.App
```

Publish a self-contained Windows build (a single 43 MB executable, no runtime install required):

```bash
dotnet publish src/OptimizerPro.App -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true
```

A framework-dependent build is a few megabytes and needs the .NET 8 Desktop Runtime.

### Verifying the UI without a display

`tests/OptimizerPro.App.Headless` boots the real application with headless Skia rendering, walks every page,
saves a PNG per page in both themes and writes any XAML or binding warnings to `artifacts/ui-log.txt`:

```bash
dotnet run --project tests/OptimizerPro.App.Headless -- artifacts
```

The last run captured 8 pages and 3 dark-theme pages with an empty log. `tools/make-demo-gif.py` turns
those captures into the tour at the top of this page.

## Project layout

```
src/OptimizerPro.Core/           engine, no UI dependencies
  Catalog/                       reviewed bloatware, service and task catalogues (JSON)
  Infrastructure/                SafePath gate, process runner, P/Invoke metrics, journal storage
  Models/                        plain data types shared with the UI
  Services/                      scanners, cleaners, debloat, startup, services, storage, restore points
src/OptimizerPro.App/            Avalonia desktop UI (view-models and views are independent of the engine)
tests/OptimizerPro.Core.Tests/   43 tests covering the safety gate, cleaning, catalogues and planning
tests/OptimizerPro.App.Headless/ headless render harness
tools/                           icon and demo-image generators (Python, no build step)
```

The engine is separated from the UI on purpose: scanning, detection, optimisation and cleanup are ordinary
classes that can be tested without a window, and the UI only orchestrates them.

### Technology

Windows-native mechanisms wherever possible: `GetSystemTimes` and `GlobalMemoryStatusEx` for live metrics
(no WMI polling), `sc.exe` and `schtasks.exe` for service and task state, `Get-AppxPackage` /
`Remove-AppxPackage` for applications, `Optimize-Volume` for storage maintenance, `SHEmptyRecycleBin` for the
bin, and the documented `StartupApproved` registry layout for startup entries.

The UI is [Avalonia](https://avaloniaui.net) with a hand-written theme on top of Fluent, which keeps the
interface testable on other platforms while the app itself stays a plain Windows desktop executable. There
are no other UI dependencies: no icon fonts, no icon packs, no embedded typeface.

### Interface

The whole interface is one idea: it looks like a terminal, because a terminal is the cheapest, fastest,
clearest interface Windows has. It borrows the density and honesty of btop, lazygit and k9s, and the calm
paper-like layout of modem websites.

- **Monospace only.** One family, `Cascadia Mono` with `Consolas`, `DejaVu Sans Mono`, `Menlo` and
  `monospace` behind it. Hierarchy comes from weight, colour and spacing instead of size, so text stays on a
  predictable grid.
- **Single-line frames.** Panels are drawn with box-drawing glyphs: `┌─ title ────── meta ─┐` at the top,
  hairlines down the sides, `└──────────────────┘` underneath. No rounded corners, no drop shadows, no cards.
- **ASCII controls.** Checkboxes are `[x]` and `[ ]`, buttons are `[ label ]`, progress is
  `[####........]`, and each page is one glyph and one numbered key away (`1`-`8`).
- **A safety signal on every row.** Anything that can be deleted, disabled or turned off carries a
  `[ safe ]` or `[ caution ]` chip with a short note — "safe to turn off", "permanent once removed",
  "cannot be removed" — so the decision never depends on guessing.
- **One row of chrome per page.** A single-line title, one compact balance/action row and then the list.
  No breadcrumbs, no cards, no nested panels, no decoration competing with the content.
- **Semantic colour only.** Green means safe or done, amber means needs a decision, red means a warning, grey
  means secondary information. Nothing is coloured to decorate.
- **Two palettes.** Dark is a near-black screen (`#0A0B0A`) with warm grey ink and a muted green accent; light
  is warm paper (`#F3F1E9`) with dark ink and a deeper green. Both follow the Windows theme unless pinned on
  the settings page.

The four controls that make this work live in `src/OptimizerPro.App/Controls` (`AsciiPanel`, `AsciiBar`,
`AsciiCheck`, `RiskChip`); the entire visual language is in `src/OptimizerPro.App/Styles/Theme.axaml`.

## Limitations

- Windows-only features (Appx removal, services, tasks, restore points, volume optimisation, Recycle Bin) are
  guarded and report plainly when unavailable; the app still runs elsewhere for development and review.
- The interface is verified by headless rendering of every page in both themes and by the engine's tests,
  not yet by hand on a live Windows 11 installation. Treat 1.2.2 as an auditable 1.x, not a finished
  consumer product.
- Removed applications are not restored by the app's undo system; reinstall them from the Microsoft Store.

## Contributing

Bug reports and pull requests are welcome — the engine, its tests and the headless UI harness build on any
platform. Start with [CONTRIBUTING.md](CONTRIBUTING.md) and [SECURITY.md](SECURITY.md).

**If this is the optimiser you were looking for, star the repository.** With no users to quote and no
budget for ads, a star is the only signal that tells the next person this is worth the download — and it is
the one thing on this page you can do in a single click.

## License

MIT — see [LICENSE](LICENSE).
