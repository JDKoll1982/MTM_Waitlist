# Source environment inventory

Live inspection of the **source workstation** on **2026-12-13**, captured by the
`workstation-environment-replication` skill. Every version below was observed on the machine during this run;
nothing is inferred from the supplied baseline.

Evidence files: `Reports/Source/inventory.json`, `Reports/Source/inventory.md`,
`Reports/Source/winget-export.json`, and `Logs/SOURCE-INVENTORY-LOG.md`.

> **Important framing.** The supplied baseline
> (`References/guides-workstation-dev-environment-inventory.md`, dated 2026-12-13) describes a *different*
> workstation — `MTMFG-161`, user `jkoll`, Lenovo 12YH0028US, 32 GB, Windows 11 Business 26200 — and labels
> that machine "source". This run's live source is `JOHNSPC`, user `johnk`, so the baseline is treated as a
> **reference for the destination side and a component wish-list**, never as this machine's facts. §13 lists
> every material difference.

## 1. Machine identity

| Item | Value | Evidence |
| --- | --- | --- |
| Computer name | `JOHNSPC` | `$env:COMPUTERNAME` |
| User / profile | `johnk` / `C:\Users\johnk` | `$env:USERPROFILE` |
| OS | Microsoft Windows 11 Home, `10.0.26300`, 64-bit | `Win32_OperatingSystem` |
| Hardware | MSI `MS-7E06`; Intel Core i9-14900K; 32 logical processors; 68,399,423,488 bytes RAM (64 GB) | `Win32_ComputerSystem`, `Win32_Processor` |
| Storage | `C:` 204.3 GB used / 726 GB free; `D:` 750.8 GB used / 1112.3 GB free | `Get-PSDrive` |
| Shell | PowerShell 7.7.1 (`pwsh`) plus Windows PowerShell 5.1 | `$PSVersionTable` |

## 2. Operating-system features

| Item | State | Evidence |
| --- | --- | --- |
| Developer Mode | **Not enabled** (`HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock` has no `AllowDevelopmentWithoutDevLicense`) | Registry read |
| Long paths | **Disabled** (`LongPathsEnabled = 0`) | Registry read |
| WSL | Installed; default distribution `docker-desktop`, WSL version 2, Running | `wsl --status`, `wsl --list --verbose` |
| Docker | Docker Desktop, engine `29.10.1` (build `c48360f`); package version `4.102.0` | `docker --version`, uninstall registry |
| Java (Windows) | **Not installed** — `java` not on PATH, `JAVA_HOME` empty, no `Program Files\Java` or Adoptium directory | Command probes |
| Windows Terminal | `1.25.3131.0` (Store package) | `Get-AppxPackage Microsoft.WindowsTerminal` |
| Visual Studio | **No instance installed**; only "Microsoft Visual Studio Installer" 4.11.24.2075 is present | `vswhere -all -products *` |
| Windows SDK / Windows Kits | **Not installed** — no `C:\Program Files (x86)\Windows Kits\10\bin` | Directory probe |

## 3. Core toolchain

| Component | Version | Location / install method | Evidence |
| --- | --- | --- | --- |
| .NET SDK | `10.0.405` (only SDK) | `C:\Program Files\dotnet\sdk` | `dotnet --list-sdks` |
| .NET workloads | none installed | — | `dotnet workload list` |
| .NET global tools | `dotnet-coverage 18.12.0`, `dotnet-sonarscanner 12.1.0`, `microsoft.aitools.binlogmcp 3.0.5`, `xamlmcp.server 1.0.0-preview.3` | `%USERPROFILE%\.dotnet\tools` | `dotnet tool list --global` |
| Git | `2.56.0.windows.2` | `C:\Program Files\Git` | `git --version` |
| Git identity | `John Koll <jkoll@mantoolmfg.com>` | global config | `git config --global` |
| GitHub CLI | `2.102.0` | `C:\Program Files\GitHub CLI` | `gh --version` |
| Node.js | `v24.22.0` | `C:\Program Files\nodejs` (system install, **not** NVM) | `node -v` |
| npm | `11.19.1` | with Node | `npm -v` |
| npm globals | `@github/copilot@1.0.98` | `%APPDATA%\npm` | `npm ls -g --depth=0` |
| NVM for Windows | **Not installed** | — | `nvm` not found |
| Python | `3.13.15` | `C:\Users\johnk\AppData\Local\Programs\Python\Python313\python.exe` (python.org installer, not the Python Install Manager) | `python -c` |
| PyMuPDF | import succeeds | site-packages | `python -c "import pymupdf"` |
| uv | `0.13.1` | winget package directory under `AppData\Local\Microsoft\WinGet\Packages\astral-sh.uv_...` | `uv --version` |
| uv tools | `serena-agent 2.1.0`, `specify-cli 1.4.3` | `%USERPROFILE%\.local\bin` | `uv tool list` |
| Spec Kit CLI | `specify 1.4.3` | `%USERPROFILE%\.local\bin` | `specify --version` |
| ripgrep | `15.2.0` | winget package directory | `rg --version` |
| Pandoc | **Not installed** | — | `pandoc` not found |
| Typst | **Not installed** | — | `typst` not found |
| Mermaid CLI (`mmdc`) | **Not installed** | — | `mmdc` not found |
| CSharpier | **Not installed** (and this repository has no `.config/dotnet-tools.json`) | — | `csharpier` not found; manifest absent |
| Trivy | present (winget package directory on PATH) | — | PATH inspection |
| LM Studio | `0.4.28+2` | uninstall registry | `InstalledSoftware` |
| Zed | `1.32.0` | uninstall registry | `InstalledSoftware` |
| CUDA toolkit | `12.9` (NVIDIA) | PATH | PATH inspection |
| SqlCmd | `C:\Program Files\SqlCmd` | PATH | PATH inspection |

