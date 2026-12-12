# winui3-ui-automation

Improved skill instructions and portable procedure guidance for inspecting and safely driving the MTM_Waitlist WinUI 3 desktop app through Windows UI Automation.

## Install

Copy this folder into the repository at:

```text
.github/skills/winui3-ui-automation/
```

The package contains:

```text
winui3-ui-automation/
├── SKILL.md
├── README.md
└── references/
    └── procedure-guidance.md
```

## Preserve existing project-owned files

This package intentionally does **not** include or overwrite the following repository assets because their actual contents were not supplied with the skill request:

- `.github/instructions/winui3-ui-automation.instructions.md`
- `.github/instructions/records/ui-automation-verification.md`
- `references/procedure.md`
- `scripts/ui-automation/` and its runnable helpers
- `docs/scripts/scripts-automation-ui-automation.md`

Keep these files. The revised `SKILL.md` tells the agent to read and reconcile them with `references/procedure-guidance.md`. In particular, retain the MTM-specific anchors, helper commands, known roadblocks, and historical verification records in the existing project files. Do not replace those details with generic examples.

## Important scope note

The supplied content described the project-specific companion files but did not include them. This package improves the skill and adds a portable procedure layer; it does not claim to have audited, repaired, or validated the missing helper scripts or historical records.

## UI Automation and visual testing

UI Automation validates the accessible UI surface and supported control patterns. It is not a screenshot or pixel-comparison system. Use an approved screenshot/manual workflow for visual appearance claims and report that verification separately.
