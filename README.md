<div align="center">

<img src="docs/logo.png" width="240" alt="OptimizerPro">

# OptimizerPro

**A Windows 11 optimiser you can audit.** It shows exactly what it will clean, disable or remove
before it touches anything — and can take the change back afterwards.

<img alt="Windows 11" src="https://img.shields.io/badge/Windows%2011-x64-1D6B42?style=flat-square&logo=windows11&logoColor=F3F1E9">
<img alt="Version" src="https://img.shields.io/badge/version-1.2.2-1D6B42?style=flat-square">
<img alt="License" src="https://img.shields.io/badge/license-MIT-1D6B42?style=flat-square">
<img alt=".NET" src="https://img.shields.io/badge/.NET-8-1D6B42?style=flat-square&logo=dotnet&logoColor=F3F1E9">
<img alt="No telemetry" src="https://img.shields.io/badge/telemetry-none-1D6B42?style=flat-square">
<img alt="No installer" src="https://img.shields.io/badge/installer-none%2C%20single%20file-1D6B42?style=flat-square">

### **[Download the Windows 11 build →](dist/OptimizerPro-1.2.2-win-x64.exe)**

[Run notes and checksum](dist/README.md) · [What changed](CHANGELOG.md) · [How it stays safe](#safety-model)

</div>

## Quick start

1. **Download** the executable above — one self-contained file, nothing to install.
2. **Run it.** Windows asks for administrator rights once, at launch, and then leaves you alone.
3. **Look, then choose.** Every page lists what it found with sizes, risk signals and what each item
   touches. Nothing runs until you press the button, and nothing is hidden in a summary.
4. **Undo if you want.** Startup entries, services, scheduled tasks and registry values are journaled on
   the History page, so any of them can be reverted later.

> **Before your first run**, create a restore point — Settings → safety has a one-click checkpoint, and
> the Performance page has `[ create restore point ]`. System Protection is enabled for you if it is off.

| Light | Dark |
| --- | --- |
| ![Dashboard](docs/dashboard.png) | ![Dashboard in the dark theme](docs/dashboard-dark.png) |
| ![Junk files](docs/junk-files.png) | ![Storage](docs/storage.png) |

## At a glance

|  | What it does |
| --- | --- |
| **One-click, reviewed** | Measures what is actually reclaimable, then builds a plan: every step with what it touches, how many items and how much space, each with its own checkbox. |
| **Junk cleaning** | Twelve rule-driven categories limited to data Windows or an app regenerates — with the exact folders listed before anything is deleted. |
| **Debloat** | Detected Appx packages by publisher, size and install date, with `[ safe ]` / `[ caution ]` / `[ protected ]` signals and a risk filter. |
| **Startup** | The same `StartupApproved` mechanism Task Manager uses. Nothing is deleted; entries are switched off and can be switched back on. |
| **Performance** | A short, hand-reviewed list of optional services and scheduled tasks with trade-off notes — Windows Update, Defender, networking and audio are blocked in code. |
| **Storage** | Folder sizes, largest files, drive selection and `Optimize-Volume` maintenance that picks retrim or defragment by media type. |
| **History** | A local journal of every change, with undo for everything reversible. |
| **No network** | No account, no telemetry, no analytics, no updater. Every scan and change happens on your PC. |

---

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

Publish a self-contained Windows build (a single ~94 MB executable, no runtime install required):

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
- The UI in this repository was verified by headless rendering of every page in both themes, not by manual
  use on a live Windows 11 installation.
- Removed applications are not restored by the app's undo system; reinstall them from the Microsoft Store.

## License

MIT — see [LICENSE](LICENSE).
