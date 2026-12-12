# UI Automation Procedure Guidance

This document supplements the MTM-specific `references/procedure.md`; it does not replace the repository's established anchors, helper scripts, historical verification record, or project instruction file.

## 1. Establish the test boundary

Before running anything, read:

- `.github/instructions/winui3-ui-automation.instructions.md`
- `.github/instructions/records/ui-automation-verification.md`
- `references/procedure.md`, when present
- `docs/scripts/scripts-automation-ui-automation.md` section 11, when present
- The actual contents of `scripts/ui-automation/`

Extract the specific test request into a small checklist: launch/attach, expected startup destination, permitted navigation, expected final destination, state to capture, and cleanup rule.

Do not infer app-specific control IDs from source-code names. Confirm the identifiers in the running UIA tree or from a verified existing anchor map.

## 2. Validate the automation host

The existing helpers determine the supported PowerShell host. If they use `System.Windows.Automation`, check the host version and assembly availability before using them.

Example preflight for a Windows PowerShell host:

```powershell
$PSVersionTable.PSVersion
[Environment]::Is64BitProcess

Add-Type -AssemblyName UIAutomationClient -ErrorAction Stop
Add-Type -AssemblyName UIAutomationTypes -ErrorAction Stop

[System.Windows.Automation.AutomationElement]::RootElement -ne $null
```

This is a capability check, not a complete automation test. If assembly loading fails, stop and report the exact host/error. Do not silently switch PowerShell hosts and assume compatibility.

Check the automation process and target app run under the same Windows user and compatible integrity levels. UIA/UIPI can prevent interaction across elevation boundaries. A locked desktop, secure UAC desktop, or non-interactive session can also prevent input-injection techniques. Do not change UAC or security policy to make a test pass.

## 3. Identify and launch the app safely

- Read the repository's launch scripts, project/package configuration, and recorded procedure to determine the correct launch route.
- Check for an existing MTM_Waitlist process/window before launching another instance.
- If attaching, record that the process was not created by this run. Do not close it during cleanup.
- If launching, capture the exact PID returned/identified by the launch workflow and maintain that ownership record.
- Account for single-instance behavior: the process initially started may hand off to an existing process and exit. Resolve the actual process that owns the visible top-level window.
- Use a bounded timeout. Report a startup timeout as `BLOCKED` or `FAIL` with observed evidence; do not use endless polling.

Never use a broad `Stop-Process -Name` command as cleanup.

## 4. Locate the top-level window

Use the desktop root's direct children to enumerate top-level windows. Filter candidates by process ID and corroborate with the known app title, `AutomationId`, `ClassName`, or other verified anchor. Avoid searching all desktop descendants to find the top-level window; the desktop subtree may be very large.

Once the candidate window is found, scope descendant searches to that window. Record relevant properties when available:

- `Name`
- `AutomationId`
- `ControlType`
- `ClassName`
- `ProcessId`
- `IsEnabled`
- `IsOffscreen`
- `BoundingRectangle`
- supported control patterns

Treat the UIA tree as dynamic. Navigation can replace elements; do not keep using element references captured before a navigation transition. Re-query after each transition.

## 5. Capture startup routing

A startup page is verified by evidence from the page content, not only by the window caption. Use the existing MTM anchors and look for a stable combination such as:

- a page heading or unique content-region element;
- a selected navigation item or selected tab;
- a page-specific control or AutomationId.

Wait until the expected anchor is present and stable across consecutive checks, or until a documented UIA event indicates a transition followed by a successful state query. Keep a timeout and a small poll interval. Do not assume UIA events are raised for every provider/state change; use bounded polling as fallback.

If the page is not exposed through UIA, report that the page could not be verified through the current automation surface. Do not invent a successful result from the title bar or process state.

## 6. Navigate through UIA patterns

First inspect the target element's `ControlType`, `AutomationId`, `Name`, enabled state, and available patterns. Use the pattern that matches the control's semantics:

| UI operation | Preferred pattern, if supported |
|---|---|
| Activate a button/action | `InvokePattern` |
| Select a tab/navigation item | `SelectionItemPattern` |
| Read selected item(s) | `SelectionPattern` / `SelectionItemPattern` |
| Read or set an approved text value | `ValuePattern` |
| Toggle a check box/switch | `TogglePattern` |
| Scroll a list/container | `ScrollPattern` |
| Read text | `TextPattern`, `ValuePattern`, or accessible `Name` as appropriate |

Do not assume a control supports a pattern because it looks like a button or tab. Check `GetSupportedPatterns()` or the relevant `TryGetCurrentPattern` result first. After invoking, verify the destination page and selected state independently.

