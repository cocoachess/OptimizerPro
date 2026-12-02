# Changelog

## 1.2.2 — 2026-12-02

### Interface

- **A new mark.** The logo is now the app's own idea drawn as a single shape: an outlined cog with a
  lightning bolt cutting through it, in near-black ink on warm paper. The bolt sits in a paper-coloured
  gap, so it reads as punching through the gear rather than sitting on top of it. It replaces the
  overlapping stars on the icon, the window title bar and the desktop shortcut.
- **Legible in the taskbar.** `tools/make-icon.py` still draws the mark from geometry, and now renders
  sizes separately: a heavier stroke for 32 px and a snapped, pixel-aligned version for 16 px, where an
  averaged render of the thin cog outline faded to grey.

## 1.2.1 — 2026-12-02

### Interface

- **A new mark.** The logo is now two four-pointed stars, slightly overlapping: a large one in the paper
  ink and a smaller one in the accent green crossing its arm. It replaces the framed block in the icon,
  the window title bar and the desktop shortcut. `tools/make-icon.py` still draws it from polygons, so the
  points survive down to 16 px.
- **A README worth reading.** The repository page now opens with the logo, a one-line promise, status
  badges, a download button, a quick start and an at-a-glance table, followed by the screenshots in both
  themes. The download link points at the current build again — it had been left on a release that was
  replaced.

## 1.2.0 — 2026-12-02

### Interface

- **A mark of its own.** The app now has a logo: the interface's own `[ ]` frame closed into a bold square
  around the block it holds, drawn in the light-theme accent green with the warm paper ink of the light
  palette. It ships as a four-size Windows icon, is used for the window and the executable, and is drawn
  by `tools/make-icon.py` from rectangles, so every edge lands on a pixel.
- **Desktop shortcut.** Settings has a `[ create desktop shortcut ]` action that puts a shell link to this
  executable on the desktop, using the new icon. Deleting the shortcut removes nothing else.

### Behaviour

- **The app opens elevated.** The manifest now requests `requireAdministrator`: Windows asks once at
  launch instead of per action, so services, scheduled tasks, restore points and volume optimisation work
  immediately. The standard-user paths remain in place for any environment that ignores the manifest, and
  the "restart as administrator" button only appears when needed.

## 1.1.1 — 2026-12-02

### Fixes

- **Create restore point now works on stock Windows 11.** System Protection is off for `C:` on most
  installs, and Windows refuses every checkpoint until it is on, which is why the button could only
  report "Windows could not create a restore point". The button now turns System Protection on for the
  system drive, lowers the 24-hour checkpoint cadence for the length of the call, falls back to the
  System Restore API when the PowerShell cmdlet fails, and then explains the real cause (services
  disabled, not enough reserved space, a Volume Shadow Copy error, a policy block) instead of the
  generic line. The Windows detail is shown under the button.

## 1.1.0 — 2026-12-02

Simpler pages and a safety signal on every action. No engine changes.

### Interface

- **Simpler pages.** Every page is now a title line, one compact balance/action row and the list. The
  breadcrumb, the duplicate headers and the oversized number blocks are gone; the information that
  matters is on one screen instead of three panels deep.
- **A risk signal on every actionable row.** The new `RiskChip` control prints `[ safe ]`,
  `[ caution ]` or `[ protected ]` with a short note ("safe to turn off", "permanent once removed",
  "cannot be removed"). It is shown on junk categories, debloat applications, startup entries, services,
  scheduled tasks, the one-click review sheet and every Settings option.
- **Quieter navigation.** Each sidebar page now has a single ASCII glyph (`~ # * > + = @ %`); light and
  dark sit on one footer row and the shortcut hint stays out of the way.
- **Filters where they help.** Debloat gained risk filters (`all` / `safe` / `caution`) next to the
  detected/all switch, and Startup gained a search box, so long lists are narrowed rather than scrolled.
- **Tighter text.** List rows keep one line of description and one line of "what it touches"; longer
  explanations are trimmed with an ellipsis instead of pushing the next row off screen.

## 1.0.0 — 2026-12-02

First release. A Windows 11 optimiser you can audit: it shows the plan before it runs and can take it
back afterwards.

### Interface

- Monospace-only ASCII theme: single-line box-drawn frames with the title in the border, `[x]` / `[ ]`
  toggles, `[ label ]` bracket buttons and `[####......]` bars. Hierarchy from weight and colour, not
  size.
- Two palettes — dark near-black screen and warm paper light — following the Windows theme or pinned in
  Settings.
- Sidebar with numbered pages and `1`–`8` keyboard shortcuts, breadcrumb header and a one-line status
  bar (`[ok]`, `[..]`, `[!!]`).
- No icon fonts, icon packs or embedded typefaces; the mono stack is Cascadia Mono → Consolas →
  DejaVu Sans Mono → Menlo → monospace.

### Features

- **Dashboard** — live CPU, memory and disk from `GetSystemTimes` / `GlobalMemoryStatusEx`, plus what is
  actually reclaimable right now.
- **Junk files** — rule-driven scan (temp, Windows Update cache, Delivery Optimization, thumbnails, crash
  dumps, error reports, browser caches, Recycle Bin) with per-rule detail, sizes and admin-only marking.
- **Debloat** — reviews detected Appx packages by publisher, size and installed date; removals are
  per-user and require explicit selection.
- **Startup** — `StartupApproved` registry toggling, the same mechanism Task Manager uses; nothing is
  deleted.
- **Performance** — a short hand-reviewed list of optional services and scheduled tasks with trade-off
  notes and protected components blocked in code.
- **Storage** — folder sizes with share bars, largest files, drive selection, and `Optimize-Volume`
  maintenance that picks retrim or defragment by media type.
- **History** — local change journal with undo for every reversible change.
- **Settings** — one-click composition, restore-point and confirmation policy, elevation, theme, and the
  data folder.

### Safety

- Deletion passes a single validator: fixed disposable roots only, never a root itself, never links or
  junctions, never a personal folder or anything beneath one, re-checked at the moment of deletion.
- Optional restore point before the first change of a session.
- Elevation per action, never at startup.

### Verification

- 43 engine tests covering path safety, junk rules, planning, journalling and undo.
- Debug and Release builds clean, 0 warnings.
- Every page rendered headlessly in both themes with 0 XAML or binding warnings.
