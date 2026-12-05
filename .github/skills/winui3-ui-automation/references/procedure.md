# WinUI 3 UI Automation — procedure

Moved out of `.github/instructions/winui3-ui-automation.instructions.md` on 2026-11-26 so the procedure loads on demand instead of on every XAML, C#, PowerShell or RESW edit. The rules that always apply stayed in the instruction file; this is the how.

# WinUI 3 UI Automation for Runtime Verification

How to drive and inspect the running MTM_Waitlist app from PowerShell so navigation, startup
routing, and window state can be verified without a human looking at the screen.

## Bottom line

- WinUI 3 exposes a full UI Automation (UIA) tree, the same tree Narrator reads.
- Windows PowerShell already ships the `UIAutomationClient` and `UIAutomationTypes` assemblies,
  so no install, package, or code change is needed.
- `NavigationViewItem` navigation can be performed programmatically with
  `SelectionItemPattern.Select()`. You do not have to move the mouse or click coordinates.
- This is the technique that works for this repository today. `xamlmcp` was unregistered on 2026-11-26 because the in-process agent it attaches to is absent; see [Relationship to XamlMcp](#relationship-to-xamlmcp).
- A desktop-automation MCP **is now registered** — `winapp`, over `cmd /c npx -y winapp-mcp`, at both
  repository and user scope. It was tested in full on 2026-12-04: prefer it for annotated screenshots,
  pixel diffs and reading popups/flyouts, and keep this PowerShell recipe for quick state reads, settle
  waits, whole-surface walks and frozen-thread measurement. Do **not** prefer it for window enumeration
  or for a capture taken while the window is minimized — `list_windows` is broken and a minimized capture
  comes back blank. The tool-by-tool verdict is in `docs/guides/guides-winapp-mcp.md`.

## When to use this

Use it after any change where the observable behavior is "which page appears" or "what the
window looks like", and a build or unit test cannot prove the outcome. Examples:

- Startup routing (the app must land on a specific page rather than an empty shell).
- Shell navigation between `NavigationView` destinations.
- Window sizing, centering, maximize, and restore-size changes.
- Smoke checks where a startup dialog means the app never reached the shell.

## Workflow

1. Build the app.
2. Launch the built executable.
3. Dump the visible text to see which page rendered.
4. Read the window placement to confirm size and maximized state.
5. Navigate with `SelectionItemPattern` and re-read text and placement.
6. Close the app.

Do each step as its own command. The round trip between commands gives the UI thread time to
catch up, which removes the need for blind sleeps.

## 1. Launch the app

```powershell
Start-Process "bin\x64\Debug\net10.0-windows10.0.19041.0\win-x64\MTM_Waitlist.exe"
```

- **Resolve the path from the repository, do not paste an absolute one.** An earlier version of this block named
  `c:\Users\jkoll\...`, which is wrong on any machine whose profile is not `jkoll`, and it fails as "the exe is
  missing" rather than as "the path is stale". `scripts/ui-automation/ui-drive.ps1 -Action launch` resolves it for
  you, and prefers the app's own `appsettings.json` for its store unless you override it.
- The project is `<OutputType>WinExe</OutputType>`, so `Start-Process` returns immediately and the
  shell prompt comes back. That is expected, not a failure, and console output is not captured.
- For behavior that runs before the shell loads, use startup diagnostics instead of stdout. The static seam
  is `AppLog` (`MTM_Waitlist.Core/Helpers/AppLog.cs`), which the retired `StartupDebugLog` call sites were
  repointed to; `App.xaml.cs` points it at the store-backed `ILogService`, whose writer
  (`MTM_Waitlist.Logging/StoreLogWriter.cs`) records each entry through `sp_ops_startup_logs_insert` in the
  store's `ops_startup_logs` table. **Nothing writes a local log file any more** (FR-025).
- **The file-based log path this section used to document is retired, so do not look for it.**
  `StartupLogService` used to append JSON Lines to
  `%LOCALAPPDATA%\MTM_Waitlist\Logs\Startup\startup_daily_<yyyy_MM_dd>.jsonl`, with the directory overridable
  through `StartupLoggingOptions.HostedVmLogDirectory`, and `StartupLogForwarder` wrote
  `startup_forwarded_<yyyy_MM_dd>.jsonl` to the centralized destination. The startup rebuild deleted
  `StartupLogService` and `IStartupLogService`, and the logging phase deleted the rest of the path:
  `StartupLogForwarder`, `IStartupLogForwarder` and `StartupLoggingOptions`. Nothing constructs or configures
  any of them any more, and the retired-symbol guard forbids all four names. A
  `startup_daily_*.jsonl` or `startup_forwarded_*.jsonl` found on a machine is therefore a leftover from before
  the rebuild, and its newest timestamp says nothing about the build under test — read `ops_startup_logs` (or the
  developer log panel) instead. The `X:` mapped drive and the `LocalSettings.json` redirect this section used to
  describe went with the file-based path.
- Read the UIA text dump as the primary signal. It shows what the user sees, which the startup log
  does not.
- **To get past the startup gate on a workstation whose `appsettings.json` still points at `localhost`,
  both connection overrides are needed** (`MTM_WAITLIST_DB_CONNECTION_STRING` alone was not enough on
  2026-09-11):

  ```powershell
  $cs = 'Server=172.16.1.104;Port=3306;Database=mtm_waitlist;User Id=root;Password=root;AllowPublicKeyRetrieval=True;'
  $env:MTM_WAITLIST_DB_CONNECTION_STRING = $cs
  $env:MTM_WAITLIST_STARTUP_DB_CONNECTION_STRING = $cs
  ```

  With only the first set, the app still showed *"Could not validate startup session from the
  database"*; with both set it reached the **Sign in** window. That is the difference between testing
  navigation and testing nothing but the failure dialog.
- **Reaching the shell now needs a configured machine and a real sign-in (corrected 2026-09-27, feature 010).**
  The bullet here used to say the opposite — that both connection overrides let the app *auto-sign-in as the
  configured developer account* and land on the shell. **That is no longer true and the mechanism is gone.**
  Roles come from the store only and the `appsettings.json` developer allow-list is retired, so nothing signs
  anybody in locally. A driven run reaches the shell only after this computer's configuration is present in
  `core_computers_registry` and its three picture sources in `config_images_locations`, and after somebody signs
  in with a credential the store accepts. Either seed both before the run, or drive the two surfaces below.
- **One window, and its stages are driven in order.** Every launch stage is content of the same `MainWindow`
  (feature 011, T042), so a driven run talks to **one** window handle throughout and watches its content change.
  1. **The machine-setup stage** (`MachineSetupPage`) when this computer has no configuration. It asks for a display
     name, a description and the shared folder, keys folder and dunnage root. It is unlocked by a sign-in holding
     `IT Department` or `Developer` authority, and that sign-in authorises configuration only — it never opens
     the shell. Closing the window, cancelling, Escape, Alt+F4 or declining the sign-in all end the process, stating the
     reason first, so a driven run that aborts here leaves no window behind.
  2. **The sign-in stage** (`SignInPage`) once the configuration is present. It takes an identifier first — a user
     name, or exactly four digits for an employee number — and then the PIN. An account on a temporary credential is
     allowed five attempts and is then asked to set a new password before it can carry on. A person the plant
     system knows and the store does not is set up on the set-up panel (`SetUpPanel`) inside this stage.
- **A launch that stops shows the reason on the blocked stage.** `BlockedStatePage` names the cause, offers
  Retry and, only where a reset could remove the cause, Restore Defaults. A store outage offers no reset, so a
  driven run against an unreachable store should expect Retry and Close and nothing else. The stage starts
  collapsed, because a fault that can be repaired without asking produces no prompt at all (FR-019).
- **Diagnostics live in the store, not in a log directory.** The panel is `DeveloperLogPanelView`, hosted inside
  Settings and gated on `permission.settings.log_panel` (Developer alone). There is no log folder to open and no
  local log file to read: entries go to `ops_startup_logs`, and the panel's copy puts the entry on the clipboard
  instead of writing a file. A driven run that needs a diagnostic should read the panel, not a directory.

## 2. Connect to the window

```powershell
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$p = Get-Process MTM_Waitlist | Select-Object -First 1
if ($p.MainWindowHandle -eq 0) { "no window yet" }
$root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
```

`MainWindowHandle` is `0` until the first top-level window exists. Re-run this step rather than
adding a sleep loop.

### Locate a window by process id

Use this when `MainWindowHandle` does not resolve, or when several windows exist and you must know
which one you are talking to.

```powershell
$cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $p.Id)
$windows = [System.Windows.Automation.AutomationElement]::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)
$windows | ForEach-Object { "$($_.Current.ControlType.ProgrammaticName) | '$($_.Current.Name)' | hwnd=$($_.Current.NativeWindowHandle)" }
```

Never locate the MTM_Waitlist window by title. The title is **not stable**: `MainWindow` is a
`WinUIEx.WindowEx`, and each launch stage states its own title, so the window's title changes as the launch moves
from stage to stage. A title lookup is therefore not merely
wrong for this app, it is wrong for *some stages and not others* — which is worse,
because it works until it does not. Use the process id (`FromHandle($p.MainWindowHandle)`) or
enumerate the process's top-level windows as above.

## 3. Read the current page

Text elements are the cheapest, most stable signal of what is on screen.

```powershell
$textCondition = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Text)
$root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $textCondition) | ForEach-Object { $_.Current.Name } | Where-Object { $_ -ne '' }
```

Read the header text first. The shell page title identifies the active destination, which is the
fastest proof that routing or startup navigation worked.

## 4. Read window placement and size

Window geometry is not exposed as a UIA property, so call `user32` directly.

```powershell
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class Win32WindowState {
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct WINDOWPLACEMENT {
        public int length, flags, showCmd;
        public POINT minPosition, maxPosition;
        public RECT normalPosition;
    }
    [DllImport("user32.dll")] public static extern bool GetWindowPlacement(IntPtr hWnd, ref WINDOWPLACEMENT lpwndpl);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
}
"@

$h = $p.MainWindowHandle
$placement = New-Object Win32WindowState+WINDOWPLACEMENT
$placement.length = [System.Runtime.InteropServices.Marshal]::SizeOf($placement)
[void][Win32WindowState]::GetWindowPlacement($h, [ref]$placement)
$rect = New-Object Win32WindowState+RECT
[void][Win32WindowState]::GetWindowRect($h, [ref]$rect)

"showCmd=$($placement.showCmd) actual=$($rect.Right - $rect.Left)x$($rect.Bottom - $rect.Top) restore=$($placement.normalPosition.Right - $placement.normalPosition.Left)x$($placement.normalPosition.Bottom - $placement.normalPosition.Top)"
```

`showCmd` values: `1` normal, `2` minimized, `3` maximized. The `normalPosition` rectangle is the
size the window returns to when you un-maximize, which is how you confirm that a maximize still
leaves a sensible restore size.

`Add-Type` in this workspace behaves the **opposite** way to what a shared session would suggest, so
this is worth stating plainly (verified 2026-09-11 on Windows PowerShell 5.1.26100.9444):

- **Each command runs in its own session, so a type defined in one step is NOT available in the next.**
  A later step that only calls `[Win32WindowState]::GetWindowPlacement(...)` fails with *"Cannot find
  type"*. Re-declare the type in every command that needs it, and prefer putting the declaration and
  its use in the same command.
- **Adding the same definition twice inside one session does not fail.** The warning about
  "`Add-Type` fails if the type already exists" did not reproduce here; the second call was a no-op
  success. Do not rely on an exception to tell you whether the type is loaded — test for it with
  `([System.Management.Automation.PSTypeName]'Win32WindowState').Type` if you need to branch.

The practical upshot: combine the window-state read with its own `Add-Type` in a single command rather
than assuming the type survives from the previous step.

## 5. Navigate

`NavigationViewItem` automation peers report `ControlType.ListItem` and support
`SelectionItemPattern`. Selecting is equivalent to a user click and raises the same navigation.

```powershell
$navCondition = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'Work Center Setup')
$item = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, $navCondition) | Select-Object -First 1
$item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
```

Resolution order for any control:

1. `AutomationProperties.AutomationId` when the control declares one.
2. The localized `Name`.
3. `ControlType` plus `FindAll` index when several elements share a name.

Pattern fallbacks when the primary pattern is unsupported:

- `SelectionItemPattern.Select()` for `NavigationViewItem`, `ListViewItem`, and tab-like items.
- `InvokePattern.Invoke()` for `Button`.
- Real mouse input as a last resort, for custom-templated controls whose only automation children
  are `Text` elements. Warning: this moves the user's cursor.

`$item` below is the element you resolved in the step above. For a templated card, resolve the
`Text` element it exposes and click that `BoundingRectangle` center.

```powershell
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class MouseInput {
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, IntPtr extra);
    public static void Click(int x, int y) {
        SetCursorPos(x, y);
        mouse_event(0x0002, 0, 0, 0, IntPtr.Zero);
        mouse_event(0x0004, 0, 0, 0, IntPtr.Zero);
    }
}
"@

$r = $item.Current.BoundingRectangle
[MouseInput]::Click([int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2))
```

After navigating, re-run steps 3 and 4. The point of the exercise is to confirm that the new page
rendered and that the window geometry did not change unexpectedly.

## 6. Close the app

```powershell
Get-Process MTM_Waitlist -ErrorAction SilentlyContinue | Stop-Process -Force
```

## MTM_Waitlist anchors

| What | Where |
| ---- | ----- |
| Shell and navigation | `Module_Core/Views/ShellPage.xaml`, `NavigationViewControl` |
| Nav destination: Waitlist | `x:Uid="Shell_WaitlistView"`, label `Waitlist` |
| Nav destination: Work Center Setup | `x:Uid="Shell_ModuleSetup"`, label `Work Center Setup` |
| Content frame | `x:Name="NavigationFrame"` |
| Window | `MainWindow.xaml`, `WinUIEx.WindowEx` — the one window (`PersistenceId` was removed by feature 011 so it always opens centred at the launch stage's size) |
| Executable | `bin\x64\Debug\net10.0-windows10.0.19041.0\win-x64\MTM_Waitlist.exe` |

Nav labels come from `Strings/en-us/Resources.resw`. A `x:Uid` rename or label edit changes the
automation `Name`, so dump names again after touching resources instead of trusting a stale script.

Placement is **not persisted between runs**: feature 011 removed `PersistenceId` from `MainWindow` so the one
window always opens centred on the screen it starts on, resizes between the launch's stages, and maximises only
when the launch hands over to the shell. Close the app before measuring, and launch fresh before concluding that
a sizing change did or did not take effect.

## Driving this app's work-center cards

Card selection in Setup and New Request is **model-driven**, so the obvious automation does not work:

- The blue selection outline and the photo frame bind to the item model's `IsSelected`
  (`WorkCenterSelectionItem`, `SetupWorkstation`). The grids run `SelectionMode="None"` with
  `IsItemClickEnabled="True"` and an `ItemClick` handler, so `SelectionItemPattern.Select()` or setting
  `IsSelected` from outside shows **no** highlight. Use a real click on the card's bounding rectangle.
- In New Request, clicking a card also advances to the next step. Click, then use **Back** to see the
  selected card.
- Card templates set `AutomationProperties.Name` to the work center name. Locate cards by that name or by
  the visible text, not by control type: a bare `GridViewItem` lookup returns every card.

## What this catches

- Startup that never reaches the shell, for example a database connection `ContentDialog`. The text
  dump surfaces the failure message immediately.
  **Observed (2026-09-11)** — the dump read exactly:

  ```text
  Launching MTM Waitlist
  Could not validate startup session from the database. Try again.
  We could not connect to the database. Retry or close the application.
  ```

  The buttons are a **separate query**: `Retry` and `Close` are `ControlType.Button`, so they do *not*
  appear in the `ControlType.Text` dump. Enumerate `ControlType.Button` to see them:

  ```powershell
  $bc = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)
  $root.FindAll([System.Windows.Automation.TreeScope]::Descendants,$bc) | ForEach-Object { $_.Current.Name }
  # Retry
  # Close
  ```
- Startup or navigation that lands on the wrong page, or on an empty shell.
- Window regressions such as a window that shows before it is activated, or a page that resizes the
  main window and silently un-maximizes it.

## Verification status

The measurement log for every recipe above — what was exercised, on which machine, and what it
returned on 2026-09-11, 2026-09-20 and **2026-10-19** — is kept in
[`records/ui-automation-verification.md`](../../../instructions/records/ui-automation-verification.md). Read it before
trusting or changing a recipe: it is where the two long-open items and their resolution are
recorded, it names the rows that were superseded by the startup rebuild, and its 2026-10-19 section is
the post-repair re-run: launch without `-Exe`, store from `appsettings.json`, a driven toggle, a polled
wizard step, a typed skid count reaching the store, and the whole surface walk green (25 of 29 surfaces,
0 findings).

## Relationship to XamlMcp

- `xamlmcp` was **unregistered from `.mcp.json` on 2026-11-26**. The `XamlMcp.WinUI` in-process agent is
  absent (no attach call in `App.xaml.cs` and no `PackageReference`), so the server had nothing to serve
  and cost about 15 tool definitions on every request. It returns in the change that restores the agent,
  not before; `.github/memories/repo/mcp-tooling.md` records that condition.
- **The CLI is still installed on this machine.** `C:\Users\johnk\.dotnet\tools\xamlmcp.exe` exists and
  runs, but `Get-Command xamlmcp` finds nothing, so it must be invoked by full path. An earlier version of
  this file claimed the tools folder was empty and that `check --json` could not run at all; that was
  written against the `jkoll` work profile and did not survive the profile change to `johnk`, which is
  exactly the hazard `mcp-doc-research.instructions.md` warns about: **check, do not assume.**
- **What `check` reports here (2026-09-13):** `runtime pass (.NET 10.0.12)`,
  `server-version pass (1.0.0-preview.3+1718f946cb)`, `discovery-directory pass`,
  `desktop-instances warning — Removed 12 stale discovery record(s); found 0 live app(s)`.
- **`0 live app(s)` is the expected result, not a fault.** There is no in-process agent to discover: `XamlMcp`
  appears in no `.cs` or `.csproj` file, so `list-apps` will stay empty until the `#if DEBUG` attach and the
  package reference are restored. The 12 stale discovery records are leftovers from when it *was* attached
  (it was verified working on 2026-08-22).
- **To capture a screenshot without guessing at timing**, use `scripts/ui-automation/capture_app_window.ps1`. It takes
  `-Maximize` and a `-WaitSeconds` budget and waits for a non-zero `MainWindowHandle`, because the process
  exists well before its window does — the shell is not shown until the startup session has been validated
  against the database, which measured **longer than 9 seconds** on 2026-09-13. Capturing on a fixed sleep
  produced a `0x0` rectangle and a `Parameter is not valid` bitmap error instead of an image.
- **Re-read a control's bounding rectangle in the same command that clicks it.** A rectangle read before the
  window was raised or maximized is stale, and a real click at stale coordinates lands on whatever is there
  now — on 2026-09-13 one such click navigated the app to Work Center Setup instead of toggling the switch it
  was aimed at.
- Until that agent is restored, use the PowerShell UIA recipe in this file. It needs no app change
  and no restored package reference.
- When XamlMcp is wired again, prefer it for `tree`, `search`, `props`, `set-prop`, `action`,
  `wait-for`, and `screenshot`, because it sees XAML node identity, style classes, and resources
  that UIA does not expose.
- Keep this recipe for window-state reads even then. XamlMcp screenshots use `RenderTargetBitmap`
  and do not capture native HWND or airspace content, and it has no equivalent of
  `GetWindowPlacement` for maximize and restore-size checks.
- `xamlmcp check --json` reporting a live instrumented app is the signal that attaching is possible once
  the server is registered again. If it reports nothing, fall back to this procedure.
- `.github/instructions/mcp-doc-research.instructions.md` is the source of truth for which servers are
  registered. Update it when the agent is restored rather than restating status here.

## Rules

- Verify the running app; do not add automation hooks to production code. If a control needs a
  stable hook, add `AutomationProperties.AutomationId` in XAML as the deliberate fix.
- Do not modify the build to make automation easier. Automate the same artifact users run.
- Run one automation session at a time, and avoid it while the user is typing. Automation takes
  focus and can move the cursor.
- Match privilege levels. A non-elevated shell cannot automate an elevated window. When this workstation needs
  administrator rights, use the account recorded in `.github/memories/repo/workstation-elevation.md`; raise the
  prompt and type the password there rather than passing it through a command line.
- Treat UI driving as read-only by default. Do not trigger destructive actions such as delete,
  approve, or submit unless the user asked for that flow.
- Always close the app when finished so no orphan process is left holding database connections.
- Prefer a build plus a focused test for logic. Use UI automation for what only the running app can
  prove.

## Roadblocks that stopped a driven run, and why

Each of these was found the hard way on 2026-10-19, driving feature 012's verification on the home workstation
(`johnk`). They are recorded because every one of them complains in the app's voice — "the shell never appeared",
"no ListItem matched", "a request that ignores what you typed" — while the fault is in the driver. All are fixed in
`scripts/ui-automation/`. The working recipe and the full per-roadblock detail are in
[`repo/ui-automation-drive.md`](../../../memories/repo/ui-automation-drive.md) and
[`scripts-automation-ui-automation.md` §11](../../../../docs/scripts/scripts-automation-ui-automation.md).

- **The launcher's executable path was empty.** `ui-drive.ps1` defaulted `-Exe` to `"$PSScriptRoot\..\..\bin\..."`,
  and `$PSScriptRoot` is **not populated in a parameter default** — the path resolved to `C:\..\..\bin\...` and every
  launch failed the `Test-Path` guard. `-Exe` is resolved after the param block now. The other two scripts already
  did this; if you write another, do the same. Count the levels from `$PSScriptRoot` (`…\scripts\ui-automation`):
  **two** parents reach the repo.
- **A missing connection string threw.** `-Action launch` threw when neither `-ConnectionString` nor
  `MTM_WAITLIST_DB_CONNECTION_STRING` was set, on a machine that carries neither. The app resolves its own store from
  `appsettings.json`, so the override is optional and nothing is overridden when nothing is offered.
- **The walk signed in as an account the machine does not hold.** `-User` defaulted to a literal `JKOLL`; the store
  on this workstation has `JOHNK`. The walk then waited two minutes for a shell that could never appear and reported
  it as a launch failure. `-User` now defaults to `MTM_WAITLIST_DEV_USER` and then to `%USERNAME%`, and a sign-in that
  does not reach the shell names the account it tried. **A failed sign-in is a credential problem first:** read the
  sign-in window (`-Action dump`) and confirm the identifier before suspecting the app, and remember the store asks
  for a new password after repeated failures.
- **A toggle button answered neither `Invoke` nor `SelectionItem`.** WinUI's own header switches
  (`ShellPage_LocalWorkCentersToggleDefault`, `ShellPage_SortButtonDefault`) advertise `TogglePattern`. Without that
  arm, `Invoke-MtmElement` refused a control that is plainly operable. It is tried after `Invoke` and `SelectionItem`.
- **Look twice.** A wizard step draws its controls a moment after the page around them; a single UIA walk finds only
  the navigation pane and calls the step missing. `click-item`/`click-button` poll for up to `-FindSeconds`
  (default 10), and their failure message says "within 10 s" so a real absence stays distinguishable.
- **Write the text, do not assign it.** `ValuePattern.SetValue` sets a control's value model without producing a
  keystroke, and a commit-on-parse control (the skid count `NumberBox` is one) submits the number it parsed from its
  own text — so a request raised by this route silently carried the default `1` while nothing reported a problem.
  `Set-MtmText` types with the keyboard, `-Commit` adds the Tab that commits, and the value is read back and warned
  about if it did not take. **A password field reads back as `●●●●`**: accept a mask whose length matches, or every
  correct PIN looks like a refused one.
- **`NOT REACHED` in a walk summary is not a failure.** Those steps name example items and work centres that may no
  longer exist on the current data. Read the summary line — surfaces audited and findings — and treat the names as
  examples to refresh.

Two facts about the app itself, not the driver:

- **The waitlist filter is a toggle and it starts OFF.** Turned on, it narrows the list to this computer's Local Work
  Centers (its hot work centers), so a store whose open work sits elsewhere renders `No Requests Right Now`; turning
  it off is the difference between an empty list and a list.
- **The app is single-instance.** A second launch says "already running" and dumps the existing window, so a cold
  start is `-Action kill` first, and always close the app when finished so no orphan holds store connections.


