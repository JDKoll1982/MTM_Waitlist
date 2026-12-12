# Repository audit sweep skill

GitHub-ready package for `.github/skills/repository-audit-sweep/`.

## Install

Extract the ZIP at the repository root. It contains:

```text
.github/
└── skills/
    └── repository-audit-sweep/
        ├── SKILL.md
        ├── references/
        │   ├── report-template.md
        │   └── scripts.md
        └── scripts/
            ├── windows-display-state.ps1
            ├── new-audit-run.ps1
            ├── record-display-checkpoint.ps1
            ├── compare-repository-inventory.ps1
            ├── restore-audit-windows-state.ps1
            ├── capture-window-evidence.ps1
            ├── test-audit-report.ps1
            └── test-audit-skill-package.ps1
```

## Included improvements

- A stricter repository-wide audit workflow with explicit scope, approval gates, stop conditions, and evidence rules.
- An updated Windows state script that refuses to overwrite a snapshot unless `-OverwriteExisting` is explicitly supplied.
- Separate named display checkpoints so later testing never replaces the original restore point.
- A restore wrapper that always runs an independent verification and saves both command results.
- A run-folder initializer and before/after source inventory comparison.
- A window screenshot helper based on `PrintWindow`, with focus-preservation and rendering limitations documented.
- The plain-language audit report template and two validation scripts.

## Requirements

- Windows 10/11 for display, registry, UI Automation, and window capture operations.
- Windows PowerShell 5.1 or PowerShell 7 for the included scripts.
- Git and the repository's .NET/WinUI tooling for the actual audit workflow.

Validate the package on Windows before using it in an audit:

```powershell
pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/test-audit-skill-package.ps1
```

The PowerShell syntax checker parses but does not execute scripts. Test display restoration in a non-critical
Windows session before relying on it. The report and screenshot helpers do not prove the correctness of audit
claims; the run must retain and inspect the actual evidence.
