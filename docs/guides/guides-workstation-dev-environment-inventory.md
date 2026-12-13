# Workstation development environment — inventory and replication guide

Purpose: record exactly what the MTM_Waitlist development workstation (`MTMFG-161`, Windows 11, user
`jkoll`) has installed and configured, so an AI agent on a second machine can build the same environment
from this document alone. Every version, path and setting below was read from the live machine on
**2026-12-13**; nothing here is remembered or assumed.

Audience: the owner, and the agent working on the destination machine. Where a value must be typed by a
person (a secret, a sign-in), the step says so instead of printing a value.

## 1. How to use this document

Two machines are in play:

| Machine | Known as | Difference that matters |
| --- | --- | --- |
| Source (this document) | `MTMFG-161`, work network, user `jkoll` | No Docker, no WSL, no Java, no SonarQube server, no Sonar analysis tools |
| Destination | Home PC, user `johnk` | Docker Desktop installed and a local SonarQube running inside WSL |

The destination already covers the Sonar half. Everything in §3–§9 is what it is missing; §10 states how
the Sonar pieces join the workflow that already exists in this repository. §11 lists what can never be
copied and must be redone by hand. §12 is the verification pass, and §13 is a ready-to-paste instruction
block for the destination agent.

## 2. Machine baseline (source)

| Item | Value |
| --- | --- |
| OS | Windows 11 Business, build `10.0.26200` (25H2), x64 |
| Hardware | Lenovo `12YH0028US`, 32 GB RAM |
| Shell | PowerShell 7.7.1 (`pwsh`) alongside Windows PowerShell 5.1 |
| Developer Mode | `AllowDevelopmentWithoutDevLicense` not set; `AllowAllTrustedApps = 1` |
| Long paths | `LongPathsEnabled` not set |
| WSL | **Not installed** (`wsl --status` reports the subsystem absent) |
| Docker | **Not installed** |
| Java | **Not installed** |
| Elevation | Needed only for `Get-WindowsOptionalFeature` and other admin queries; the normal build/test/run loop runs unelevated |

