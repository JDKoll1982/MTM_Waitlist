# Driving the app with WinApp MCP

`winapp` is the desktop-automation MCP server declared in this repository's `.mcp.json`. It gives an AI
session hands and eyes on a running Windows application through UI Automation, the same underlying
technology the PowerShell driver in `scripts/ui-automation/` uses.

This page records what the server actually is, which of its tools work on `MTM_Waitlist`, and the traps
that cost time on the first full run. Everything here was exercised against the real application on
2026-12-04 — the verification log is at the end.

---

## 1. What it is

| Fact | Verified value |
| --- | --- |
| npm package | `winapp-mcp` 2.0.0, last published 2026-03-27 |
| Launch command | `cmd /c npx -y winapp-mcp` |
| What `npx` actually runs | a thin Node shim, `bin/winapp-mcp.js`, that spawns a bundled `server/WinAppMCP.exe` with `stdio: 'inherit'` |
| Server identity | `initialize` answers `serverInfo.name = "WinAppMCP"`, `serverInfo.version = "1.0.0.0"` |
| Protocol | negotiates MCP `2025-06-18`; advertises `tools` (with `listChanged`) and `logging` only |
| Tools | **54**, not the 55 the package README claims |
| `resources` / `prompts` | not implemented (`resources/list` → `-32601 Method not available`) |
| Runtime | self-contained .NET 10 (`includedFrameworks`: `Microsoft.NETCore.App` and `Microsoft.WindowsDesktop.App` 10.0.5) — the machine needs **no** .NET runtime or SDK |
| Download | 308 files, **145 MB** on disk, fetched once into `%LOCALAPPDATA%\npm-cache\_npx\<hash>\` |
| Platform | `os: ["win32"]` only; `engines.node >= 18` |
| Built on | .NET 10 + FlaUI over `System.Windows.Automation` |

The version numbers disagree and that is not a fault to chase: the npm package is 2.0.0 while the bundled
assembly reports 1.0.0.0. Identify the release by the npm version, and read the server identity only to
confirm the handshake happened.

The upstream project is `floatingbrij/desktop-pilot-mcp` on GitHub. Its `homepage` field points at
`brijesharun.com/winappmcp`, which **does not resolve** — a dead link, not a network problem here.

## 2. Registering it

### Repository scope

Already declared in [`.mcp.json`](../../.mcp.json), beside `microsoft-learn`, `context7` and `serena`:

```json
{
  "mcpServers": {
    "winapp": {
      "type": "stdio",
      "command": "cmd",
      "args": ["/c", "npx", "-y", "winapp-mcp"]
    }
  }
}
```

The `cmd /c` wrapper is required on Windows because `npx` is a `.cmd` shim, which a stdio launcher cannot
exec without a shell. Drop the wrapper and the server simply never starts.

Upstream documents the unwrapped form (`"command": "npx"`) for VS Code, Claude Desktop and Cursor. That
is correct on those hosts only because they resolve `.cmd` shims themselves. Keep `cmd /c` here.

### Trusting the folder (Copilot CLI only)

The CLI **skips a workspace `.mcp.json` until the folder is trusted**, and says so only as one line of
warning on `copilot mcp list`:

```text
Warning: Skipped workspace MCP servers (.mcp.json) because the folder "C:\..." is not trusted.
```

That warning looks like a broken `.mcp.json` and is not — the file is fine, the CLI just has not been told
to read it. `trustedFolders` lives in `config.json` in the Copilot home (`%USERPROFILE%\.copilot\config.json`,
or `$COPILOT_HOME\config.json`), **not** in `settings.json`, so `copilot config` cannot set it. Two ways:

- At the folder-trust prompt, choose *"Yes, and remember this folder for future sessions"*.
- Add the key by hand. The file opens with two `//` comment lines, so strip them before parsing:

```json
{
  "trustedFolders": ["C:\\Users\\<you>\\Source\\repos\\MTM_Waitlist"]
}
```

`copilot mcp list` is the check: the warning disappears and `winapp`, `microsoft-learn`, `context7` and
`serena` are listed as workspace servers. `--add-dir <path>` trusts one folder for a single session without
persisting it.

### User scope — deliberately not used

`winapp` was registered at user scope on 2026-12-04 and removed the same day. Both user-level client
configurations are empty again:

| Scope | File | Key |
| --- | --- | --- |
| Copilot CLI / agent hosts | `%USERPROFILE%\.copilot\mcp-config.json` | `mcpServers` |
| VS Code | `%APPDATA%\Code\User\mcp.json` | `servers` |

The reason is cost with no benefit: 54 tool definitions on every request in every workspace, when the
repository already declares the server. `microsoft-learn`, `context7` and `serena` are repository-only for
the same reason.

The one thing user-scope registration would have solved — the CLI ignoring a workspace `.mcp.json` — is
solved properly by folder trust instead. See "Trusting the folder" above.

## 3. What works on `MTM_Waitlist`

Exercised in one session against the real app: launch, sign-in as `JOHNK`, the post-sign-in splash, the
shell, page navigation, the sort flyout, a minimized window, and a clean close.

| Status | Count |
| --- | --- |
| Worked | 48 |
| Ran, but not proven against a real target (no grid, no ComboBox, no expandable item, no distinct drop target in the tested screens) | 4 |
| Broken or unimplemented | 2 |

### Broken, with the reason

| Tool | What happens | Why |
| --- | --- | --- |
| `list_windows` | `ERROR: The requested property 'AutomationId [#30011]' is not supported` | The tool reads the `AutomationId` UIA property (id 30011) on each top-level window. Microsoft's own documentation states `AutomationIdProperty` is supported by every element in the control view **except top-level application windows**, and FlaUI's `AutomationProperty.Value` throws rather than returning a default when a property is unsupported. Reproduced on every call. |
| `wait_for_input_idle` | `ERROR: The method or operation is not implemented.` | A `NotImplementedException` in the server. Reproduced on every call. |

Use [`uia-common.ps1`](../../scripts/ui-automation/uia-common.ps1)'s `Get-MtmAppWindows` for the job
`list_windows` was meant to do — it is also the only supported way to enumerate this app's several
top-level windows.

### Windows that are not `MTM_Waitlist` (added 2026-12-11)

Driving a system window through this server does not work, so do not plan a check around it:

| Attempt | Result |
| --- | --- |
| `attach_to_app SystemSettings` | error — the tool did not attach by process name |
| `attach_to_pid` on the Settings process, then `get_snapshot` / `find_elements` | attaches, then reports **zero accessible elements**; the window is a `Windows.UI.Core.CoreWindow` and its XAML content is not inside that HWND's UIA subtree (raw `AutomationElement.FromHandle` sees 0 descendants too) |
| `take_screenshot` on the attached Settings window | error |
| `list_desktop_windows` | returned a malformed single line naming two windows, so it did not enumerate the desktop either |

The same `CoreWindow` shape is why the Settings app cannot be driven through
`System.Windows.Automation` from PowerShell: use the Settings app by hand, or read and write the setting
it would change. The display-scale case and its working restore recipe are recorded in
[`memories/repo/display-scale-testing.md`](../../.github/memories/repo/display-scale-testing.md).

### The four not proven

`select_option`, `expand_collapse_element`, `get_grid_item` and `drag_element` answered correctly on their
error paths, and `drag_element` ran a drag between two handles of the same element. None of the tested
screens (sign-in, splash, Waitlist, Work Center Setup) has a ComboBox, an expandable item, a DataGrid, or
two distinct drag endpoints, so success behaviour is unverified. Their error messages are clear and
accurate, which is the important part when a step misses.

### Strengths worth using

- **`get_snapshot` includes popups and flyouts.** Opening the "Sort by" flyout put `PopupHost`, `Popup`
  and its `MenuItem`s directly into the main-window tree. A PowerShell `FindAll` on the page root does not.
- **`invoke_element` drives the shell navigation exactly as the repo's driver does** — it selects a
  `NavigationViewItem` through `SelectionItemPattern` (`Selected [ListItem] "Work Center Setup"`).
- **`fill_form` sets a whole step in one call** — used for both the identifier and the PIN.
- **`find_item_by_property` reaches a `ListView` row through `ItemContainerPattern`**, without loading the
  whole list.
- **`screenshot_diff` and `annotate_screenshot` produce usable evidence.** A typed value showed up as
  `DiffPercent: 0.05%` against the pre-typing baseline.
- **`check_session_status` correctly reported a minimized window** and said what would still work.

## 4. The recipe for this app