### Duplicate installs worth knowing about

- **PowerShell 7 exists twice**: the Store/MSIX build that `pwsh` resolves to reports `7.7.1`, while the
  uninstall registry lists an MSI `PowerShell 7.6.10.0-x64`. Only one is on PATH.
- **Copilot CLI exists twice**: `@github/copilot@1.0.98` in the npm global prefix and the VS Code shim that
  `copilot` actually resolves to, reporting `1.0.117`.
- **MySQL server exists twice** (`26.10` and `8.4`) — see §10.

## 4. Editors and extensions

- Visual Studio Code `1.150.0`, x64, user install. 21 extensions:

```text
alfredoperez.speckit-companion@0.42.0        ms-python.python@2026.14.0
cweijan.dbclient-jdbc@1.4.6                  ms-python.vscode-pylance@2026.4.1
cweijan.vscode-mysql-client2@9.0.3           ms-python.vscode-python-envs@1.46.0
gruntfuggly.todo-tree@0.0.226                ms-vscode.powershell@2026.1.2
mechatroner.rainbow-csv@3.24.1               mtm-local.csharp-xaml-graph@0.8.2
ms-dotnettools.csdevkit@11.15.36             sonarsource.sonarlint-vscode@6.5.0
ms-dotnettools.csharp@11.10.7                stephanvs.dot@0.0.1
ms-dotnettools.msbuild-binlog-analyzer@2.0.0 tomoki1207.pdf@1.2.2
ms-dotnettools.vscode-dotnet-runtime@3.2.0   vizards.deepseek-v4-for-copilot@0.9.6
ms-python.debugpy@2026.6.0                   wakatime.vscode-wakatime@30.2.1
                                             zovo.zovo-graphviz-preview@0.2.8
```

- `mtm-local.csharp-xaml-graph@0.8.2` is a **locally built VSIX**, not on any gallery.
- `vizards.deepseek-v4-for-copilot@0.9.6` supplies every model the repository's subagent policy requires and
  needs a DeepSeek API key entered in the extension (VS Code secret storage — it does not travel).
- User configuration files present: `settings.json`, `mcp.json`. `keybindings.json` is **absent**.

## 5. Agent configuration

| Item | Value |
| --- | --- |
| Copilot CLI | resolves to `1.0.117` (VS Code shim); npm copy `1.0.98` |
| Copilot plugins | `dotnet@dotnet-agent-skills 0.2.6`, `sonarqube@awesome-copilot 2.8.1`; built-in `computer-use 0.1.97` enabled, `browser-use` disabled |
| Copilot CLI MCP servers | user scope: `sonarqube (local)` |
| Workspace MCP servers | `.mcp.json` loads: `microsoft-learn`, `context7`, `winapp`, `serena`; built-in `github-mcp-server` is disabled on purpose |
| Serena | `serena-agent 2.1.0` via `uvx`; config at `%USERPROFILE%\.serena\serena_config.yml` |
| Repository hooks | `.github/hooks/subagent-model-guard.json`, `csharp-xaml-graph-ai.json`, `speckit.json` — all invoke `python` through the `powershell` hook form |

## 6. Database

| Item | Live state | Repository requirement | Verdict |
| --- | --- | --- | --- |
| MySQL server | `MySQLServer` service runs **MySQL Server 26.10** (`C:\Program Files\MySQL\MySQL Server 26.10`) and a **MySQL Server 8.4** install also exists | Server **8.0** only | **Deviation.** This source does not carry a third 8.0 instance; the destination must not copy the 26.10/8.4 arrangement |
| MySQL client on PATH | `mysql.exe` from `MySQL Server 8.4\bin`, version **8.4.9** | — | Conflict with the 8.0 rule if the client is used against the operational stores |
| MySQL Workbench | `26.10.0.0` | Workbench 8.0 is the documented client | Deviation |
| Connector/Shell/Router | not separately detected in the uninstall registry beyond the server entries | — | Not verified |