Repository clones live under `C:\Users\jkoll\source\repos\` (`MTM_Waitlist`, `MTM_Receiving_Application`,
`MTM_WIP_Application_WinForms`, `MTM_Loader_WinUI3`, `MTM_Application_Loader_WinForms`, `csharp-xaml-graph`,
`mtm-waitlist-suggest`). `MTM_Waitlist` is the repository this
guide was written from.

## 3. Operating-system level prerequisites

Install order matters on a clean machine: the .NET SDK first, then Visual Studio (it adopts the SDK), then
the rest.

| Component | Version here | How it was installed | Command |
| --- | --- | --- | --- |
| .NET SDK | `11.0.100` (default), plus `10.0.405` and `10.0.303` side by side | Visual Studio installer and winget | `winget install Microsoft.DotNet.SDK.10` and `winget install Microsoft.DotNet.SDK.11` |
| Visual Studio Community 2026 | `18.12.0` (`18.12.12405.243`) | winget | `winget install Microsoft.VisualStudio.Community --override "--quiet --wait"` then add workloads (below) |
| Windows App Development CLI | `0.8.0.0` | winget | `winget install Microsoft.WinAppCli` |
| Windows App Certification Kit | `10.1.28000.2270` | Visual Studio workload | comes with the Windows application development workload |
| SQL Server LocalDB 2025 | `17.0.4025.3` | Visual Studio workload | `SqlLocalDB` component |
| Git | `2.55.0.2` | winget | `winget install Git.Git` |
| GitHub CLI | `2.102.0` | winget | `winget install GitHub.cli` |
| PowerShell 7 | `7.7.1` | winget | `winget install Microsoft.PowerShell` |
| Node.js (NVM for Windows) | `24.18.0` | NVM 1.2.2 at `C:\nvm4w` | `winget install CoreyButler.NVMforWindows`, then `nvm install 24.18.0` |
| Python | `3.14.7` | Python Install Manager (Store MSIX `26.5.240.0`) | `winget install Python.Python.3.14` or the Python Install Manager app |
| uv / uvx | `0.12.3` | standalone installer into `C:\ProgramData\uv` | `winget install astral-sh.uv` |
| Pandoc | `3.12` | winget | `winget install JohnMacFarlane.Pandoc` |
| Typst | `0.15.1` | winget | `winget install Typst.Typst` |
| MySQL Server 8.0 + Workbench 8.0 | Server `8.0.46`, Workbench `26.10.0`, Shell `8.0.46`, Router `8.0.46`, Connector/ODBC `8.0.46` | MySQL Installer 1.6.16 (`Oracle.MySQL`) | MySQL Installer → Developer Default, pick **Server 8.0** (not 8.4 — see §10) |
| Windows Terminal | `1.25.3131.0` | winget | `winget install Microsoft.WindowsTerminal` |
| Visual Studio Code | `1.150.0` (x64, both MSIX and winget entries present) | winget | `winget install Microsoft.VisualStudioCode` |

`.NET` workloads installed (`dotnet workload list`): `android 37.2.29`, `ios 27.2.11039`,
`maccatalyst 27.2.11039`, `maui-windows 11.0.0`. All four come from Visual Studio, none is needed to build
`MTM_Waitlist`, which targets `net10.0-windows10.0.19041.0` and needs the **Windows application development**
and **.NET desktop development** workloads only.

`dotnet --version` answers `11.0.100` while the solution targets .NET 10. That is deliberate and works: an
SDK 11 host builds a net10.0 project. There is **no `global.json`** in the repository, and adding one is not
part of this setup.

## 4. PATH layout (source)

Machine PATH entries added by these installs:

```text
C:\Program Files\dotnet\
C:\Program Files (x86)\dotnet\
C:\Program Files\Microsoft VS Code\bin
C:\Program Files\Microsoft VS Code\bin\copilot-shim
C:\Program Files\GitHub CLI\
C:\ProgramData\uv
C:\ProgramData\uv\tools
C:\nvm4w\nodejs
C:\Users\johnadmin\AppData\Local\nvm
C:\Program Files\Microsoft SQL Server\170\Tools\Binn\
C:\Program Files\Microsoft SQL Server\Client SDK\ODBC\170\Tools\Binn\
C:\Program Files (x86)\Windows Kits\10\Windows Performance Toolkit\
```

User PATH entries added by these installs:

```text
C:\Users\jkoll\.local\bin
C:\Users\jkoll\AppData\Local\Microsoft\WindowsApps
C:\Users\jkoll\AppData\Local\Programs\Git\cmd
C:\Users\jkoll\AppData\Roaming\npm
C:\Users\jkoll\AppData\Local\Microsoft\WinGet\Packages\OpenJS.NodeJS.LTS_...\node-v24.18.0-win-x64
C:\Users\jkoll\.dotnet\tools
C:\Users\jkoll\AppData\Local\Python\bin
C:\Users\jkoll\AppData\Local\Pandoc\
C:\Users\jkoll\AppData\Local\Microsoft\WinGet\Links
```

Two notes for the destination machine:

- `C:\Users\johnadmin\AppData\Local\nvm` is a leftover from a previous profile on the source machine and
  does nothing. Do **not** recreate it.
- The user PATH also carries the winget LTS Node package while `node` resolves to `C:\nvm4w\nodejs\node.exe`.
  That duplication is harmless here but should not be copied deliberately; NVM alone is enough.

**MySQL is not on PATH.** `mysql.exe` lives under `C:\Program Files\MySQL\MySQL Server 8.0\bin`; add that
folder to PATH on the destination if command-line access is wanted (this machine has not, and every
database operation here goes through MySQL Workbench or a connection string).

## 5. Global command-line packages

```powershell
# npm (global)
@github/copilot@1.0.98          # Copilot CLI; the copilot-shim on PATH reports 1.0.104-3
@mermaid-js/mermaid-cli@12.0.0  # mmdc, used by markdown-preview-enhanced

# uv tools
specify-cli 1.4.1               # the `specify` command (Spec Kit)

# .NET global tools
csharpier 1.3.0
dotnet-dump 10.0.750501
xamlmcp.server 1.0.0-preview.2  # installed but intentionally unregistered, see the repo MCP notes