The sign-in flow is three steps, and a naive launch → snapshot loop stops after the first.

```text
launch_app  exePath = bin\x64\Debug\net10.0-windows10.0.19041.0\win-x64\MTM_Waitlist.exe   -> app_NNNNN
wait_for_element  automationId = SignInWindow_Identifier
fill_form    fieldsJson = {"SignInWindow_Identifier": "<user or employee number>"}
click_element         automationId = SignInWindow_ContinueButton
wait_for_element  automationId = SignInWindow_Credential
fill_form    fieldsJson = {"SignInWindow_Credential": "<PIN>"}
click_element         automationId = SignInWindow_SignInButton
get_snapshot   maxDepth = 2                      # SplashPage_*, "Step 16 of 16"
click_element         automationId = SplashPage_ContinueButton   # only when the picture copies are stale
get_snapshot   maxDepth = 3                      # ShellPage_Navigation and the Waitlist card list
close_app
```

Anchors that identify a reached state:

| State | Anchor |
| --- | --- |
| Sign-in, identifier step | `SignInWindow_Identifier`, `SignInWindow_ContinueButton` |
| Sign-in, PIN step | `SignInWindow_Credential` (a `PasswordBox`), `SignInWindow_SignInButton` |
| Splash | `SplashPage_Progress` (`"Step 16 of 16"`), `SplashPage_ContinueButton` |
| Shell | `ShellPage_Navigation`, `ShellPage_WaitlistNavItem` |

`PasswordBox` accepts a written value: `fill_form` reported `OK: "SignInWindow_Credential" = "<PIN>"` and
the sign-in succeeded. The repo's PowerShell driver has to type it as keystrokes instead.

Never write a real credential into this file, a test, or a commit. Read it from the environment at run
time, as `.github/instructions/winui3-ui-automation.instructions.md` already requires.

## 5. Nine traps

1. **A credential-shaped first attempt can end the process.** A wrong PIN ended the run; the next call
   answered `Cannot get main window`. Check `list_apps` before blaming the window: an entry reading
   `(process may have exited)` is the real answer.

2. **`Cannot get main window` means the tracked window is gone, not that the app is unhealthy.** Every
   tool that resolves the window fails with it; `check_session_status` degrades to a bare
   `SessionLocked: False`. `list_apps` is the signal that distinguishes "app dead" from "window replaced".

3. **Stale app IDs are never removed.** `list_apps` accumulates every ID this session ever launched
   (`app_19840: (process may have exited)`), so it grows over a long session.

4. **`attach_to_app` and `attach_to_pid` return the existing ID** when the process is already tracked.
   Both answered `app_20696` for an already-attached process rather than minting a second handle.

5. **`get_element_bounds` and `read_element` report absolute screen coordinates; `annotate_screenshot`
   draws in window-relative coordinates.** The same `SignInWindow_Identifier` read `X=1310,Y=540` from
   `get_element_bounds` and was boxed at `(40,140)` by `annotate_screenshot` — a 1270×400 offset, the
   window origin. `click_at_coordinates` takes the **absolute** form. Compute click points from
   `get_element_bounds`, never from an annotation report.

6. **`wait_for_condition` compares the whole value, not a substring.** Waiting for `name` =
   `Signed in as JOHNK` timed out on an element whose name is `Signed in as JOHNK, with sign out options`.
   The full string matched immediately. The comparison is case-insensitive but exact.

7. **A screenshot of a minimized window can be blank, and it does not say so.** With the window minimized,
   `check_session_status` reported `WindowMinimized: True` and
   `Screenshots use PrintWindow API`; `take_screenshot_optimized` then returned a 900×500 **blank** frame.
   This matches the repo's own finding that `BitBlt` returns blank for WinUI content, and it means the
   PrintWindow fallback is not a substitute for a real capture here. Restore first
   (`restore_window`), then capture; the restored capture rendered correctly.

   The minimized case is the broken one: a **visible window that is merely behind another window** renders
   correctly through `PrintWindow(hwnd, hdc, PW_RENDERFULLCONTENT = 2)` (verified 2026-12-11 on the
   sign-in stage). That call never raises the window, so it is also the way to capture evidence without
   taking the person's focus — `take_screenshot` and a restored `CopyFromScreen` both bring the app to the
   front.

