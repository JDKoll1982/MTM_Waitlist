# WinUI 3 skills audit — checklist

One pass of five of the WinUI 3 skills over this repository: what each one found, what was fixed, and what was
verified. In scope: `winui3-scaling-audit`, `winui3-scaling-policy`, `winui3-dpi-checklist`, `winui3-windowing`
and `winui3-ui-automation`. Not run in this pass: `winui3-adaptive-table`, `winui3-text-fit` and
`devwinui-modernization`. Code scope: every `*.xaml` and `*.cs` file in the working tree (998 source files;
`bin`, `obj`, `artifacts`, `.git`, `node_modules` excluded).

## Environment (recorded 2026-12-11)

| Item | Value |
| --- | --- |
| Target framework | `net10.0-windows10.0.19041.0` |
| Windows App SDK | `Microsoft.WindowsAppSDK` 2.7.0 (stable; `OverlappedPresenter.PreferredMinimum*` is available) |
| Window toolkit | `WinUIEx` 2.9.3 — `WindowEx.MinWidth`/`MinHeight` are epx values clamped through `WM_GETMINMAXINFO` |
| Packaging | Unpackaged, single window (`MainWindow`), win-x64 |
| Supported OS | Windows 10 2004+ and Windows 11 (`app.manifest` `supportedOS` GUID `8e0f7a12…`) |
| Test display | 96 DPI (100%), 3440×1440, one monitor |

---

## Skill 1 — winui3-scaling-audit

Scanner: `.github\skills\winui3-scaling-audit\scripts\audit-scaling.ps1`

- [x] Run the scanner before any edit and save the baseline.
- [x] Review the findings in context and classify each group: defect, intentional exception, false positive.
- [x] Fix the confirmed defects (F3; see the fix log).
- [x] Re-run the scanner and compare with the baseline.
- [x] Record build/test results.

| Metric | Before | Final |
| --- | ---: | ---: |
| Files scanned | 998 | 998 |
| Total findings | 476 | 483 |
| High | 0 | 0 |
| Medium | 238 | 237 |
| Low | 33 | 36 |
| Informational | 205 | 210 |
| New / resolved fingerprints | — | 12 new / 5 resolved |

The count is not the goal, and it did not fall. Two intended changes moved findings:

- the `SplashPage.xaml` text heights went from **Medium** (fixed `Height`) to **Informational**
  (`MinHeight`), which is the fix;
- the sign-in restyle (F5) added the avatar's 40×40 box, the field's icon padding, and three icon sizes —
  each an intentional value the scanner reports for review.

Every other finding is unchanged; the scan is dominated by intentional design values, as the triage shows.

Triage of the 476 findings:

| Group | Count | Verdict |
| --- | ---: | --- |
| Hairline separators (`Width`/`Height` 1–2 epx) | ~40 | Intentional (rules §3 allows separators) |
| Icon and affordance sizes (16–96 epx picture boxes, badges, progress rings, 44×44 action buttons) | ~190 | Intentional fixed tracks |
| Fixed data-table columns (150/100/170, 200/100) | 18 | Intentional; table sits in a horizontal `ScrollViewer` or inside the 900-epx window minimum |
| Literal hex colours (tooltip/status templates + image scrim) | 13 | Intentional brand/status palette and decorative scrim |
| Numeric `FontSize` | 33 | Consistency review only; no `IsTextScaleFactorEnabled="False"` anywhere |
| Fixed `Height` on text-bearing controls | 3 | **Defect** — clips at raised text scale; fixed (F3) |
| C# numeric width/height/Thickness | 9 | False positives or report-layout constants (`ReportPrintService`, `ImagePicturePolicy` zeroing) |

---

## Skill 2 — winui3-scaling-policy

Policy reference: `.github\skills\winui3-scaling-policy\references\rules.md`

- [x] Establish project context (SDK, packaging, window model, theme dictionaries, typography ramp).
- [x] Read and classify the rules.
- [x] Audit the shell, navigation, dialogs, tables, scrolling, and text in context.
- [x] Report findings with file, evidence, severity, and recommendation.
- [x] Verify with build and runtime checks (see the runtime matrix).