# repository-local tool manifest (dotnet-tools.json)
csharpier 1.3.0
```

Install with:

```powershell
npm install -g @github/copilot @mermaid-js/mermaid-cli
uv tool install specify-cli
dotnet tool install --global csharpier
dotnet tool install --global dotnet-dump
```

`xamlmcp.server` is optional: the repository deliberately does not register it, because the WinUI
in-process agent it attaches to is not present. Install it only together with that agent.

## 6. Python environment

Python is managed by the **Python Install Manager** (winget `PythonSoftwareFoundation.PythonManager`), not
by a per-repo virtual environment:

| Item | Value |
| --- | --- |
| `python` / `python3` / `py` | Windows App Execution Aliases in `%LOCALAPPDATA%\Microsoft\WindowsApps` |
| Real interpreter | `C:\Users\jkoll\AppData\Local\Python\pythoncore-3.14-64\python.exe`, reported as `3.14.7` |
| `uv python list` also sees | `C:\Users\jkoll\AppData\Local\Python\bin\python3.exe` |
| Installed packages used by repository tooling | `pymupdf 2.1`, `pillow 13.0.0`, `rich 15.0.0`, `typer 0.26.8`, `markdown-it-py`, `markdownify` |

`pymupdf` is required by `docs/diagrams/tools/render_sheets.py` and `verify_pdfs.py`. The repository's
PowerShell scripts and Copilot hooks all call `python` (never `python3`), so the alias resolving to a real
interpreter is the property to verify on the destination — see §12.

## 7. Visual Studio Code

Version `1.150.0`, x64, standard profile (only `builtin`), no custom snippets.

### 7.1 Extensions (23, with the versions installed here)

```text
alfredoperez.speckit-companion@0.42.0
dbaeumer.vscode-eslint@3.0.34
esbenp.prettier-vscode@12.4.0
github.vscode-github-actions@0.32.3
github.vscode-pull-request-github@0.186.0
jishii1204.markdown-live-editor@0.6.4
mechatroner.rainbow-csv@3.24.1
ms-dotnettools.csdevkit@11.12.10
ms-dotnettools.csharp@11.10.7
ms-dotnettools.vscode-dotnet-runtime@3.2.0
ms-python.debugpy@2026.6.0
ms-python.python@2026.14.0
ms-python.vscode-pylance@2026.4.1
ms-python.vscode-python-envs@1.46.0
ms-vscode.powershell@2025.4.0
mtm-local.csharp-xaml-graph@0.8.2
nromanov.dotnet-meteor@10.0.2
nromanov.dotrush@26.11.307
shd101wyy.markdown-preview-enhanced@0.8.42
stephanvs.dot@0.0.1
tintinweb.graphviz-interactive-preview@0.3.5
tomoki1207.pdf@1.2.2
vizards.deepseek-v4-for-copilot@0.9.6
```

Bulk install:

```powershell
code --install-extension alfredoperez.speckit-companion,dbaeumer.vscode-eslint,esbenp.prettier-vscode,github.vscode-github-actions,github.vscode-pull-request-github,jishii1204.markdown-live-editor,mechatroner.rainbow-csv,ms-dotnettools.csdevkit,ms-dotnettools.vscode-dotnet-runtime,ms-python.debugpy,ms-python.python,ms-python.vscode-pylance,ms-python.vscode-python-envs,ms-vscode.powershell,nromanov.dotnet-meteor,nromanov.dotrush,shd101wyy.markdown-preview-enhanced,stephanvs.dot,tintinweb.graphviz-interactive-preview,tomoki1207.pdf,vizards.deepseek-v4-for-copilot
```

Three extensions cannot be fetched from the gallery:

- `mtm-local.csharp-xaml-graph` is a locally built VSIX (0.8.2). Its headless CLI is referenced by absolute
  path in the repository instructions: `C:\Users\<profile>\.vscode\extensions\mtm-local.csharp-xaml-graph-0.8.2\out\query.js`.
  Install the same build on the destination, or the `csharpXamlGraph_*` tooling and that CLI path will not
  exist.
- `vizards.deepseek-v4-for-copilot` supplies every model the repository requires. It needs a DeepSeek API key
  entered in the extension (stored in VS Code secret storage, so it does **not** travel with settings) — see §11.
- `alfredoperez.speckit-companion` is the Spec Kit Companion canvas.

### 7.2 User settings — `%APPDATA%\Code\User\settings.json`

Reproduce verbatim; none of it is secret.

```json
{
  "git.autofetch": true,
  "chat.mcp.gallery.enabled": true,
  "githubPullRequests.createOnPublishBranch": "never",
  "markdown-preview-enhanced.enablePreviewZenMode": false,
  "markdown-preview-enhanced.pandocPath": "C:\\Users\\jkoll\\AppData\\Local\\Pandoc\\pandoc.exe",
  "markdown-preview-enhanced.pandocMarkdownFlavor": "markdown-raw_tex+tex_math_single_backslash",
  "markdown-preview-enhanced.latexEngine": "typst",
  "chat.agent.maxRequests": 500,
  "python.analysis.typeCheckingMode": "standard",
  "chat.viewSessions.orientation": "stacked",
  "speckit.aiProvider": "copilot",
  "speckit.permissionMode": "auto-approve",
  "subagents": {
    "agents": {
      "explore": { "model": "deepseek/deepseek-v4-flash" },
      "task": { "model": "deepseek/deepseek-v4-flash" },
      "general-purpose": { "model": "deepseek/deepseek-v4-pro" },
      "code-review": { "model": "deepseek/deepseek-v4-pro" },
      "research": { "model": "deepseek/deepseek-v4-pro" },
      "security-review": { "model": "deepseek/deepseek-v4-pro" }
    }
  },
  "github.copilot.chat.exploreAgent.model": "deepseek/deepseek-v4-flash",
  "github.copilot.chat.askAgent.model": "deepseek/deepseek-v4-flash",
  "github.copilot.chat.searchSubagent.model": "deepseek/deepseek-v4-flash",
  "github.copilot.chat.executionSubagent.model": "deepseek/deepseek-v4-pro",
  "github.copilot.chat.implementAgent.model": "DeepSeek V4 Pro (deepseek)",
  "chat": { "utilitySmallModel": "deepseek/deepseek-v4-flash" },
  "[json]": { "editor.defaultFormatter": "esbenp.prettier-vscode" },
  "chat.agentsWindowBanner.enabled": false,
  "task.allowAutomaticTasks": "on",
  "codenibbl.provider": "vscode-lm",
  "codenibbl.customBaseUrl": "https://api.deepseek.com",
  "codenibbl.modelId": "deepseek-v4-flash",
  "chat.editing.autoAcceptDelay": 5
}
```

Adjust `markdown-preview-enhanced.pandocPath` to the destination profile (`C:\Users\johnk\...`) — this is
one of two places where a hardcoded profile name appears; the other is the workspace file in §8.

### 7.3 VS Code user MCP file — `%APPDATA%\Code\User\mcp.json`

```json
{
  "servers": {
    "io.github.upstash/context7": {
      "type": "stdio",
      "command": "npx",
      "args": ["@upstash/context7-mcp@1.0.31"],
      "env": { "CONTEXT7_API_KEY": "${input:CONTEXT7_API_KEY}" },
      "gallery": "https://api.mcp.github.com",
      "version": "1.0.31"
    }
  },
  "inputs": [
    {
      "id": "CONTEXT7_API_KEY",
      "type": "promptString",
      "description": "API key for authentication",
      "password": true
    }
  ]
}
```

The key is prompted by VS Code and never written to disk in this file. Note the repository's own
`.mcp.json` launches context7 **without** a key, so the two registrations differ in that one respect; the
workspace one wins inside this repository.

## 8. Visual Studio Code workspace files (in the repository, already committed)

These are copied by cloning the repository, so no action is needed on the destination beyond a profile-name
check.

- `.vscode/extensions.json` — seven recommendations.
- `.vscode/settings.json` — C#/XAML graph settings, `python-envs.defaultEnvManager`, `files.associations`
  (`*.csv` → `tsv`), the `sonarlint.connectedMode.project` block (`connectionId: SonarQube-Server`,
  `projectKey: MTM_Waitlist`), and `chat.agentHost.githubMcpServer.enabled: false`, which turns the built-in
  GitHub MCP server off because `gh` is the approved path. It also contains
  `todo-tree.ripgrep.ripgrep: C:\Users\johnk\AppData\Local\Microsoft\WinGet\Links\rg.exe` — a **home-machine
  path**, already correct for the destination and wrong on this one. Leave it, or generalise it, but do not
  copy this machine's value over it.
- `.vscode/tasks.json` — 21 build, test, bisect and diagnostic tasks. The default build is
  `dotnet build MTM_Waitlist.sln -p:Configuration=Debug -p:Platform=x64 /m:1 /nodeReuse:false`.
- `.vscode/launch.json` — unpacks and launches
  `bin/x64/Debug/net10.0-windows10.0.19041.0/win-x64/MTM_Waitlist.exe`.

The workspace settings reference two extensions that are **not installed** on this machine:
`sonarlint.connectedMode` (SonarLint) and the todo-tree family. That is real drift, not a typo. On the
destination, SonarLint is worth adding because a live SonarQube exists there; the todo-tree extension is
optional.

## 9. GitHub Copilot: CLI, plugins, hooks and MCP servers

### 9.1 Copilot CLI

`@github/copilot` is installed globally. Two binaries answer: `C:\Program Files\Microsoft VS Code\bin\copilot-shim\copilot.exe`
(reports `1.0.104-3`, first on PATH) and the npm install (`1.0.98`). The shim is what runs.

User-scope configuration lives in `%USERPROFILE%\.copilot\`:

| File | Purpose |
| --- | --- |
| `config.json` | `firstLaunchAt` and the installed-plugin list (fourteen entries below) |
| `settings.json` | subagent model map, `utilitySmallModel`, and `enabledPlugins` |
| `mcp-config.json` | user-scope MCP servers |
| `session-store.db` (26 MB) | conversation history; machine state, not configuration |

`settings.json`:

```json
{
  "subagents": {
    "agents": {
      "explore": { "model": "deepseek/deepseek-v4-flash" },
      "task": { "model": "deepseek/deepseek-v4-flash" },
      "general-purpose": { "model": "deepseek/deepseek-v4-pro" },
      "code-review": { "model": "deepseek/deepseek-v4-pro" },
      "research": { "model": "deepseek/deepseek-v4-pro" },
      "security-review": { "model": "deepseek/deepseek-v4-pro" }
    }
  },
  "chat": { "utilitySmallModel": "deepseek/deepseek-v4-flash" },
  "enabledPlugins": {
    "dotnet@awesome-copilot": true,
    "winui@awesome-copilot": true,
    "csharp-dotnet-development@awesome-copilot": true,
    "dotnet-test@awesome-copilot": true,
    "testing-automation@awesome-copilot": true,
    "database-data-management@awesome-copilot": true,
    "speckit-companion@awesome-copilot": true,
    "dependabot-triage@awesome-copilot": true,
    "winappcli@awesome-copilot": true,
    "github-security@awesome-copilot": true,
    "project-documenter@awesome-copilot": true,
    "context-engineering@awesome-copilot": true,
    "diagram-viewer@awesome-copilot": true,
    "computer-use": true
  }
}
```

`config.json` records the same fourteen plugins with pinned versions: `dotnet 0.2.5`, `winui 0.8.0`,
`csharp-dotnet-development 1.2.0`, `dotnet-test 1.0.0`, `testing-automation 1.0.0`, `winappcli 0.8.0`,
`github-security 0.2.2`, `project-documenter 1.0.0`, `context-engineering 1.0.0`,
`database-data-management 1.0.1`, `diagram-viewer 1.0.3`, `speckit-companion 0.3.1`,
`dependabot-triage 1.1.0`, plus `computer-use` (built in). Thirteen come from the `awesome-copilot`
marketplace (`github/awesome-copilot`, ref `marketplace`).

### 9.2 Copilot CLI user-scope MCP servers — `%USERPROFILE%\.copilot\mcp-config.json`

```json
{
  "mcpServers": {
    "microsoft/playwright-mcp": {
      "tools": ["*"], "type": "stdio", "command": "npx", "args": ["@playwright/mcp@latest"]
    },
    "microsoftdocs/mcp": {
      "tools": ["*"], "type": "http", "url": "https://learn.microsoft.com/api/mcp"
    },
    "microsoft/markitdown": {
      "tools": ["*"], "type": "stdio", "command": "uvx", "args": ["markitdown-mcp@0.0.1a4"]
    }
  }
}
```

### 9.3 Repository-scope MCP servers — `.mcp.json` (committed)

`microsoft-learn` (HTTP, `https://learn.microsoft.com/api/mcp`), `context7`
(`npx -y @upstash/context7-mcp`), `winapp` (`cmd /c npx -y winapp-mcp`) and `serena`
(`uvx --from serena-agent serena start-mcp-server --context claude-code --project-from-cwd`). The same file
carries a `prerequisites` block describing the runtimes each needs. Node with `npx` covers context7 and
winapp; `uv`/`uvx` covers serena. Serena keeps per-project state in the untracked `.serena/` folder and
global config in `%USERPROFILE%\.serena\` (already present here: `serena_config.yml`, `memories`,
`language_servers`, `logs`, `prompt_templates`).

**Observed gap on this machine:** `copilot mcp list` reports only the three user-scope servers plus the
built-in `github-mcp-server`; the four repository servers do not appear, because the CLI has not been told
to trust this folder. VS Code loads them normally once the folder is trusted. If the destination CLI shows
the same short list, add a `trustedFolders` entry for the repository path in
`%USERPROFILE%\.copilot\config.json` and start a new session.

### 9.4 Repository hooks (committed, run by the agent host)

| Hook file | Events | Runtime |
| --- | --- | --- |
| `.github/hooks/subagent-model-guard.json` | `sessionStart`, `userPromptSubmitted`, `subagentStart`, `preToolUse` (matcher `task|Task|Agent|runSubagent|run_subagent`) | `python .github/hooks/subagent-model-guard.py` |
| `.github/hooks/csharp-xaml-graph-ai.json` | `sessionStart`, `userPromptSubmitted` | `python .github/hooks/csharp-xaml-graph-ai.py` |
| `.github/hooks/speckit.json` | `userPromptSubmitted`, `agentStop` | `python .specify/events.py` |

All three use the `powershell` form on Windows, which calls `python` directly. Consequence: **`python` must be
a working interpreter on PATH** or every hook fails silently at 10-second timeout. That single fact is the
most common reason a hook looks dead on a new machine.

## 10. SonarQube: what this machine lacks and what the destination already has

This is the one area where the two machines differ by design.

| Item | Source machine | Destination machine |
| --- | --- | --- |
| SonarQube server | none; nothing listening on port 9000 | running in WSL |
| Docker Desktop | not installed | installed |
| Java runtime | not installed (the SonarScanner for .NET requires JDK 17+) | provided by the SonarQube environment |
| `dotnet-sonarscanner` global tool | **not installed** | needed |
| `dotnet-coverage` global tool | **not installed** | needed |
| Analysis token file | absent (`Documents\SonarQube\MTM_Waitlist.token`) | must be created |
| DPAPI credential store | absent (`%LOCALAPPDATA%\SonarQube\Secrets\`) | created by the skill's helper script |

Because of this, the repository's sonar half has never run on the source machine. The plumbing that expects a
server on the destination is already committed:

- `.sonar-config.json` — `projectKey: MTM_Waitlist`, `serverUrl: http://localhost:9000`.
- `Invoke-SonarScan.ps1` — one unit: `begin` → `build` → `test` under coverage → `end`. It refuses to start
  unless `dotnet-sonarscanner` and `dotnet-coverage` are installed, reads the token from
  `Documents\SonarQube\<ProjectKey>.token` (falling back to `$env:SONAR_TOKEN`), rejects a badge token
  (`sqb_`), and imports Cobertura coverage from `artifacts/coverage/cobertura.xml`.
