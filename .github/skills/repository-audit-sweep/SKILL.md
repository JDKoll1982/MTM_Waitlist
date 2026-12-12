---
name: 'repository-audit-sweep'
description: 'Audit the entire repository with every applicable audit skill, make only verified low-risk corrections that preserve established application contracts, test the running application where possible, restore Windows display and accessibility settings, and write a dated plain-language report at the repository root. Use when asked to run all audits across the whole repository, sweep the repository, or produce a dated audit report.'
disable-model-invocation: true
argument-hint: '[--dry-run] [--all] [--no-runtime] [--out <folder>]'
---

# Repository audit sweep

One run takes the whole repository through every required audit skill, applies only corrections that are
supported by evidence and preserve existing application contracts, proves the result through builds, tests,
and read-only runtime checks where possible, restores the machine's original Windows display and accessibility
state, and writes one dated report at the repository root in plain English.

The run is **audit first, change second, proof third, report last**. A scanner finding is never treated as a
defect until it has been read in its actual source and layout context. Nothing is claimed as verified unless it
was actually exercised and the evidence was retained.

## Invocation flags

| Flag | Default | Meaning |
| --- | --- | --- |
| `--dry-run` | off | Audit, build, test, and report only. Do not edit repository files and do not change Windows settings. Read-only runtime checks may still be performed unless `--no-runtime` is also set. |
| `--all` | off | Add the two optional audits listed below, read-only. |
| `--no-runtime` | off | Do not launch or drive the application. Every runtime row must be `NOT TESTED` with the reason. |
| `--out <folder>` | a new folder under `%LOCALAPPDATA%\RepositoryAuditSweep\Runs` | Use this external folder as the evidence root. It must not be inside the repository. |

Create a unique timestamped child folder under the selected evidence root. Never reuse a previous run folder.

## What this run is allowed to do

| Allowed | Conditions |
| --- | --- |
| Change Windows display resolution, display arrangement, display scale, Windows text size, app theme, High Contrast, and the specific minimize/maximize animation preference being tested | Capture the original state once before any change. Record each test plateau separately. Restore the original snapshot before writing the final report and independently verify it. Prefer manual Windows Settings changes; do not write experimental values directly to the registry. |
| Change application code and XAML | Only for a confirmed defect with a low-risk correction that preserves what a person sees and does, public names, bindings, automation IDs, keyboard behaviour, navigation, resources, and workflow. If the correction cannot meet those conditions, do not make it in this sweep. |
| Add or correct tests | Only where a change alters a product contract or a test encodes a contract the product has demonstrably moved past. Never weaken assertions to get a green run. |
| Add or update documentation | Only where the audit makes existing text incorrect or incomplete. |
| Run the application, sign in with supplied credentials, navigate, measure windows, and capture screenshots | Read-only driving only. Never submit, accept, complete, cancel, delete, transfer, or save business data. Do not write credentials into logs, screenshots, reports, or source files. |

| Not allowed | Why |
| --- | --- |
| Database writes, schema changes, or stored-procedure changes | Out of scope; deployment and data changes require their own tool and approval. |
| Adding packages or changing package versions | Not an audit finding; use `workspace-modernization-audit` and its approval flow. |
| Renaming public members, routes, automation IDs, bindings, commands, or resource keys | Risks breaking callers, automation, and existing workflows. |
| Mass-replacing dimensions, colours, or `StaticResource` with `ThemeResource` | Scanner counts are not the goal; many values are intentional. |
| Editing generated files, `bin`/`obj`, or anything under `artifacts` | Regenerated or excluded. |
| Committing, pushing, rewriting history, resetting, cleaning, stashing, or discarding uncommitted work | The person decides when work is committed. Existing user changes must remain intact. |
| Copying a secret, connection string, token, or PIN into a report, test, log, or commit | Confidential; name the location only, never the value. |

## Approval and change discipline