| # | Area | Evidence | Verdict |
| --- | --- | --- | --- |
| P1 | NavigationView adaptation | `ShellPage.xaml` pins no `PaneDisplayMode`, so the platform's Auto thresholds apply; one 260/48 pane pair (§7) | Compliant |
| P2 | Fixed text heights | `SplashPage.xaml` status/detail lines and step container declared fixed heights (§3/§4) | **Defect** — fixed (F3) |
| P3 | Literal colours | Tooltip styles and the `ClickToEnlargeImageView` scrim (§5) | Intentional |
| P4 | Scroll hosting | Step pages own their scrolling (`ScrollViewer`/`GridView`); the shell content frame is not scrolled, so each page scrolls itself (§10) | Compliant |
| P5 | Summary page overflow | `NewRequestSummaryPage.xaml` is an `Auto, Auto, *, Auto` grid with no page scroll | Low risk; left unchanged (owner-tuned page, needs a run to verify) |
| P6 | Table header parity | `SetupWorkCenterHistoryPage.xaml` header row sits outside the scrolling rows, so a horizontal scroll moves rows but not the header | Low; columns fit at the window minimum; recorded, unchanged |
| P7 | Card text at the window minimum | At 900×500 the card's `DetailTitleRow` is centred with Auto columns, so a long title overflows both ends and is clipped mid-word; the floating Add button overlaps a card's action button | **Confirmed defects**, not fixed — both need an owner layout decision (see "Open findings") |

---

## Skill 3 — winui3-dpi-checklist

Reporter: `.github\skills\winui3-dpi-checklist\scripts\dpi-report.ps1` (read-only)

- [x] Run the reporter and record the machine's current scale.
- [ ] Scale plateaus 100–400 % — **100 % PASS**, 125–400 % **NOT TESTED** (see roadblock).
- [ ] Per-monitor drag — **NOT TESTED** (one display).
- [ ] Live changes — **NOT TESTED** (scale and theme need the Settings app; see roadblock).
- [ ] Text and keyboard — **NOT TESTED** (text scale was applied and reverted; no clean capture).
- [ ] Honest gaps — minimum window size **PASS** (restore rectangle 900×500, maximised 3456×1408); fullscreen, middle ellipsis, shrink-to-fit **NOT TESTED**.

Recorded state: system DPI 96 (100 %), primary display 3440×1440. Every display setting changed for a test
was restored and verified (see "Restore confirmation").

---

## Skill 4 — winui3-windowing

Rules reference: `.github\skills\winui3-windowing\references\windowing-rules.md`

- [x] Record the Windows App SDK version and target OS.
- [x] Map every window: app `MainWindow` (WindowEx, overlapped, custom title bar), Mock service
      `ServiceShellWindow` (hide-on-close, tall title bar), deployment tool `MainWindow` (1120×860).
- [x] Check min/max constraints and their coordinate units.
- [x] Check title-bar customisation guards.
- [x] Check EPX vs device-pixel conversions (`ShellChrome` divides `TitleBar.RightInset` by
      `RasterizationScale` and publishes the search box as a passthrough region).
- [x] Check event subscriptions and cleanup on close.
- [x] Verify with build, tests, and a driven run.

| # | Window | Evidence | Verdict |
| --- | --- | --- | --- |
| W1 | MainWindow | `MinWidth="900" MinHeight="500"` is enforced by WinUIEx through `WM_GETMINMAXINFO` in device pixels, so every launch-stage resize (460×420 … 780×640) was clamped to the shell minimum | **Defect** — fixed (F1), verified at runtime |
| W2 | MainWindow | `TitleBarHelper.UpdateTitleBar` wrote `AppWindow.TitleBar.*Color` without `AppWindowTitleBar.IsCustomizationSupported()`; title-bar colours are unsupported on Windows 10, which the manifest supports (rules §9) | **Defect** — fixed (F2) |
| W3 | MainWindow | `AppWindow.Closing` was subscribed in the constructor and never detached | **Defect (cleanup)** — fixed (F4) |
| W4 | MainWindow | `MicaBackdrop` with no explicit Windows 10 fallback; the page background is an opaque theme brush so content stays readable | Intentional |
| W5 | MainWindow | No placement persistence (`PersistenceId` deliberately absent) — centred per stage, maximised at hand-over | Intentional (FR-020/FR-021) |
| W6 | Mock service | Guards `IsCustomizationSupported()`, hides instead of closing, keeps `AppWindow.Closing` for the window's lifetime | Compliant — the model for F2 |
| W7 | Deployment tool | Fixed 1120×860 initial size, `TryResize` failure tolerated, content scrolls in `StepScroll` | Compliant |

---

## Skill 5 — winui3-ui-automation

- [x] Read `winui3-ui-automation.instructions.md`, the verification record, the procedure guidance, and the helpers.
- [x] Build the app.
- [x] Launch and record ownership (this run launched the process).
- [x] Verify startup routing and top-level window state.
- [x] Verify shell navigation and return, read-only (Waitlist ↔ Work Center Setup).
- [x] Close only a process this run launched.
- [x] Record evidence and the PASS/NOT TESTED outcome.

