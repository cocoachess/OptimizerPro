# Security

## Reporting a vulnerability

Open a private report through GitHub's **Security → Report a vulnerability** tab on this repository.
Please do not open a public issue for anything that could let a crafted file, path or catalogue
entry reach data outside the disposable roots.

Expect a first reply within a few days. There is no bounty.

## What the app is allowed to touch

- Deletions must pass `SafePath.IsDeletable`: a fixed set of disposable roots only, never a root
  itself, never a link or junction, never a personal folder or anything beneath one, re-validated at
  the moment of deletion.
- Registry, service, startup and scheduled-task changes are journalled with their previous value
  and can be undone from the History page.
- Windows components, drivers, security features and input/network essentials are refused in the
  engine, not merely hidden in the interface.
- The app makes no network requests and ships no updater, analytics or crash-reporting SDK.

## Verifying a build

Every published executable is unsigned and carries a SHA-256 beside it:

```powershell
Get-FileHash .\OptimizerPro-1.2.2-win-x64.exe -Algorithm SHA256
```

Compare the result with `dist/OptimizerPro-1.2.2-win-x64.exe.sha256`. To build the binary yourself
instead, see [Building](README.md#building) — the source in this repository is the whole program.