Before each proposed source-change batch, use the VS Code `askUser` tool to show the finding, the exact files and
intended edits, why the correction preserves current behaviour, and the proof that will be run. Ask separately
for each batch; do not bundle unrelated fixes into one approval. If `askUser` is unavailable, do not make
source changes in this run. Record the safe proposal under **found but not changed** and explain that approval
could not be collected.

A change is eligible only after its defect is confirmed in context. A scanner or graph result alone is not
approval. When uncertain whether a correction can affect product behaviour, classify it as **needs a decision**.

## The audit set

Run the core set on every sweep. `--all` adds the optional two, read-only.

| Skill | What it contributes | How it is used here |
| --- | --- | --- |
| `winui3-scaling-audit` | Repository-wide source scanner, severity model, and the rule that a hit is a lead, not a verdict | Run once before edits; save a baseline; re-run against the same scope at the end. |
| `winui3-scaling-policy` | Rules for effective pixels, responsive behaviour, typography, themes, tables, dialogs, and scrolling | Read `.github/skills/winui3-scaling-policy/references/rules.md`; review relevant findings in their real layout. |
| `winui3-dpi-checklist` | Machine display state and the display-scale plateau checklist | Read and follow its checklist; capture the baseline with the state script; record every actually tested plateau. |
| `winui3-ui-automation` | Proof on the running application through Windows UI Automation | Use the repository's UI automation scripts and retain logs/evidence. |
| `winui3-windowing` | Window creation, sizing, presenters, title bar, coordinate systems, and persistence | Read `.github/skills/winui3-windowing/references/windowing-rules.md`; audit every relevant window. |
| `winui3-text-fit` | Clipping and identifier text | Review during this run; add or change controls only for a confirmed defect and with approval. |
| `csharp-xaml-graph-validate` | Validates C#/XAML graph findings against the codebase | Run the graph CLI, validate findings, and record false findings without spending the sweep debugging the graph tool. |
| `workspace-modernization-audit` (`--all`) | Dependencies, security, performance, documentation, and localization | Read-only mode only; proposals go into **found but not changed**. |
| `devwinui-modernization` (`--all`) | Where DevWinUI would measurably improve the UI | Audit and report; no adoption without explicit per-item approval and a separate modernization workflow. |

Read each invoked skill's `SKILL.md` and the referenced rules that apply. Do not assume another skill's scanner
or script was run merely because it is listed here.

## Before anything else

1. Run `git status --short --branch`, inspect the working diff (including staged changes), and record the
   starting commit and dirty-file list. Never discard, reset, clean, or stash existing work.
2. Create the external run folder and starting inventory:

   ```powershell
   pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/new-audit-run.ps1 `
     -RepositoryPath . `
     -OutputRoot "$env:LOCALAPPDATA\RepositoryAuditSweep\Runs"
   ```

   Use the path printed by the script as `<run>`. When `--out <folder>` is supplied, use that folder as
   `-OutputRoot`. The helper records Git metadata and the scoped file inventory; it does not capture the full
   working diff or any file contents.
3. Read `.specify/memory/constitution.md`, `.github/copilot-instructions.md`, `AGENTS.md`, and applicable
   repository notes: `memories/repo/display-scale-testing.md`, `ui-automation-drive.md`, `mcp-tooling.md`,
   and `tool-budget.md`. Missing files are recorded as unavailable; do not silently substitute unrelated files.
4. Confirm the repository builds and tests run **before** any source change. Record commands, exit codes, and
   exact pass/fail/skip counts in `<run>/logs`. Record names of already-failing tests so they cannot be mistaken
   for regressions.
5. Establish the report path `audit-report-<yyyy-MM-dd-HHmm>.md` at the repository root. Do not create the
   report until all restore and final verification work is complete.

## Phase 0 — Record the machine

Capture the original Windows state exactly once. Use a path in this run's own folder:

```powershell
pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/windows-display-state.ps1 `
  -Action save -Path "<run>\windows-state-baseline.json"

