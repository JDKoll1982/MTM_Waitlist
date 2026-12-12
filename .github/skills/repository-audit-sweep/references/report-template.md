# Repository audit — <YYYY-MM-DD HH:mm>

Prepared <weekday, date, time> on <computer name>. This report is written for the person who asked for the audit: what was checked, what changed, what it means in everyday use, and what still needs a decision. It is
not a technical changelog, and it is not a substitute for the checklist the run kept.

## The short version

- **Checked:** <N> areas across <N> files.
- **Changed:** <N> things, each listed below.
- **Found but left alone:** <N>, each with the reason.
- **Not tested:** <N>, each named honestly.

## What was checked

| Area | What that means | How it was checked | Result |
| --- | --- | --- | --- |
| Screen layout and scaling | Text and controls stay readable when the window is resized, display scale changes, or Windows text size is raised | Repository scanner, then each relevant finding read in its actual layout | <result> |
| Windows behaviour | The window opens at the right size, keeps a usable minimum, and its title bar works | Windowing rules and the running application | <result> |
| Running application | The screens actually appear, and moving between them works | Windows UI Automation against the built application | <result> |
| Display settings | The application behaves at the display scales and text sizes actually exercised | Manually selected Settings values, named display checkpoints, and restore verification | <result> |
| Code and structure | No confirmed dead or contradictory code remains behind the screens | Repository graph, validated findings, and source review | <result> |
| Optional modernization | Dependencies, security, performance, documentation, localization, and toolkit opportunities | Read-only optional audits, only when `--all` was requested | <result / NOT RUN> |

## What changed

### 1. <Plain-language title>

**What you might notice:** <what a person will see or do differently — or "nothing visible; this only
prevents a failure">.

**Why it matters:** <the problem in everyday terms, and what could have gone wrong without the change>.

**What was verified:** <the build, the tests, the screen, the measurement — only what was actually done>.

*Repeat one subsection per change, most noticeable first. Do not include changes that were merely proposed.*

## What was found but not changed

| Finding | Why it was left |
| --- | --- |
| <finding in plain language> | <needs a product decision / would change behaviour / cannot be tested safely here / outside scope> |

## What was tested — and what was not

| Check | Result |
| --- | --- |
| Baseline build | PASS / FAIL — <counts or build summary> |
| Final build | PASS / FAIL — <counts or build summary> |
| Test suite | PASS / FAIL — <passed, failed, skipped; compare with baseline> |
| The application opens and reaches the waitlist | PASS / NOT TESTED — <reason> |
| Moving between the main screens | PASS / NOT TESTED — <reason> |
| Window at its smallest usable size | PASS / NOT TESTED — <measured dimensions> |
| Display scale 100 % / 125 % / 150 % / 175 % / 200 % | <per plateau: PASS / FAIL / NOT TESTED; include only scales actually available> |
| Windows text size raised | PASS / NOT TESTED — <reason> |
| Light and dark themes | PASS / NOT TESTED — <reason> |
| High Contrast | PASS / NOT TESTED — <reason> |
| A second monitor | PASS / NOT TESTED / NOT APPLICABLE — <reason> |

A check is `NOT TESTED` unless it was actually performed. "The build succeeded" is not a test of how the
screen looks. A screenshot is evidence only after a person has inspected it for clipping, blank rendering,
missing content, and the intended application window.

## Windows settings used during testing

| Setting | Before | During the test | Final |
| --- | --- | --- | --- |
| Display resolution | <value> | <value or per-checkpoint values> | <value> |
| Display scale shown in Windows Settings | <value / not recorded> | <value / per-checkpoint values> | <value / not recorded> |
| Captured DPI registry values | <AppliedDPI / LogPixels / Win8DpiScaling> | <checkpoint values> | <values> |
| Windows text size | <value / not recorded> | <value / per-checkpoint values> | <value / not recorded> |
| App theme | <light / dark / value> | <value> | <value> |
| High Contrast | <on / off and scheme> | <value> | <value> |
| Minimize/maximize animation preference (`MinAnimate`) | <value / missing> | <value> | <value> |

The display-state script captures raw DPI-related registry values; it does **not** reliably translate those
values into the percentage shown in Windows Settings. Enter the Settings percentage from direct observation.
Likewise, `MinAnimate` is one animation preference, not a complete inventory of every Windows animation.

Final verification: `<restore wrapper verdict, or read-only baseline verification when no setting changed>` on <date time>.
Restore and independent verify exit codes: `<restore exit code or N/A>` / `<verify exit code>`. Evidence: `<run folder path>`.

## Before and after

| Measure | Before | After |
| --- | ---: | ---: |
| Files examined in the defined scope | <N> | <N> |
| New or removed paths in the defined scope | 0 | <N added> / <N removed> |
| Scaling scanner findings needing review | <N> | <N> |
| Confirmed defects | <N> | <N remaining> |
| Tests passing | <N> | <N> |

Path inventory counts do not count edits to existing files. Explain any count that is not directly comparable,
for example a changed scanner version or a different set of available display plateaus.

## What was found but not tested

| Item | Why it could not be tested |
| --- | --- |
| <device, display scale, screen, or workflow> | <not available / not safe to exercise / runtime skipped / tool limitation> |

## Appendix — files touched, and where the evidence is

- **Files changed:** <one line each, in the form `path — what changed`>
- **Files added:** <one line each>
- **Pre-existing dirty files:** <list paths or point to the private run evidence; do not imply they were changed by this run>
- **Evidence:** <the external run folder holding scanner reports, checkpoints, screenshots, build/test logs, and restore evidence>
- **Commands used:** <the handful of commands a maintainer can repeat, one per line>

## What you need to do

1. <one action per line, in the order they should be done>
2. <…>

If there is nothing, write: **Nothing needed from you.**