8. **`list_desktop_windows` gives no HWND and its output is malformed.** Entries are concatenated with no
   separator and the `AutomationId="` field is never closed:

   ```text
   "MTM_Waitlist" | PID=20500 | AutomationId="  "MTM_Waitlist - Visual Studio Code" | PID=26252 | ...
   ```

   Nothing in the server returns an HWND, so the HWND-targeted tools (`get_snapshot_hwnd`,
   `click_element_hwnd`, and every `windowHandle` parameter) cannot be fed from the server alone. Get the
   handle from PowerShell — `(Get-Process -Id <pid>).MainWindowHandle`, or `Get-MtmAppWindows` when the
   app owns more than one window.

9. **Desktop-wide tools are not app-scoped.** `get_clipboard` reads the machine clipboard and `release_all`
   releases every modifier key and mouse button on the desktop. Both are correct, and both affect anything
   the person is doing elsewhere.

## 6. When to reach for this, and when not to

| Question | Reach for |
| --- | --- |
| Prove which page appears, or what the window looks like, after a change | either — this is what both exist for |
| Read one value, or check that one control exists | the PowerShell driver (`ui-drive.ps1 -Action dump`), which is already in the repo and costs no install |
| Capture evidence, annotate a control, or pixel-diff two states | `winapp` — `annotate_screenshot` and `screenshot_diff` have no equivalent in `scripts/ui-automation/` |
| Prove a flyout or context menu rendered its items | `winapp` — `get_snapshot` includes popups |
| Wait for a page to settle | the PowerShell driver — `Wait-MtmUiSettled` polls the element count; `winapp`'s `wait_for_input_idle` is unimplemented |
| Walk every surface in one run | `uia-surface-walk.ps1`; `winapp` has no walk equivalent |
| Detect a frozen UI thread | `measure-ui-responsiveness.ps1`; `winapp` has no equivalent |
| Enumerate this app's windows | `Get-MtmAppWindows` — `winapp`'s `list_windows` is broken |

Treat `winapp` as a **runtime-driving peer** to the repo driver, not a replacement. The driver encodes
five hard-won faults (wrong `-Exe` default, missing connection string, hardcoded account, missing
`TogglePattern` arm, `NumberBox` that ignores a `ValuePattern` write) that `winapp` does not know about.
For anything that must **type into a control the app parses on commit**, the driver's keyboard path is
still the correct one.

## 7. Verification log

Recorded 2026-12-04 on this workstation, against
`bin\x64\Debug\net10.0-windows10.0.19041.0\win-x64\MTM_Waitlist.exe`.

- Handshake: `initialize` 1055 ms, `serverInfo` `WinAppMCP 1.0.0.0`, protocol `2025-06-18`,
  capabilities `logging` + `tools`; `ping` answered `{}`; `tools/list` returned 54 names;
  `resources/list` and `prompts/list` were not attempted further after `-32601`.
- Runtime: launched, signed in as `JOHNK` through the two-step identifier/PIN flow, passed the splash,
  navigated Waitlist → Work Center Setup → Waitlist with `invoke_element`, opened and dismissed the
  "Sort by" flyout, wrote and read the search box, minimized and restored the window, closed cleanly
  (`close_app` → `OK`, and the process was gone two seconds later).
- Evidence captured: annotated screenshot (three boxes, all landing on the correct controls), pixel diff
  of 0.05% for a typed value, UI-tree hashes before and after navigation (`340` → `62` elements).
- Sources for the two failure explanations:
  [AutomationElement.AutomationIdProperty](https://learn.microsoft.com/dotnet/api/system.windows.automation.automationelement.automationidproperty) —
  "supported by all UI Automation elements in the control view except top-level application windows" —
  and the FlaUI `AutomationProperty` guidance that `Value` throws when a property is unsupported while
  `TryGetValue` returns false.

## Related

- [scripts-automation-ui-automation.md](../scripts/scripts-automation-ui-automation.md) — the PowerShell
  driver, its primitives, and the faults it encodes.
- [`.github/memories/repo/mcp-tooling.md`](../../.github/memories/repo/mcp-tooling.md) — where each MCP
  server is registered and how to diagnose one that will not load.
- [`.github/instructions/mcp-doc-research.instructions.md`](../../.github/instructions/mcp-doc-research.instructions.md) —
  which doc servers exist and where they live.