pwsh -NoProfile -File .github/skills/winui3-dpi-checklist/scripts/dpi-report.ps1
```

Keep `windows-state-baseline.json` untouched for the entire run. Never run `save` against that same path again.
The snapshot is tied to the computer and Windows user that created it. Store it outside the repository and do
not share it casually; it includes machine/user identifiers and display configuration.

The state script captures active monitor modes, selected DPI-related registry values, the complete
`PerMonitorSettings` subtree, text-scale registry state, light/dark theme flags, live High Contrast state, and
`MinAnimate`. The raw registry values are **not** a guaranteed translation of the percentage shown in Windows
Settings. `MinAnimate` is one minimize/maximize animation preference, not a complete capture of all Windows
animation settings.

## Phase 1 — Inventory the repository

- Scope: every `.cs`, `.xaml`, `.resw`, `.ps1`, `.cmd`, `.sql`, and `.md` outside `.git`, `bin`, `obj`,
  `node_modules`, `.vs`, `.idea`, and `artifacts`. State the count in the report.
- Run the scaling scanner once, before any edit, and save the JSON baseline:

  ```powershell
  pwsh -NoProfile -File .github/skills/winui3-scaling-audit/scripts/audit-scaling.ps1 `
    -Path . -OutputPath "<run>\scaling-baseline.json" `
    -WriteBaselinePath "<run>\scaling-baseline.json"
  ```

- Run the repository graph and keep its summary, findings, conventions, workflows, and risks. Discover the
  installed graph extension instead of assuming a specific extension version:

  ```powershell
  Get-ChildItem "$env:USERPROFILE\.vscode\extensions\mtm-local.csharp-xaml-graph-*\out\query.js" |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1 -ExpandProperty FullName
  ```

  Use the discovered `query.js` path for each command:

  ```powershell
  node "<query.js>" . --summary
  node "<query.js>" . --findings
  node "<query.js>" . --conventions
  node "<query.js>" . --validate-all
  ```

- For every graph finding you intend to act on, confirm it against the code with `csharp-xaml-graph-validate`.
  A false finding is recorded, not debugged in this sweep.
- Map the windows, shell, shared styles, resource dictionaries, and navigation routes before reading layout
  findings so each finding is judged in its actual context.
- Inventory files changed by pre-existing work separately from files changed during this run.

## Phase 2 — Triage every finding

Classify each finding group as **confirmed defect**, **intentional exception**, or **false positive**. Write one
line of evidence-based reasoning per group into `<run>/triage.md`.

Sort confirmed items into:

- **Fix candidate** — the defect is real, an approval can be obtained, the correction preserves current
  application contracts, and proof is available.
- **Needs a decision** — the correction would change what a person sees or does, rename something, or trade
  one defect for another. Do not change it.
- **Cannot verify here** — the correction or scenario needs a monitor, scale, device, credentials, or runtime
  capability this machine does not have. Do not claim it passed.

## Phase 3 — Fix in small batches

- One concern per approved batch. Use `askUser` before each batch as described above.
- After each batch: `dotnet build MTM_Waitlist.sln`, then the focused tests. Retain output and exit codes.
- Preserve public names, member names, bindings, `x:Name`, automation IDs, command names, keyboard behaviour,
  navigation keys, resource keys, and visible workflow.
- Never replace a fixed dimension with `Auto`/`*`, every literal colour with a brush, or every `StaticResource`
  with `ThemeResource` merely to lower a scanner count. Justify each changed value against the actual defect.
- If a test fails because it encodes an old contract that the product has demonstrably moved past, update the
  **test** to assert the current contract (as F6 did for the part-source suffix). Never bend the product to a
  stale assertion and never weaken an assertion just to make it pass.
- Keep comments only where the reason cannot be understood from the code itself.
- If a new failure appears, stop the batch, investigate, and revert only the exact edits made by that batch if
  that is necessary and safe. Never revert pre-existing user edits.

## Phase 4 — Prove with build and tests

```powershell
dotnet build MTM_Waitlist.sln
dotnet test MTM_Waitlist.Tests\MTM_Waitlist.Tests.csproj -p:Platform=x64
```

Compare final results against the Phase-0 baseline. Any test that fails now and passed then is a regression and
stops the run until understood. A test that failed both times is pre-existing: record it and do not fix it unless
the correction is in scope, approved, and safe. Record passed, failed, skipped, and not-run counts separately.

## Phase 5 — Prove on the running application

Skip this phase only when `--no-runtime` was supplied. In that case, mark every runtime row `NOT TESTED —
--no-runtime supplied`.

1. Launch and verify startup routing read-only:

   ```powershell
   pwsh -NoProfile -File scripts/ui-automation/ui-drive.ps1 -Action launch
   pwsh -NoProfile -File scripts/ui-automation/ui-drive.ps1 -Action dump -Label 01-startup
   ```

2. Sign in only if a credential is supplied for the run. Never write it down. Verify navigation across the main
   screens and back without submitting or saving business data.
3. Verify the window minimum and stage sizes by measuring rectangles, not by eye. Record the measured bounds
   and the monitor/scale context.
4. Test display plateaus only when the machine and display support them. The person may change the display
   scale or text size through Windows Settings; do not try to force unsupported modes or write experimental
   registry values. After each manual change, capture a named checkpoint without overwriting the baseline:

   ```powershell
   pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/record-display-checkpoint.ps1 `
     -RunDirectory "<run>" -Label "scale-125" -Notes "Windows Settings showed 125 percent."
   ```

   Repeat with distinct labels such as `scale-100`, `scale-150`, `text-size-raised`, `theme-dark`, or
   `high-contrast-on`. The checkpoint captures the current state and writes evidence only; it does not change
   Windows settings. Record the percentage displayed in Settings manually because the snapshot's raw DPI
   registry values are not a reliable UI-percentage field.
