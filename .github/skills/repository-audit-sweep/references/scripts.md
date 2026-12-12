# Repository audit sweep scripts

All scripts live in `.github/skills/repository-audit-sweep/scripts/`. They are designed for Windows PowerShell
5.1 or PowerShell 7 on Windows. Run them from the repository root unless a command says otherwise. They write
evidence to an external run directory; they do not write business data.

## Script index

| Script | Purpose | Changes Windows settings? | Main output |
| --- | --- | --- | --- |
| `windows-display-state.ps1` | Save, show, verify, or restore the machine's captured display/accessibility state | Only `-Action restore` changes settings | JSON snapshot / restore and verify output |
| `new-audit-run.ps1` | Create a unique external run folder and capture Git metadata and the baseline source inventory | No | `run-metadata.json`, Git status and inventory under `baseline/` |
| `record-display-checkpoint.ps1` | Capture a named point-in-time snapshot after a manual display/theme/text-size change | No | Full snapshot, metadata sidecar, and `display-checkpoints/index.csv` |
| `restore-audit-windows-state.ps1` | Run restore and then independent verify, preserving both logs and exit codes | Yes; calls `windows-display-state.ps1 -Action restore` | `restore-verification.json`, restore and verify output logs |
| `capture-window-evidence.ps1` | Capture a process window with Win32 `PrintWindow` without activating/focusing it | No | PNG and JSON sidecar |
| `compare-repository-inventory.ps1` | Create final source inventory and compare path counts to the initial inventory | No | Final inventory and path comparison JSON |
| `test-audit-report.ps1` | Check report headings, final action section, and unresolved placeholders | No | PASS/FAIL and exit code |
| `test-audit-skill-package.ps1` | Check package files and parse all PowerShell scripts without executing them | No | PASS/FAIL and exit code |

## 1. Create a run folder and baseline inventory

```powershell
pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/new-audit-run.ps1 `
  -RepositoryPath . `
  -OutputRoot "$env:LOCALAPPDATA\RepositoryAuditSweep\Runs"
```

The script creates a unique timestamped child directory. It refuses to overwrite an existing run directory and
refuses an output root inside the repository. The folder contains:

- `run-metadata.json` — local run metadata, starting commit, branch, inventory counts, and environment details.
- `baseline/git-status.txt` — the initial `git status --porcelain` listing, including staged, unstaged, and
  untracked paths.
- `baseline/git-diff-stat.txt` — summary of unstaged tracked-file changes.
- `baseline/git-diff-cached-stat.txt` — summary of staged changes.
- `baseline/repository-inventory.json` — paths and counts for `.cs`, `.xaml`, `.resw`, `.ps1`, `.cmd`, `.sql`,
  and `.md`, excluding `.git`, `bin`, `obj`, `artifacts`, `node_modules`, `.vs`, and `.idea`.
- Empty `logs/`, `screenshots/`, `display-checkpoints/`, and `automation/` folders for evidence.

The helper does not save complete source diffs, inspect file contents for secrets, run builds/tests, or capture
the Windows-state snapshot. Inspect staged and unstaged diffs separately. Save the Windows baseline using
`windows-display-state.ps1` as described in `SKILL.md`.

## 2. Capture display checkpoints

Capture one checkpoint after each manual test condition. Use unique, simple labels:

```powershell
pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/record-display-checkpoint.ps1 `
  -RunDirectory "$run" -Label "scale-150" `
  -Notes "Windows Settings showed 150 percent; application opened and screens inspected."
```

A checkpoint is captured with the companion state script's `show` action. It does not alter the system and
does not overwrite `windows-state-baseline.json`. It stores a full state JSON under `display-checkpoints/`,
creates a `.meta.json` sidecar, and appends a row to `display-checkpoints/index.csv`.

**Important:** The checkpoint JSON is itself a restorable snapshot. Do not accidentally use one of the
intermediate checkpoint files as the original state to restore. Phase 6 must restore only from the original
`windows-state-baseline.json`. Enter the display percentage shown in Windows Settings in `-Notes`; the raw DPI
registry values in the snapshot are not guaranteed to equal that percentage.

## 3. Restore the original state and verify it

```powershell
pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/restore-audit-windows-state.ps1 `
  -StatePath "$run\windows-state-baseline.json" `
  -EvidenceDirectory "$run\restore-evidence"
```

