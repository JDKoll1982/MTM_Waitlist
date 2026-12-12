---
name: winui3-ui-automation
description: "Inspect and safely drive a running WinUI 3 desktop application through Windows UI Automation. Use to verify startup routing, navigation, accessible control state, dialogs, and top-level window state when build or unit tests cannot prove the observable result. Prefer the repository's established PowerShell helpers and MTM_Waitlist anchors; distinguish UIA evidence from screenshot-based visual verification."
compatibility: Windows 10/11 desktop environment with Windows PowerShell 5.1 (powershell.exe) or an installed Windows App Development CLI (winapp).
---

# WinUI 3 UI Automation

## Purpose

Use Windows UI Automation (UIA) to inspect and, when authorized, interact with the running **MTM_Waitlist** application. This skill covers outcomes that a successful build or unit test cannot establish, such as which page is visible after startup, whether shell navigation reaches the expected page, whether a dialog appears, and whether the top-level window is in the expected state.

UIA exposes the elements and control patterns provided by the application and Windows. It does **not** guarantee a complete representation of every visual element. Decorative content, custom controls without suitable automation peers, and some provider details may be absent. Do not describe the UIA tree as a complete visual model.

## Required reading before driving the app

Read both the skill's bundled references and the repository's project-owned sources before running automation:

### From this skill's directory (`<skill-dir>/`)
1. `<skill-dir>/references/procedure-guidance.md` — the portable workflow and reliability requirements supplied with this skill.
2. `<skill-dir>/references/procedure.md` — the repository's MTM-specific recipe and anchors, if present.

### From the repository root
3. `.github/instructions/winui3-ui-automation.instructions.md` — privilege matching, allowed actions, read-only defaults, and shutdown rules.
4. `.github/instructions/records/ui-automation-verification.md` — historical runs, known roadblocks, resolutions, and the most recent verified state.
5. `docs/scripts/scripts-automation-ui-automation.md` (Section 11) — the long-form recipe, if present.
6. Every relevant file under `scripts/ui-automation/` — inspect actual helper names, parameters, defaults, logging, and side effects before invoking anything.

If any source is missing, say so explicitly and continue only with the safe, verifiable portions. Do not invent MTM-specific `AutomationId`s, window titles, helper names, command-line switches, or historical results. Do not overwrite project-owned anchors or verification history with generic examples.

## Operating rules

- **Read-only by default.** Inspecting the window, reading accessible properties, and recording state are the default actions.
- **Navigation is not data entry.** Navigation may be driven when needed for the requested verification and permitted by the project instructions. Do not submit transactions, remove inventory, transfer inventory, save settings, or confirm destructive dialogs unless the user explicitly authorized that exact test and a safe test environment/data set is confirmed.
- **Match security context.** Run the automation client as the same Windows user and at the same or higher permitted integrity level as the target. Do not elevate by default. Do not attempt to bypass UAC, UIPI, or organizational security controls.
- **Protect existing sessions.** Attach to an existing instance when appropriate. Close the app only when this run launched that exact process and the project instructions permit closure. Never terminate unrelated or pre-existing user processes.
- **Use stable anchors.** Prefer `AutomationId`; use `Name` and `ControlType` as corroborating or fallback properties. Avoid relying only on localized visible text, a window title, or a screen coordinate.
- **Use supported patterns.** Check which control patterns are available before invoking them. Prefer `InvokePattern`, `SelectionItemPattern`, `SelectionPattern`, `ValuePattern`, `TogglePattern`, and `ScrollPattern` according to the control's actual capability.
- **Wait for conditions, not arbitrary sleeps.** Use bounded waits and re-query stale elements after navigation or tree changes. UIA events can improve responsiveness, but providers do not raise every possible event; retain a bounded polling fallback.
- **Keep queries scoped.** Find top-level windows among the desktop's direct children, then search within the target window. Do not recursively search the entire desktop tree to find a top-level window.
- **Keep logs minimal.** Record only evidence needed to prove the test. Avoid dumping customer data, credentials, or full text from data-entry controls. Redact sensitive values.
- **Do not confuse UIA with visual testing.** UIA verifies accessible structure, properties, supported patterns, and state. It does not prove colors, spacing, clipping, icon rendering, animations, or pixel-perfect appearance. Use an approved screenshot/manual process for those claims.

