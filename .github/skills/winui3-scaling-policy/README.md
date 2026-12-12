# winui3-scaling-policy

Install this folder at:

```text
.github/skills/winui3-scaling-policy/
```

Contents:

- `SKILL.md` — skill entry point and workflow.
- `references/rules.md` — full policy reference.
- `scripts/dpi-report.ps1` — Windows display-scale snapshot and manual test checklist.

Run the display report from the repository root:

```powershell
pwsh -NoProfile -File .github\skills\winui3-scaling-policy\scripts\dpi-report.ps1
```

Optional JSON report:

```powershell
pwsh -NoProfile -File .github\skills\winui3-scaling-policy\scripts\dpi-report.ps1 `
    -Format Json `
    -OutputPath .\artifacts\dpi-report.json
```

The report uses Windows monitor enumeration and `GetScaleFactorForMonitor`. It reports configured monitor scale factors; it does not launch the app or prove that the app is DPI-correct. Complete the manual checklist against the running application.

If PowerShell blocks the downloaded helper after extraction, inspect it and, where permitted by local policy, run:

```powershell
Unblock-File -LiteralPath ".github\skills\winui3-scaling-policy\scripts\dpi-report.ps1"
```

Do not weaken a machine-wide execution policy to run the script. Follow your organization's signing policy when script signing is enforced.
