# QOL Refactor — Before and After Design

Workflow: `startup-launch` · Screen: launch surface · Refactor: `automatic-hand-over`

Proposed by: John Koll · Date: 2026-12-05 · Design record: `automatic-hand-over-design.json`

## A. Current State

The launch window states how far the launch has got and names the step under way. The picture refresh is a
best-effort step: when a picture share cannot be read it records its own line and the launch carries on.

At the end of the launch the host checks whether the picture refresh failed. When it did, it arms a hold before
the hand-over: the launch window stays at 100% on "Opening the first screen", draws the picture-copy notice, and
waits for the person to press **Continue**. Nothing on the surface says the launch has already succeeded — it
reads as a launch that is stuck on its last step.

This is exactly the state in the supplied capture: with the plant shares unreachable, the splash sits at 100%
until someone clicks Continue, and only then does the main window open.

![BEFORE — current implementation](automatic-hand-over-before.png)

The live capture this reconstruction mirrors is kept beside it: `automatic-hand-over-before-capture.png`.

## B. Proposed Improvement

The failed picture refresh no longer holds the launch surface. When the launch reaches the **shell** step the
main window opens immediately; the launch surface keeps only its own **Close** button. The picture refresh is
still bounded and best effort, its line is still written to the launch feed, and its failure is still recorded in
the store — it simply cannot stand between a finished launch and the first screen.

The person no longer has to read and dismiss a notice before reaching the board. Wording, layout, the progress
line and the Close route are unchanged.

![AFTER — proposed QOL improvement](automatic-hand-over-after.png)

## C. Visual Comparison

![BEFORE and AFTER, side by side](automatic-hand-over-comparison.png)

1. The hand-over is automatic: the main window opens without a Continue click.
2. The picture-copy notice no longer holds the launch surface.
3. Close still ends the launch from the surface's own button bar.

## D. Expected User Benefits

- A launch that has already succeeded reaches the main window without another click.
- An unreachable picture share no longer looks like a launch that is stuck on "Opening the first screen".
- The picture failure remains visible in the launch feed and the log rather than disappearing.

## E. Implementation Impact

| Area | What changes |
| --- | --- |
| Hand-over | `App.xaml.cs` hands the `MainScreens` outcome to the shell without a hold |
| Launch surface | `Module_Startup/Views/SplashPage.xaml` loses the Continue button and the notice blocks |
| View model | `SplashViewModel` loses the hold state and the notice strings |
| Services | `IPictureCopyHold`, `PictureCopyHold` and `PictureCopyHoldPolicy` are retired |
| Resources | `Startup_Launch.ContinueAction`, `.PictureCopiesNotRefreshed`, `.PictureCopiesNotRefreshedDetail` removed |
| Picture refresh | unchanged — still best effort, bounded and reported on the feed |
| Navigation | unchanged — the shell is still reachable only from `MainScreens` |
| Regression risk | a picture failure is now only reported on the feed and in the log |

## Traceability

| Workflow | Sheet | Node | Code | Requirement |
| --- | --- | --- | --- | --- |
| `startup-launch` | 3 of 3 | `v_app` → `u_shell` (`MainScreens`) | `App.xaml.cs` | FR-019, FR-022 |
| `startup-launch` | 3 of 3 | `s_pics` → `s_feed` | `MTM_Waitlist.Startup/Services/PictureCacheStep.cs` | FR-026 |
| `startup-launch` | 1 of 3 | `u_splash` | `Module_Startup/Views/SplashPage.xaml` | FR-002, FR-004 |

## Approval

Design rendered from the mockups in `mockups/` and approved on 2026-12-05 by John Koll. The approval hash covers
the mockup sources and shared design assets; any change to them invalidates the approval and requires
re-approval.