If the desired interaction is not exposed through a pattern, report the gap. Only use physical mouse/keyboard input when the project rules and the user's request authorize it, the interactive desktop is available, and the target is revalidated immediately before input. Avoid raw coordinates where a semantic anchor exists.

## 7. Verify window state

Capture the top-level window's UIA bounds and relevant `WindowPattern` state when available. Use the repository helper for Win32 placement details if the project requires restored position, normal/maximized/minimized state, or monitor placement.

Do not infer DPI correctness from UIA bounds alone. Do not assume the bounds' units can be directly compared with XAML effective-pixel dimensions without accounting for the API's coordinate system. Window state verification and pixel-level visual verification are separate checks.

## 8. Distinguish accessible structure from visual appearance

UIA is appropriate for checking:

- whether a page/control is exposed;
- control type, accessible name, AutomationId, enabled/selected/toggled state;
- supported semantic control patterns;
- window identity and some window state;
- navigation outcomes.

UIA alone is not sufficient to prove:

- colors, shadows, gradients, typography appearance, spacing, or visual hierarchy;
- icon glyph appearance or image quality;
- clipping/overlap where the provider does not expose enough geometry;
- animation quality, focus-ring appearance, or pixel-perfect alignment.

For visual claims, use the approved screenshot or manual inspection workflow and record it as separate evidence. If screenshots are unavailable, state that visual verification was not performed.

## 9. Custom controls and missing elements

If a custom WinUI control is missing or exposes inadequate metadata:

1. Confirm that the element is absent in the relevant UIA view and not merely hidden by a filter or wrong scope.
2. Check the control's XAML AutomationProperties and its `AutomationPeer` implementation.
3. Compare behavior with the control's base class and existing project conventions.
4. Recommend a narrowly scoped accessibility/automation-peer correction.
5. Do not modify application code merely to make the test pass unless the task authorizes code changes.

WinUI controls generally provide automation support, but custom controls may need a custom `AutomationPeer` when inherited behavior does not represent their behavior. See the Microsoft custom automation peer guidance.

## 10. Cleanup

- Close a dialog only when it was created by the test and the project instructions define the expected dismissal.
- Close the main app only if this automation run launched that exact process and cleanup is authorized.
- Prefer the approved graceful close path (`WindowPattern.Close`, app-specific close command, or the repository helper).
- Do not force-kill the process as a routine cleanup step. If graceful close fails, record the process state and stop; request explicit authorization before force termination.
- Never close an app instance that was already running before this test.

## 11. Troubleshooting matrix

| Symptom | Likely cause | Safe response |
|---|---|---|
| No app window found | Wrong launch route, startup delay, single-instance handoff, wrong PID filter | Inspect process/window candidates and use the recorded launch procedure; keep timeout bounded. |
| UIA assembly load fails | Unsupported PowerShell host/runtime or missing Windows UIA assemblies | Use the helper's documented host; verify assembly availability before proceeding. |
| Window found but descendants missing | Wrong UIA scope/view, provider gap, custom control, tree still loading | Search within the target window, inspect the appropriate view, wait and re-query; report remaining gaps. |
| Invoke/selection pattern unavailable | Control does not expose the expected pattern | Inspect supported patterns; use a semantic alternative only if documented. Do not assume click injection is equivalent. |
| Access denied / UIA cannot interact | Different user or integrity level, UAC secure desktop, UIPI | Match the permitted security context; do not bypass Windows protections. |
| Input is not delivered | Locked desktop, non-interactive session, target not foreground, RDP restrictions | Prefer UIA patterns; use input injection only in an approved interactive session. |
| Element becomes invalid | UI tree changed after navigation/re-render | Re-query using stable AutomationId/Name/ControlType anchors. |
| Event never arrives | Provider does not raise that event | Use bounded polling and verify the resulting property/tree state. |
| Text/content is absent | Control does not expose suitable UIA properties/patterns | Record an automation coverage gap; consider an AutomationPeer improvement if authorized. |
| Window appears correct but visuals are uncertain | UIA does not expose visual pixels | Perform separate screenshot/manual verification or mark visual verification `NOT TESTED`. |

## 12. Verification log format

For each run, record:

```text
Date/time and machine:
Repository commit/branch:
Build/configuration:
Automation host/version:
Target app/process ID:
Launch or attach:
Privilege/integrity context:
Window identification evidence:
Expected startup page:
Observed startup page and evidence:
Navigation actions and destination evidence:
Dialog/unexpected state:
Window state/bounds evidence:
Visual verification method (or NOT TESTED):
Cleanup result:
Outcome: PASS / FAIL / BLOCKED / NOT TESTED
Limitations and follow-up:
```

A historical PASS proves only that the recorded scenario passed at that time, on that build and machine. It does not prove the current revision passed.