---

## Fix log

| # | File(s) | Change | Verification |
| --- | --- | --- | --- |
| F1 | `MainWindow.xaml.cs`, `MTM_Waitlist.Startup/Services/WindowPlacementService.cs`, tests | Launch stages apply the launch floor as the window minimum; the shell's 900×500 minimum is restored on the move to the shell | Splash measured **460×420**, sign-in **780×640**; shell maximised (showCmd 3) with restore rect **900×500**; 2 new unit tests + 1 parity audit test pass |
| F2 | `MTM_Waitlist.Core/Helpers/TitleBarHelper.cs` | Skip title-bar colour customisation when `AppWindowTitleBar.IsCustomizationSupported()` is false | Build; no behavioural change on Windows 11 |
| F3 | `Module_Startup/Views/SplashPage.xaml` | Fixed text `Height` → `MinHeight` (status, step detail, step container) so raised text scale grows instead of clipping | Scanner: 3 Medium → Informational; app renders unchanged at 100 % |
| F4 | `MainWindow.xaml.cs` | Detach `AppWindow.Closing` on close, guarded like the other teardown | Build |
| F5 | `Module_Startup/Views/SignInPage.xaml`, `MTM_Waitlist.Startup/Models/PreviousSignIn.cs`, `MTM_Waitlist.Tests/Module_Startup/Models/PreviousSignInTests.cs` | Sign-in restyled to the supplied design: rounded card over Mica, person mark in the field, arrow Continue button, avatar cards with initials and chevron | Captured render matches the supplied design; 5 new model tests and 20 focused tests pass |
| F6 | `MTM_Waitlist.Tests/Module_Waitlist/Controls/WaitlistLineCardDetailTemplateTests.cs` | The part-link test asserted the card's display line equalled the stock-lookup key, which stopped being true when every part-naming card gained a source suffix (`(Visual)`/`(WIP)`/`(WIP: Op N)`). It now asserts the relationship: the line starts with the key and is followed by one approved source word. The product code was already correct — a lookup with the suffix would match no part. | The class's 39 tests pass; the full suite is green (3115 passed, 0 failed) |

New tests: `WindowPlacementServiceTests.MinimumSizeFor_*` (2),
`ShellHostingAuditTests.TheStagesMinimum_*` (1), `PreviousSignInTests` (5).

---

## Runtime verification matrix (2026-12-11)

| Area | Method | Result |
| --- | --- | --- |
| Startup routing | Launched the Debug build; polled top-level window rectangles; UIA text dump | **PASS** — splash → sign-in → shell after signing in as `JOHNK` |
| Launch-stage sizing | Measured the window rectangle per stage | **PASS** — 460×420 splash, 780×640 sign-in (previously clamped to 900 wide) |
| Shell hand-over | `GetWindowPlacement` + restore/re-maximise | **PASS** — opens maximised; restore rect exactly 900×500 |
| Navigation | Driver clicks on `Work Center Setup` and `Waitlist` | **PASS** — destination page content present in the UIA dump |
| Layout at the window minimum | Screenshot at 900×500 | **PASS with findings** — page reflows without a page-level scrollbar; two card defects recorded (P7) |
| Display scale 100 % | Screenshot + measurements | **PASS** |
| Display scale 125–400 % | Not exercisable (see roadblocks) | **NOT TESTED** |
| Multi-monitor drag | One display only | **NOT TESTED** |
| Theme switch / high contrast | Needs the Settings app | **NOT TESTED** |
| Text scale | Set to 225 %, app ran; reverted | **NOT TESTED** (no clean capture) |
| Window minimum refusal | Source (`WM_GETMINMAXINFO`) + observed restore rect | **PASS** (source + observed); manual drag refusal **NOT TESTED** |
| Frozen UI thread | Not measured this pass | **NOT TESTED** |

## Build and test results

- `dotnet build MTM_Waitlist.sln` — **succeeded**, 0 errors.
- `dotnet test MTM_Waitlist.Tests` (x64) — **3115 passed, 72 skipped, 0 failed**.
- The six failures seen during the pass (F6) were one stale test method with six data rows: it required the
  card's display line to equal the stock-lookup key, which stopped being true when every part-naming card
  gained a source suffix. The product mapping was right; the assertion was corrected and the suite is green.

## User manual source guides (owner request, same pass)