- `.github/skills/sonarqube-findings-remediation/` — the read/report path. Its helper
  `scripts/Save-SonarQubeAuditToken.ps1` stores a **separate** User-type `Browse` token at
  `%LOCALAPPDATA%\SonarQube\Secrets\MTM_Waitlist_Audit.dpapi` (DPAPI, current user). Findings are read with
  `sonarqube-cli` (`sonar list issues -p MTM_Waitlist`, `sonar quality-gate status -p MTM_Waitlist`), whose
  token lives in the Windows keychain after a one-time `sonar auth login --with-token`.

To bring the destination in line:

```powershell
dotnet tool install --global dotnet-sonarscanner
dotnet tool install --global dotnet-coverage
java -version        # must answer 17 or newer before any scan will work
```

Then confirm the server answers on `http://localhost:9000`, create a **User token** in SonarQube under
*My Account → Security*, write it as one line to `Documents\SonarQube\MTM_Waitlist.token`, and create the
project. Run `pwsh -NoProfile -File Invoke-SonarScan.ps1` from the repository root. Keep the analysis token
and the audit token separate — the skill requires it and the scanner's token cannot browse issues.

Two compatibility notes from the repository that matter here: the code expects **MySQL Server 8.0**, not 8.4
(the winget upgrade path offers 8.4 and must be declined), and Docker/WSL port forwarding must expose the
SonarQube container on the Windows side as `localhost:9000`, because every path above is hardcoded to that
address.

