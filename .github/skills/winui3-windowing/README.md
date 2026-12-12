# winui3-windowing

A reusable GitHub Copilot / coding-agent skill for engineering WinUI 3 desktop window behavior.

## Install

Copy this directory into the repository:

```text
.github/skills/winui3-windowing/
├── SKILL.md
├── README.md
└── references/
    └── windowing-rules.md
```

If this package is extracted at the repository root, it creates the intended `.github/skills/winui3-windowing/` structure.

## Use

Invoke `winui3-windowing` when implementing or reviewing:

- Initial window size and position.
- Minimum/maximum window dimensions.
- Snap and narrow-window behavior.
- Fullscreen and compact-overlay presenters.
- Per-window placement persistence.
- Multi-window lifecycle and tracking.
- Per-monitor DPI coordinate conversions.
- Standard, lightly customized, or fully custom title bars.

The skill requires the agent to inspect the project's actual Windows App SDK and target OS before choosing APIs. Read `references/windowing-rules.md` for detailed rules and examples.

## Key corrections encoded in this version

- Windows App SDK 1.7 added `OverlappedPresenter` preferred minimum/maximum dimensions; `WM_GETMINMAXINFO` is now an older-SDK fallback.
- The 500 epx minimum is not treated as a universal Windows Snap requirement.
- XAML epx and AppWindow/Win32 screen-coordinate units are explicitly distinguished.
- Custom title bars are selected by product need, not by whether a window is modal or focused.
- Stable placement persistence is kept separate from experimental SDK placement APIs.

## Verification note

This is an instruction/reference package, not a compiled component. Validate code examples against the target app's referenced Windows App SDK and perform runtime tests on Windows. Experimental API availability changes over time.

Last researched/reviewed: 2026-12-11.