The wrapper runs `restore`, then `verify` regardless of the restore command's exit code. It writes:

- `restore-output.txt` — restore output and errors.
- `verify-output.txt` — the independent verify output and errors.
- `restore-verification.json` — timestamps, both exit codes, both outputs, and the final verdict.

Exit codes: `0` only when restore and verify both exit `0`; `1` when a difference remains or restore fails;
`2` when the state script reports an operation/usage failure. A non-zero exit is a stop condition. The wrapper
cannot guarantee recovery if a monitor is disconnected, a driver rejects the mode, or Windows defers DPI
changes until sign-out. Inspect the evidence and restore settings manually before continuing.

The wrapper deliberately has no `-WhatIf` mode: a dry-run sweep must not call this restore wrapper unless it
has actually changed Windows settings. It is safe to verify the original snapshot read-only at the end.

## 4. Capture window evidence without stealing focus

```powershell
pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/capture-window-evidence.ps1 `
  -ProcessId 12345 -OutputPath "$run\screenshots\01-startup.png"
```

Use `-WindowHandle 0x...` when the application process has multiple windows or its main-window handle is not
available. The optional PID, if supplied with a handle, is checked against the HWND's owning process.

The helper obtains the current window rectangle and calls `PrintWindow`; it never calls `SetForegroundWindow`,
sends input, clicks, or changes focus. It first tries the commonly used `PW_RENDERFULLCONTENT` value (`2`)
and falls back to the documented full-window default (`0`) only if the first call reports failure. The flag value
`2` is not listed among the flags in the public `PrintWindow` documentation, so treat it as best-effort. Even a
successful return can produce blank or incomplete output for GPU-composited windows. Inspect the PNG before
calling it proof. The helper can block while the target application services its print request.

## 5. Compare the final repository inventory

```powershell
pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/compare-repository-inventory.ps1 `
  -RepositoryPath . `
  -BaselineInventoryPath "$run\baseline\repository-inventory.json" `
  -OutputDirectory "$run\final-inventory"
```

This writes `repository-inventory-final.json` and `inventory-comparison.json`. It compares source paths and
counts only: `AddedFiles` and `RemovedFiles` are path additions/removals. Edits to existing files are not
counted by this helper and must be reviewed through Git diff.

## 6. Validate the final report

```powershell
pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/test-audit-report.ps1 `
  -Path .\audit-report-2026-12-12-2359.md
```

The report checker requires the template's core headings, requires `What you need to do` to be the final
heading, and rejects unresolved angle-bracket placeholders and TODO/TBD markers. It does not verify that the
report's evidence is genuine or that a `PASS` claim is correct.

## 7. Validate the skill package and script syntax

```powershell
pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/test-audit-skill-package.ps1
```

The checker verifies the expected files and uses the PowerShell language parser against every `.ps1` under the
skill's `scripts/` directory. It does not execute the scripts or replace a Windows integration test.

## Display-state script actions and limits

```powershell
# Capture original baseline (do this exactly once per run; existing files are protected)
pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/windows-display-state.ps1 `
  -Action save -Path "$run\windows-state-baseline.json"

# Inspect current state as JSON
pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/windows-display-state.ps1 -Action show

# Compare current state with the saved snapshot (0 = match; 1 = drift)
pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/windows-display-state.ps1 `
  -Action verify -Path "$run\windows-state-baseline.json"

# Restore and post-restore-check (0 = restored; 1 = remaining drift; 2 = operation failure)
pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/windows-display-state.ps1 `
  -Action restore -Path "$run\windows-state-baseline.json"
```

Saving to an existing path is refused unless `-OverwriteExisting` is explicitly supplied; do not use that switch
for the run's original baseline. New saves use schema version 3. Existing version-2 snapshots remain supported, with the limits of the older
format. Restore is tied to the computer and Windows user by default; `-AllowDifferentIdentity` is an explicit
escape hatch and should not be used for an ordinary audit. The script captures raw DPI registry values, not a
reliable UI scale percentage. `MinAnimate` is not a full inventory of all animation effects. Some user-profile
DPI/text-scale changes may not fully apply until sign-out/sign-in. Display restore can fail when a saved monitor
is disconnected or the driver no longer supports the saved mode.
