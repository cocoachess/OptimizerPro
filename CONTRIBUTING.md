# Contributing

Thanks for looking. OptimizerPro is a small project and every change is judged by one rule:
**nothing happens to a user's PC that they could not see coming, and everything reversible stays
reversible.**

## Before you open a pull request

- **Build:** `dotnet build OptimizerPro.sln -c Release`
- **Test:** `dotnet test tests/OptimizerPro.Core.Tests -c Release`
- **Render the UI:** `dotnet run --project tests/OptimizerPro.App.Headless -- artifacts` — every page
  is captured in both themes and any XAML or binding warning is written to `artifacts/ui-log.txt`.
  A pull request that touches XAML is expected to leave that log empty.

If you cannot run the headless renderer on your machine, say so in the pull request and CI will
still build and test the engine.

## What a good change looks like

- **Safety first.** Every new deletion path must go through `SafePath.IsDeletable`, and every new
  change type must either be journalled with its previous value or labelled permanent in the UI.
  Windows components, drivers, security features and input/network essentials are never removable.
- **No network, no telemetry.** Anything that phones home will be rejected.
- **Measure, don't claim.** If a feature promises a speed or space improvement, it must report what
  it actually measured.
- **Match the interface.** Monospace, single-line frames, `[x]` / `[ ]`, `[ label ]`, one glyph per
  page, and a `[ safe ]` / `[ caution ]` / `[ protected ]` chip on anything actionable.
- **Tests.** Engine changes need a test that fails without the change. Safety-gate and catalogue
  changes need one either way.

## Reporting a problem

Open an issue with the version from the status bar, what you expected, what happened, and the
message the app showed. Never paste personal paths, usernames or the contents of a restore point.

## Licence

By contributing you agree that your work is released under the MIT licence in `LICENSE`.