## 11. What cannot be copied — re-create by hand on the destination

| Item | Why | What to do |
| --- | --- | --- |
| GitHub session | `gh` token lives in the Windows keyring (`gho_…`, scopes `gist`, `read:org`, `repo`, `workflow`) | `gh auth login` and pick the same account (`JDKoll1982`) |
| Git identity | `user.name = John Koll`, `user.email = jkoll@mantoolmfg.com` | `git config --global user.name/user.email` |
| DeepSeek API key | stored in VS Code secret storage by `vizards.deepseek-v4-for-copilot` | enter it through the extension; without it no `deepseek/*` model resolves and the subagent guard blocks `task` calls |
| SonarQube tokens | analysis token plus a separate `Browse` token | create both on the WSL server, store as described in §10 |
| MySQL credentials | the repository's `appsettings.json` holds connection details and must never be copied between machines | recreate locally, never print or commit the values |
| Infor Visual credentials | plant network only | recreate locally; the app falls back to the cached mirror when the source is unreachable |
| `.serena/` project cache, `.copilot/session-store.db`, VS Code `History`/`workspaceStorage` | machine state | nothing to do; they rebuild themselves |
| Copilot chat history and specs run context | per machine | nothing to do |

## 12. Verification pass

Run from a fresh PowerShell 7 window on the destination after installing everything above. Every line should
answer.