5. Capture evidence without stealing focus where possible. Prefer the helper:

   ```powershell
   pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/capture-window-evidence.ps1 `
     -ProcessId <application-pid> -OutputPath "<run>\screenshots\01-startup.png"
   ```

   If the process has multiple windows or no `MainWindowHandle`, provide the verified HWND with `-WindowHandle`.
   Inspect every PNG; `PrintWindow` can return incomplete or blank GPU-rendered content even when the API call
   reports success. The helper does not activate or focus the target window.
6. Close only the process this run launched, then prove that process is no longer running. Do not close a
   pre-existing application instance.

`NOT TESTED` is a complete answer for any row that could not be exercised. Never infer a pass from a build,
source inspection, a screenshot that was not inspected, or an automation command that returned no error.

## Phase 6 — Restore and verify

Restore before any final report is written whenever this run changed a Windows setting. Run the wrapper
against the untouched original baseline:

```powershell
pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/restore-audit-windows-state.ps1 `
  -StatePath "<run>\windows-state-baseline.json" `
  -EvidenceDirectory "<run>\restore-evidence"
```

The wrapper always runs the state script's `restore` action and then an independent `verify` action, even if
restore fails. Both child exit codes must be `0`; the JSON verdict and output logs are retained in
`<run>/restore-evidence`. A non-zero result means the machine is not proven restored. Stop the audit, help the
person restore settings manually, and state the failure prominently. Do not describe it as a warning or proceed
as though the restore passed.

When `--dry-run` was used, or no Windows setting was changed, do **not** run the restore wrapper: perform a
read-only `-Action verify` against the original snapshot and require exit code `0`. This avoids needlessly
rewriting settings that the run never changed.

Then:

- Independently inspect the final state and compare it with the original baseline. A fresh `verify` must exit 0.
- Launch the application again and check the launch window measures its documented size (460×420 and 780×640
  at 100 % on this machine). Record the actual values and the context; do not assume the dimensions remain
  meaningful at other display scales.
- Close only processes launched by this run and prove none remain.
- Remove only temporary files created by this run inside the repository. Move evidence to the external run
  folder. Never remove pre-existing user files.
- Re-run the scanner against the same baseline/scope and record before/after counts.
- Generate the final scoped file inventory and path comparison:

  ```powershell
  pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/compare-repository-inventory.ps1 `
    -RepositoryPath . `
    -BaselineInventoryPath "<run>\baseline\repository-inventory.json" `
    -OutputDirectory "<run>\final-inventory"
  ```

  This compares paths and counts only; inspect Git diff separately to identify edits to existing files.