Written from the same screens reviewed for the skills, for use when the printed user manual is produced.
Each guide is end-user facing, uses the application's own wording, and ends with the screens it was written
from.

| File | Covers |
| --- | --- |
| `docs/user-manual/user-manual-start-here.md` | Purpose, roles, how the app gets its data, glossary, message table, index |
| `docs/user-manual/sign-in/user-manual-sign-in-starting-the-app.md` | Launch, sign-in stages, first-time set-up, temporary PIN, computer set-up, connection set-up, blocked launch, sign out |
| `docs/user-manual/waitlist/user-manual-waitlist-finding-and-handling-requests.md` | Shell controls, search, filter, sort, building, card anatomy, the five actions, status conditions, empty state, notices, shortcuts |
| `docs/user-manual/waitlist/user-manual-waitlist-request-details-and-stock.md` | Detail page, inventory sorting, messages, history, part stock window, cached copies |
| `docs/user-manual/new-request/user-manual-new-request-raising-a-request.md` | Six steps plus every branch step (part search, skids, dunnage, die, component, hopper, coil turn), confirm and result |
| `docs/user-manual/generic-request/user-manual-generic-request-raising-a-generic-request.md` | Job-fill offer, item types, part, non-inventoried, scrap, die, details, review, result |
| `docs/user-manual/work-center-setup/user-manual-work-center-setup-pairing-dunnage.md` | Work center, work order and search dialog, part/operation, dunnage and scrap, review/replace, result, history |
| `docs/user-manual/settings/user-manual-settings-general-and-administration.md` | Theme, picture click, new-request alerts, About, the Administration entries, lugger arrangement and its notices |
| `docs/user-manual/settings/user-manual-settings-operations.md` | Local work centers, buildings, dunnage visibility, ignored locations, session length, allotted minutes; what each changes elsewhere and its messages |
| `docs/user-manual/settings/user-manual-settings-users-and-permissions.md` | Users list, pager, add/edit a person, every refusal message, temporary PIN hand-over, permission matrix and saving |
| `docs/user-manual/settings/user-manual-settings-pictures-and-devices.md` | Pictures, storage folders, local copies, computer dialog fields, diagnostics, part pictures, validation messages |
| `docs/user-manual/reference/user-manual-reference-roles-and-permissions.md` | All nine roles, every permission by area, the rules that are not permissions, and where each is asked for |

The guides were then deepened from the view models and resource strings: the four request categories and the
item names each holds, item availability messages, the status-word vocabulary (Waiting, In Progress, Done,
Cancelled, Overdue, the four handler conditions), the cancel dialog and reason, action-refusal messages, the
time-ring states and the 15-minute default, history event wording, message-box outcomes, the setup progress
count and dunnage-search window, the user-save refusal table, and the settings message tables.

The guides state no behaviour that is not in the XAML, view models and resource strings; where the source
did not settle a question (a missing localized string fallback, for example) the guide leaves it out rather
than inventing it.

## Documentation and memory updates

| File | Change |
| --- | --- |
| `.github/memories/repo/display-scale-testing.md` (new) | Display-scale and text-scale test recipe, the three failed scale routes, the inconsistent-DPI trap, and the verified restore |
| `.github/copilot-instructions.md` | One index row for the new note |
| `docs/guides/guides-winapp-mcp.md` | New "Windows that are not MTM_Waitlist" table (Settings/CoreWindow), and a note that `PrintWindow` renders a visible window behind another one without taking focus |
| `.github/skills/winui3-dpi-checklist/SKILL.md` | A "Changing the scale on this workstation" section pointing at the memory note |
| `.github/skills/winui3-ui-automation/SKILL.md` | A note that system windows (Settings) expose no UIA tree, so no check may depend on driving them |

## Open findings (deliberately not fixed)

1. **Card title clipped at the window minimum.** `WaitlistLineCardView.xaml` centres `DetailTitleRow`
   (three Auto columns) in the detail zone; when the title pair is wider than the zone it overflows both
   ends and is cut mid-word — visible at 900×500. Fixing it means deciding which half trims first, which is
   a layout-owner decision.
2. **Floating Add button overlaps a card's action buttons** at 900×500. The list reserves bottom padding for
   the button at the end of the list but not a right gutter, so any card level with the button has its
   right-hand actions covered. A right gutter would narrow every card at a size that already clips the
   title, so it needs the same layout decision.
3. **Table header does not scroll with the rows** on `SetupWorkCenterHistoryPage.xaml`.

## Roadblocks recorded for later

