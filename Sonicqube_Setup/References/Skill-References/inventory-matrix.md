# Live workstation inventory matrix

Use this as a checklist, not as permission to dump all system state. Never collect secret values.

| Area | Read-only evidence to collect | Notes |
|---|---|---|
| Windows | `Get-ComputerInfo`, `Win32_OperatingSystem`, build, edition, architecture | Record source computer and current user profile only where relevant. |
| Hardware | `Win32_ComputerSystem`, `Win32_Processor`, `Win32_BIOS`, physical disks, memory | Avoid collecting serial numbers unless materially required. |
| Windows features | `Get-WindowsOptionalFeature`, Developer Mode/long paths registry reads | Elevation may be needed; if unavailable, mark not checked. Never change values. |
| PowerShell | `pwsh --version`, `$PSVersionTable`, profile paths | Do not export command history. |
| PATH/environment | Machine and user PATH; safe allowlist such as DOTNET_ROOT, JAVA_HOME, NVM_HOME, NVM_SYMLINK, UV_* | Inventory variable names and redact values matching credential patterns. |
| Installed software | Uninstall registry keys (64-bit, 32-bit, current user), winget list | Capture product name/version/publisher/location; do not dump uninstall commands or product keys. |
| .NET | `dotnet --info`, `--list-sdks`, `--list-runtimes`, workload list, global tools, repo tool manifest | Record SDKs separately from target frameworks. |
| Visual Studio | `vswhere`, instance edition/version, workloads/components | Do not infer workloads from VS edition alone. |
| Node/npm | node/npm/nvm versions, `npm ls -g --depth=0` | Record actual command resolution and duplicate binaries. |
| Python | `python -c` executable/version, `pip list --format=json`, `uv python list`, uv tools | Confirm `python` alias resolves; don't assume `python3` does. |
| Database | MySQL server/client/workbench/shell/router/ODBC versions; LocalDB | Never dump database credentials or appsettings connection strings. |
| VS Code | `code --version`, profiles, `--list-extensions --show-versions`, safe user settings/MCP | Capture local VSIX files separately; omit globalStorage and secret storage. |
| Copilot/agents | CLI version, plugin IDs/versions, models/subagents, MCP config, hooks | Never read session DB or authentication stores. |
| Repository | solution/project TFMs, tool manifest, tasks/launch, hooks, `.mcp.json`, skills/instructions/scripts | Repository files outside `Sonicqube_Setup/` are read-only. |
| SonarQube | Source/destination distinction, server URL/project key, scanner tools | Destination already has WSL/Docker SonarQube; preserve it. |

## Evidence grading

- **Verified live:** directly observed from a live command, registry/config file, or actual binary metadata.
- **Baseline only:** present in the attached inventory but not rechecked.
- **Inferred:** derived from a dependency or configuration reference; label as inference.
- **Unknown/not checked:** access, elevation, tool absence, or ambiguity prevented verification.

Do not promote a baseline or inference to a verified-live fact.