```powershell
pwsh --version
dotnet --list-sdks
node -v; npm -v
uv --version; uv tool list
python -c "import sys; print(sys.version, sys.executable)"
python -c "import pymupdf; print(pymupdf.__version__)"
git --version; gh --version; gh auth status
code --version; code --list-extensions --show-versions
copilot --version; copilot mcp list
csharpier --version; mmdc --version
& "$env:LOCALAPPDATA\Pandoc\pandoc.exe" --version | Select-Object -First 1
typst --version
docker --version; wsl --status
dotnet tool list --global
```

Then, in the repository:

```powershell
dotnet build MTM_Waitlist.sln
dotnet test MTM_Waitlist.Tests\MTM_Waitlist.Tests.csproj
```

Expected: the build succeeds and the `*AuditTests` guardrails pass. If a build fails with `WMC9999`, that is
a masked XAML error, not an environment problem; with `PRI175`/`PRI224`, a stale `.pri` or a running app; with
`CS0579`, a leftover nested `obj\` folder. All three are documented in `.github/copilot-instructions.md`.

Sonar-specific checks on the destination:

```powershell
(Get-NetTCPConnection -LocalPort 9000 -State Listen -ErrorAction SilentlyContinue) | Select-Object LocalPort
java -version
dotnet tool list --global | Select-String 'sonar|coverage'
Test-Path "$([Environment]::GetFolderPath('MyDocuments'))\SonarQube\MTM_Waitlist.token"
pwsh -NoProfile -File .\Invoke-SonarScan.ps1
```

## 13. Instruction block for the destination agent

Paste this into the destination agent's chat as-is.

```text
Read docs/guides/guides-workstation-dev-environment-inventory.md in this repository and bring this machine
to parity with the source workstation it describes.