## Phase 7 — Write and validate the report

Create `audit-report-<yyyy-MM-dd-HHmm>.md` at the repository root from
[`references/report-template.md`](./references/report-template.md).

Rules for the report:

- Write for the person who asked for the audit: everyday words, terms explained, no raw file dumps, diffs,
  scanner output, stack traces, credentials, or secret values.
- One subsection per actual change with **what you might notice**, **why it matters**, and **what was verified**.
- Every finding left unchanged must have a reason. Every untested item must be named honestly.
- The Windows-settings table must show before, during, and after. Distinguish manually observed Settings values
  from raw registry values captured by the script. Do not label `MinAnimate` as every Windows animation.
- The before/after table must state the comparison scope. Path-count comparison does not measure edits to
  existing files.
- The appendix lists touched files and the external evidence folder. The report's final section must be
  **What you need to do**, with one action per line, or the single line **Nothing needed from you.**
- Run the report checker and fix structural/template issues before finishing:

  ```powershell
  pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/test-audit-report.ps1 `
    -Path .\audit-report-<yyyy-MM-dd-HHmm>.md
  ```

The report checker only checks headings, unresolved placeholders, and the final action section. It does not
prove the report's claims. Every `PASS` statement must still be supported by real logs, exit codes, measurements,
or inspected screenshots.

## Stop conditions

Stop and report, without working around any of these:

- A fix would change a workflow, public name, route, binding, automation ID, or product contract. Record it
  under **needs a decision**.
- `askUser` approval is unavailable for a proposed source change.
- The build or a previously passing test fails and the cause is not understood.
- A Windows setting cannot be restored or independently verified. Restore it manually first and say so at the
  top of the report.
- A secret is encountered. Name the file/location, never its value.
- The application cannot be launched and `--no-runtime` was not passed. Mark runtime rows `NOT TESTED`; do not
  pretend the runtime phase passed.
- A display plateau or monitor is unavailable. Record it as `NOT TESTED` or `NOT APPLICABLE`, never infer it.

## Definition of done

- [ ] Starting commit, dirty-file list, scoped inventory, baseline build, tests, and scanner results recorded
      before the first source edit.
- [ ] Every finding triaged with evidence and a reason.
- [ ] Every source-change batch approved through `askUser`, built, and tested.
- [ ] Full test suite compared against the baseline; regressions understood.
- [ ] Runtime checks performed or explicitly marked `NOT TESTED`.
- [ ] Every changed display plateau recorded as a separate checkpoint; original baseline left untouched.
- [ ] Windows state restored and independently verified by both exit codes when changed; otherwise verified read-only against the original snapshot.
- [ ] Fresh application launch and window measurement performed, or explicitly marked not tested.
- [ ] No stray process, no temporary repository files, no secrets written anywhere.
- [ ] Scanner re-run against the same baseline/scope with before/after counts recorded.
- [ ] Final inventory comparison and Git diff reviewed.
- [ ] `audit-report-<date>-<time>.md` written at the root, validated, plain-language, with next actions last.

## Working with subagents

Long read-only inventories (per-feature page lists, resource-string extraction, documentation sweeps) may be
delegated to `explore` on `deepseek/deepseek-flash`, passed explicitly as `model:` per the repository hook.
Never delegate a single continuous trace, never delegate code edits, and verify every claim a subagent returns
against the files before it reaches the report.

## Script package validation

Before committing or distributing changes to this skill, validate the package on Windows with PowerShell 5.1
or later:

```powershell
pwsh -NoProfile -File .github/skills/repository-audit-sweep/scripts/test-audit-skill-package.ps1
```

The checker parses scripts without executing them. Also perform a Windows integration test in a non-critical
session before relying on display restore or screenshot capture in an unattended run.