## 7. SonarQube and static analysis

| Item | Live state |
| --- | --- |
| Server | **UP**, `http://localhost:9000`, version **26.12.0.136340** (`/api/system/status`) |
| Hosting | Docker Desktop 29.10.1 with WSL2 (`docker-desktop` distribution) |
| `dotnet-sonarscanner` | `12.1.0` (global tool) |
| `dotnet-coverage` | `18.12.0` (global tool) |
| Java runtime | **absent** — the scanner's JRE prerequisite is unmet on this source |
| Sonar CLI helper | `%LOCALAPPDATA%\sonarqube-cli\bin` on PATH |
| SonarLint | `sonarsource.sonarlint-vscode@6.5.0` installed |
| Repository scanner entry point | `Invoke-SonarScan.ps1` at the repository root; reads `Documents\SonarQube\MTM_Waitlist.token` or `SONAR_TOKEN`; rejects `sqb_` badge tokens |

## 8. Repository tooling on this source

| Item | State |
| --- | --- |
| Target framework | `net10.0-windows10.0.19041.0` — satisfied by SDK 10.0.405 |
| Windows App SDK | `Microsoft.WindowsAppSDK` 2.7.0 via NuGet (no Visual Studio or Windows SDK needed to restore) |
| Build/test loop | `dotnet build MTM_Waitlist.sln`, `dotnet test MTM_Waitlist.Tests\MTM_Waitlist.Tests.csproj` |
| VS Code workspace | `.vscode/tasks.json` (21 tasks), `launch.json`, `settings.json`, `extensions.json` (7 recommendations) |
| MCP | `.mcp.json` (4 servers + `prerequisites` block) |
| Hooks | 3, all `python`-hosted |
| Skills | 90+ under `.github/skills/` |
| Tool manifest | **none** — `.config/dotnet-tools.json` does not exist |

## 9. Component classification

| Class | Components |
| --- | --- |
| **Required to build and test this repository** | .NET SDK 10, Git, PowerShell 7, Python 3 (hooks), Node/npx (MCP servers context7/winapp) |
| **Required to run the Sonar path** | Java 17+ (missing here), `dotnet-sonarscanner`, `dotnet-coverage`, a reachable SonarQube server |
| **Required to run the agent workflow** | VS Code + Copilot, DeepSeek extension + API key, `uv`/`uvx` (Serena), Spec Kit CLI, the two agent plugins |
| **Repository-conditional** | MySQL Server 8.0 (the app's operational stores), MySQL Workbench, Docker + WSL (hosts SonarQube) |
| **Installed but optional for this repository** | Windows Terminal, ripgrep/todo-tree, Trivy, LM Studio, Zed, CUDA 12.9, SqlCmd, Wakatime, the two MySQL VS Code clients, Graphviz preview |
| **Machine-specific / do not replicate** | NVIDIA CUDA PATH entries, LM Studio models, Wakatime account binding, the duplicate PowerShell install, the duplicate MySQL servers |

## 10. Gaps and risks on the source

1. **No Java runtime**, so `Invoke-SonarScan.ps1` cannot complete here despite both scanner tools being installed.
2. **MySQL is 26.10/8.4, not 8.0.** The application's documented operational store engine is 8.0; anything
   written against these servers on this machine is outside that baseline.
3. **No Windows SDK or Visual Studio.** The build works because WindowsAppSDK ships its build tooling in
   NuGet; a tool that expects `vswhere` or the Windows Kits will not find them.
4. **Long paths are disabled**, and repository paths under `docs/` plus deep `bin/obj` trees can approach the
   limit; a restore or build failure with a path-length error is this setting, not the code.
5. **Copilot CLI and PowerShell each exist twice**; which binary wins depends on PATH order.

## 11. Evidence index

| Artifact | Contents |
| --- | --- |
| `Reports/Source/inventory.json` | Full capture: OS, hardware, PATH, safe environment variables, 195 installed products, 21 extensions, 31 command probes |
| `Reports/Source/inventory.md` | Human-readable rendering of the same capture |
| `Reports/Source/winget-export.json` | winget's own package export for this machine |
| `Logs/SOURCE-INVENTORY-LOG.md` | Every inspection step, command and result file |

## 12. Manual items that cannot be copied

See `SECRET-RECONFIGURATION.md`. Summary: GitHub sign-in, the DeepSeek API key, SonarQube tokens, MySQL
credentials, the Wakatime account binding, and any plant-network credentials are all recreated by hand.