Rules:
- Verify before installing. Run the §12 check list first and report exactly which lines already answer.
- Install with winget where §3 gives a winget id, otherwise with the command given in §5 or §6.
- Never copy a secret, connection string or token from the document, from another machine, or from chat.
  Where §11 says a value is entered by hand, stop and ask me to type it.
- This machine already has Docker Desktop and a SonarQube server in WSL. Do not install a second SonarQube,
  do not change the existing container, and do not run the MySQL upgrade to 8.4.
- Reproduce the VS Code user settings and the Copilot CLI settings from §7 and §9 verbatim, except where a
  path contains the source profile name `jkoll`; substitute this machine's profile and say which lines you
  changed.
- Treat the committed workspace files under .vscode/, .github/hooks/ and .mcp.json as already correct.
  Report, do not rewrite, the `C:\Users\johnk\...` ripgrep path in .vscode/settings.json.
- Finish by running the §12 verification pass and report every line that does not answer, with the reason.
- Do not print, commit or echo any secret value, and do not add a mock or demo data path to the application.
```

## 14. Open questions carried by this document

- The `.vscode/settings.json` `sonarlint.connectedMode.connectionId` is `SonarQube-Server`. That id is
  machine-local to SonarLint; on the destination it must be created once through the SonarLint view before
  connected mode works. The document cannot supply it.
- `xamlmcp.server` is installed here but unregistered by design; the destination should match that state
  rather than register it.
- The Copilot CLI's view of the repository `.mcp.json` is not working on the source machine (§9.3). Whether
  that is a trust setting or a version behaviour is unconfirmed; the destination should check, not copy the
  fault.