## Choose the appropriate automation host

The existing MTM helpers are the source of truth. Inspect their implementation and run them with the host they support.

- **PowerShell UIA scripts:** For scripts using the .NET `System.Windows.Automation` client API, verify that the current host can load `UIAutomationClient` and `UIAutomationTypes` before continuing. Windows PowerShell 5.1 (`powershell.exe`) is the standard host for these assemblies; do not assume PowerShell 7+ (`pwsh`) has the same assembly availability. A successful `Add-Type` check proves assembly loading only, not that the target can be automated.
- **Windows App Development CLI (`winapp ui`):** Optional alternative when already installed and its version/help has been inspected. Do not install a new tool or replace the repository's established PowerShell workflow without approval. Use the command syntax reported by the installed CLI's own `--help`.
- **Non-automatable system windows:** The Windows Settings app (`SystemSettings`) is a `Windows.UI.Core.CoreWindow` with **no** UIA descendants: raw `AutomationElement.FromHandle` and `winapp`'s `find_elements` both see nothing, and `winapp` cannot attach, snapshot, or screenshot it. Do not plan a verification that depends on driving Windows Settings (see `docs/guides/guides-winapp-mcp.md` §3 if present).

## Standard workflow

1. **Read & inspect:** Read the skill references, repository instructions, historical verification record, and helper scripts under `scripts/ui-automation/`.
2. **Resolve launch route:** Identify the exact app launch route used by this repository. Do not guess an executable path or assume a generic `dotnet run` command is correct for a packaged WinUI 3 app.
3. **Attach or launch:** Determine whether the app is already running. Attach to the correct instance when possible; otherwise launch it using the established route and record the process ID (`PID`) as owned by this run.
4. **Identify top-level window:** Locate the top-level window using process identity plus the documented MTM anchors. Confirm the candidate with more than one stable property where possible.
5. **Verify startup routing:** Wait for startup routing to settle. Verify the landing page using the page/content anchor and, where useful, selected navigation state. A title-bar match alone is insufficient.
6. **Baseline snapshot:** Capture the initial window state and a concise, bounded UIA snapshot.
7. **Execute & verify steps:** Perform only the requested navigation or permitted interaction. After each action, wait for and verify the destination state; do not assume an action succeeded because no exception was thrown.
8. **Final state comparison:** Capture the final state and compare it with the expected outcome.
9. **Clean up safely:** Close only a process launched by this run, and only according to the project instructions. Leave pre-existing app sessions untouched.
10. **Log results:** Write or update the verification log with the evidence, outcome, limitations, and process-ownership/cleanup result (without overwriting historical entries).

## Required completion report

Include all of the following in your final response:

- **App identity & ownership:** App name, process ID (`PID`), and whether this run launched or attached to it.
- **Automation host:** Host executable used (`powershell.exe`, `pwsh`, or `winapp`) and confirmation that required UIA assemblies loaded.
- **Window identification:** Evidence used to match the top-level window and its relevant window state.
- **Startup page evidence:** Confirmed landing page anchor and navigation state.
- **Step-by-step verification:** Each navigation/interaction action taken and the destination state evidence.
- **Anomalies & gaps:** Any unexpected dialog, state, timeout, or UIA provider/automation gap.
- **Cleanup status:** Whether the app was closed, and why.
- **Coverage summary:** What was actually verified versus not tested.

Use explicit status labels (`PASS`, `FAIL`, `BLOCKED`, or `NOT TESTED`) for each checked outcome. Never report visual correctness based only on UIA properties, and never reuse historical verification results as evidence for the current run.