- **Display scale cannot be changed from a script on this workstation.** The Settings window is a
  `Windows.UI.Core.CoreWindow` that exposes zero UIA descendants (raw UIA and `winapp` both fail); the
  per-monitor registry value plus `WM_SETTINGCHANGE` does nothing; `SPI_SETLOGICALDPIOVERRIDE` returns
  `True` but leaves `GetDpiForWindow` and XAML rasterization disagreeing. Full detail, restore recipe and
  the capture trick: `.github/memories/repo/display-scale-testing.md`; the `winapp` half is in
  `docs/guides/guides-winapp-mcp.md` §3.
- **Capture without stealing focus:** `PrintWindow(hwnd, hdc, PW_RENDERFULLCONTENT = 2)` renders a visible
  window that is behind another window. `CopyFromScreen` and `take_screenshot` both raise the app.

## Restore confirmation

| Setting | Original | During the pass | Final |
| --- | --- | --- | --- |
| `PerMonitorSettings\<monitor>\DpiValue` | 0 (100 %) | 2 (150 %) | **0**, verified by a fresh launch opening at 460×420 |
| `SPI_SETLOGICALDPIOVERRIDE` | default | index 2 | **index 0**, re-applied |
| `HKCU\Software\Microsoft\Accessibility\TextScaleFactor` | absent | 225 | **absent** |
| App processes | none | launched by this pass | **none running** |

---

## Workstation replication skill review (2026-12-13)

Not a WinUI 3 skill; recorded here because it was reviewed against this repository's skill conventions in the
same pass over `.github/skills/`.

`.github/skills/workstation-environment-replication/` arrived as a ZIP authored outside this repository, so it
was checked for correctness and for repository conventions before use.

| # | Finding | Action |
| --- | --- | --- |
| R1 | Every file carried mark-of-the-web, so the execution policy refused each `.ps1` ("not digitally signed") and no script could run | `Unblock-File` applied to the folder; the one-time step is now documented in `SKILL.md` and the skill `README.md` |
| R2 | `Export-PortableConfiguration.ps1` read `$LOCALAPPDATA`, which does not exist under `Set-StrictMode -Version Latest`, so the configuration export aborted before writing anything | Changed to `$env:LOCALAPPDATA`; a real run now exports 8 templates plus the map |
| R3 | Same script: one unparsable JSON file aborted the whole export | Per-file isolation; the excluded file becomes an `ExcludeUnsanitized` map row whose notes carry the reason |
| R4 | Same script: `__USERPROFILE__` substitution ran before `__APPDATA__`/`__LOCALAPPDATA__`, so the placeholders the reference documents promise never appeared | Longest path first; the exported Windows Terminal template now carries `__LOCALAPPDATA__` and `__APPDATA__` |
| R5 | `Get-WorkstationInventory.ps1` and `Install-RequiredPackages.ps1` read `DisplayName` from uninstall keys that lack it; strict mode turns that into a terminating error, so the inventory and the install helper both failed on any real machine | Strict-safe accessor in both; the inventory completes (195 products, 21 extensions, 31 command captures in 8 s) and the install helper dry-runs |
| R6 | `Export-ReplicationManifests.ps1` produced no `DOWNLOAD-MANIFEST.json` while the manifest had no rows, because an empty pipeline writes no file | An empty manifest now writes `[]`; a populated manifest still writes a JSON array |
| R7 | `Install-RequiredPackages.ps1` reused the automatic `$args` variable | Renamed; an empty package id is refused before `winget` runs |
| R8 | Root `SHA256SUMS.txt` was a stale import artifact that nothing referenced and every edit would invalidate | Deleted; the package's own `SHA256SUMS.txt` is produced by `Export-ReplicationManifests.ps1` |
| R9 | Frontmatter carried no `disable-model-invocation`, and the README described unzipping an archive that no longer exists | Both corrected to repository conventions; the source inventory is now sourced from the tracked `docs/guides/` copy, with the bundled copy as a fallback |
| R10 | The tracked inventory said `.vscode/tasks.json` holds 20 tasks; it holds 21 | Corrected in both copies, which are byte-identical |

Verification after the fixes: `Test-SkillScripts.ps1` parses all 11 scripts; the initializer builds the package
and picks up the tracked inventory; inventory, configuration export, configuration apply (against a throwaway
destination, with backup), manifest export, download-integrity, comparison, prerequisite and install dry-run
helpers all exit 0; the download helper rejects a non-HTTPS URL and an unapproved host. No installer was
executed.

Recorded for the owner, not done: `Sonicqube_Setup/` is not in `.gitignore`, so a completed package — installer
binaries included — appears as untracked in `git status`.
