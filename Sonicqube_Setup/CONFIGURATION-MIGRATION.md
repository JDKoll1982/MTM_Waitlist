# Configuration migration

Eight configuration files were exported from the source (`JOHNSPC`) on 2026-12-13 into `Configuration/`, each
with a row in `Configuration/configuration-map.csv`. All rows default to `Approved = false` and
`Action = ReviewAndMerge`; nothing is auto-applicable until the destination owner reviews it.

## Safety properties of the export

- Structured files are parsed and re-serialised, so Windows backslashes stay valid.
- Property names that look like credentials are replaced with `<REDACTED>`; recognizable token formats and URL
  userinfo are replaced with `<REDACTED_TOKEN>`; `Bearer …` values are masked.
- Source-profile paths become `__USERPROFILE__`, `__APPDATA__`, `__LOCALAPPDATA__` placeholders. The apply script
  resolves them from the destination's own environment and refuses to write a file that still contains one.
- One unparsable file can no longer abort the export; it becomes an `ExcludeUnsanitized` row instead.
- Nothing here is a byte-for-byte backup. It is a reviewed starting point.

## The exported files

| # | Template | Destination path | What it carries | Before approving |
| --- | --- | --- | --- | --- |
| 1 | `VSCode/settings.json.template` | `%APPDATA%\Code\User\settings.json` | Editor, Copilot chat and subagent-model settings, Markdown preview paths | Replace any source-specific tool path; merge rather than overwrite if the destination already has settings |
| 2 | `VSCode/mcp.json.template` | `%APPDATA%\Code\User\mcp.json` | User-scope MCP registration with the `${input:CONTEXT7_API_KEY}` prompt definition | Note the repository `.mcp.json` also declares context7; the workspace one wins inside the repo |
| 3 | `Copilot/settings.json.template` | `%USERPROFILE%\.copilot\settings.json` | Subagent model map and plugin enablement | Confirm the model ids resolve on the destination (needs the DeepSeek key) |
| 4 | `Copilot/config.json.template` | `%USERPROFILE%\.copilot\config.json` | First-launch metadata and installed-plugin list | Plugin versions are source-specific; regenerate rather than copy if they differ |
| 5 | `Copilot/mcp-config.json.template` | `%USERPROFILE%\.copilot\mcp-config.json` | User-scope MCP servers | On the source this holds `sonarqube (local)`; confirm the host/port on the destination |
| 6 | `Serena/serena_config.yml.template` | `%USERPROFILE%\.serena\serena_config.yml` | Serena agent configuration (2 values redacted) | Re-enter the redacted values or keep Serena's defaults |
| 7 | `Git/.gitconfig.template` | `%USERPROFILE%\.gitconfig` | Git identity and core settings | Identity is the owner's; confirm it is wanted on the destination |
| 8 | `WindowsTerminal/settings.json.template` | `%LOCALAPPDATA%\Microsoft\Windows Terminal\settings.json` | Terminal profiles and appearance | Paths are placeholder-based; profiles may not exist on the destination |

Not exported, by design: `keybindings.json` (absent on the source), the PowerShell profile (executable content),
and everything listed in `SECRET-RECONFIGURATION.md` §8.

## Placeholder map

| Placeholder | Resolved from | Example use |
| --- | --- | --- |
| `__USERPROFILE__` | `%USERPROFILE%` | home-relative tool paths |
| `__APPDATA__` | `%APPDATA%` | VS Code user folder |
| `__LOCALAPPDATA__` | `%LOCALAPPDATA%` | Windows Terminal package state |
| `__PROGRAMFILES__` | `%ProgramFiles%` | installed tool locations |

The exported Windows Terminal template is the one to check if placeholders look wrong: it should contain
`__LOCALAPPDATA__` and `__APPDATA__`, not a literal `C:\Users\…`.

## Procedure on the destination

1. Copy `Configuration/` into the package location on the destination (`Configuration/` stays beside `Scripts/`).
2. Review each template; note in the map any row you will not use.
3. For a row you accept, set `Approved = true` and `Action = ReplaceWithBackup` (existing target is backed up) or
   `CopyWithBackup`. Rows left as `ReviewAndMerge` are reported as manual and are never written.
4. Dry run, then apply:

```powershell
pwsh -NoProfile -File .\Scripts\Apply-PortableConfiguration.ps1 -ConfigurationRoot .\Configuration -MapPath .\Configuration\configuration-map.csv
pwsh -NoProfile -File .\Scripts\Apply-PortableConfiguration.ps1 -ConfigurationRoot .\Configuration -MapPath .\Configuration\configuration-map.csv -Apply
```

5. After applying, restart VS Code and any running Copilot session so the new settings load.

## Manual follow-up that no export can cover

- Re-enter the redacted Serena values if they were credentials.
- Sign in again to GitHub, DeepSeek and Wakatime (`SECRET-RECONFIGURATION.md`).
- Recreate the SonarQube connection id in SonarLint — it is machine-local.
- Re-trust the repository folder in the agent host so `.mcp.json` loads.
