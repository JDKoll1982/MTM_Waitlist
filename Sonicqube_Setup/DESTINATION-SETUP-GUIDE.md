# Destination setup guide

Goal: bring a second Windows PC to a working state for **MTM_Waitlist** equivalent to the source workstation
`JOHNSPC` (see `SOURCE-ENVIRONMENT-INVENTORY.md`). Install in the order below; each phase assumes the previous one.

Rules that apply to every phase:

- Inventory the destination first and compare before installing anything. Reuse what is already suitable.
- Never downgrade a newer compatible component to match the source.
- Never run a mutating script without reviewing its plan; the package scripts require `-Apply` and per-row approval.
- Preserve any existing Docker Desktop, WSL distribution and SonarQube server. Do not create a second SonarQube.
- Do not install MySQL 8.4 or later for this repository; it requires the 8.0 branch.

---

## Phase 0 — Preconditions (no installs)

| Check | Command | Expected |
| --- | --- | --- |
| Windows | `[Environment]::OSVersion.Version` | 10.0.19041 or later; Windows 11 recommended |
| PowerShell 7 | `pwsh --version` | 7.4 or later |
| winget | `winget --version` | present and able to reach its source |
| Disk | `Get-PSDrive C` | at least 20 GB free for toolchain + build |
| Elevation | — | winget may prompt; the normal build/test loop runs unelevated |

If winget is missing, repair **App Installer** from the Microsoft Store first. Nothing else in this guide works
through the helper scripts without it.

---

## Phase 1 — Core toolchain (required to build and test)

Install with `Scripts/Install-RequiredPackages.ps1 -Apply` after marking the corresponding rows `Approved` in
`PACKAGE-PLAN.csv`, or run the printed winget commands directly.

### 1.1 .NET SDK 10 — required

- **Why:** the solution targets `net10.0-windows10.0.19041.0`.
- **Install:** `winget install --id Microsoft.DotNet.SDK.10 --exact --source winget`
- **Version:** 10.0.405 observed; 10.0.4xx or later of SDK 10 is fine. Do not install SDK 11 and expect it to be
  the only SDK unless you accept a newer host building a net10.0 project.
- **Workloads:** none. The source has none, and this repository does not need MAUI, Android or iOS workloads.
- **PATH:** the installer adds `C:\Program Files\dotnet`.
- **Verify:** `dotnet --list-sdks` lists a 10.0.x SDK; `dotnet --version` answers.
- **Failure modes:** a `global.json` pinning a missing SDK stops every build with NETSDK1147; this repository has
  no `global.json`.
- **Restart:** no, but a new terminal is needed for PATH.

### 1.2 Git — required

- **Install:** `winget install --id Git.Git --exact --source winget`
- **Version:** 2.56.x; the source has 2.56.0.
- **Configure:** set the identity in `%USERPROFILE%\.gitconfig` (see `CONFIGURATION-MIGRATION.md`).
- **Verify:** `git --version`, `git config --global --list`.
- **Restart:** new terminal.

### 1.3 GitHub CLI — required for pull requests and issue work

- **Install:** `winget install --id GitHub.cli --exact --source winget`
- **Sign in:** `gh auth login` (manual — see `SECRET-RECONFIGURATION.md`).
- **Verify:** `gh auth status`.

### 1.4 Node.js LTS — required indirectly

- **Why:** the repository's MCP servers `context7` and `winapp` launch through `npx`.
- **Install:** `winget install --id OpenJS.NodeJS.LTS --exact --source winget`
- **Version:** catalogue LTS is 26.15.0; the source has 24.22.0. Either works — nothing here depends on Node 24
  specifically.
- **Do not install NVM** unless you want it; the source does not use it and the baseline's NVM arrangement is not
  required.
- **Verify:** `node -v`, `npx --version`.

### 1.5 Python 3.13 — required

- **Why:** every repository hook is `python`-hosted, and the diagram/PDF tooling imports `pymupdf`.
- **Install:** `winget install --id Python.Python.3.13 --exact --source winget`
- **Version:** 3.13.15 on the source; catalogue 3.13.17.
- **Packages:** `python -m pip install pymupdf` (plus `pillow`, `rich`, `typer`, `markdown-it-py`, `markdownify`
  if the diagram scripts are used).
- **PATH:** must contain the interpreter and its `Scripts` folder. **`python` must resolve from a fresh shell** —
  a hook that cannot start `python` fails silently at its timeout and looks like a dead hook.
- **Verify:** `python -c "import sys; print(sys.executable)"` prints a real interpreter, not the Store alias stub;
  `python -c "import pymupdf"` succeeds.

### 1.6 uv — required for Serena

- **Install:** `winget install --id astral-sh.uv --exact --source winget`
- **Version:** 0.13.x.
- **Then:** `uv tool install specify-cli` (Spec Kit 1.4.3) and let the MCP configuration launch Serena through
  `uvx --from serena-agent serena start-mcp-server --context claude-code --project-from-cwd`.
- **Verify:** `uv --version`, `uv tool list` shows `specify-cli` and `serena-agent`, `specify --version` answers.

---

## Phase 2 — Editor and agent (required for the Copilot workflow)

### 2.1 Visual Studio Code

- **Install:** `winget install --id Microsoft.VisualStudioCode --exact --source winget`
- **Version:** the source has 1.150.0; the winget catalogue currently offers 1.149.1. Install it and let VS Code
  update itself — **do not force a downgrade**.
- **Extensions:** install the 21 listed in `SOURCE-ENVIRONMENT-INVENTORY.md` §4. Two are not on any gallery:
  `mtm-local.csharp-xaml-graph@0.8.2` (local VSIX; without it the C#/XAML graph tooling and its `query.js` CLI do
  not exist) and `vizards.deepseek-v4-for-copilot` (gallery, but needs the API key entered by hand).
- **Verify:** `code --list-extensions --show-versions` shows the set; the C#/XAML graph view opens.

### 2.2 Copilot CLI and plugins

- **CLI:** `npm install -g @github/copilot` (source resolves `1.0.117` through the VS Code shim; the npm copy is
  1.0.98). One working `copilot` on PATH is enough.
- **Plugins:** `dotnet@dotnet-agent-skills 0.2.6` and `sonarqube@awesome-copilot 2.8.1`.
- **Verify:** `copilot --version`, `copilot plugin list`, `copilot mcp list`.

### 2.3 Repository configuration

The repository already carries the agent configuration — do not recreate it:

- `.mcp.json` declares `microsoft-learn`, `context7`, `winapp`, `serena` and a `prerequisites` block.
- `.github/hooks/` holds three hooks; all need `python` on PATH.
- `.vscode/` holds 21 tasks, launch and workspace settings.
- `.github/skills/` holds the skill library.

**Trust the folder** in the agent host, or the CLI ignores `.mcp.json` and reports only user-scope servers.

---

## Phase 3 — SonarQube path

| Step | Action | Verify |
| --- | --- | --- |
| 1 | Confirm the existing SonarQube is reachable from Windows | `Invoke-WebRequest http://localhost:9000/api/system/status` returns `"status":"UP"` |
| 2 | **Install a JRE the Windows process can see**: `winget install --id EclipseAdoptium.Temurin.21.JDK --exact --source winget` | `java -version` answers 21.x **in Windows PowerShell** |
| 3 | Install the scanner tools | `dotnet tool install --global dotnet-sonarscanner --version 12.1.0`; `dotnet tool install --global dotnet-coverage --version 18.12.0` |
| 4 | Create the analysis token and write it to `Documents\SonarQube\MTM_Waitlist.token` | `Test-Path` returns True; the file holds one line |
| 5 | Create the separate Browse token through the findings-remediation helper | the `.dpapi` file exists; decryption check prints no token |
| 6 | Run the scan from the repository root | `pwsh -NoProfile -File .\Invoke-SonarScan.ps1` reaches `end` with no error |

**Critical trap:** Java installed **only inside WSL** is invisible to the Windows `dotnet-sonarscanner`. The
`java -version` in step 2 must succeed in a Windows shell. The source workstation itself does not satisfy this
today, so the destination should not treat the source as proof that the scan path works.

Failures worth recognising: a `sqb_` token is a badge token and is refused by name; a missing token file and no
`SONAR_TOKEN` stops with a message naming the expected path; a JDK too old stops inside the scanner, not in the
script.

---

## Phase 4 — Database (conditional)

The repository's operational stores require **MySQL Server 8.0**. The source workstation deviates (26.10 running,
8.4 installed) and that deviation must not be copied.

```powershell
winget install --id Oracle.MySQL --exact --version 8.0.43 --source winget
```

- Install **Workbench 8.0** alongside it (the source's Workbench is 26.10, which is outside the documented client).
- Do not accept an automatic upgrade to 8.4 or later.
- The plant host runs 8.0.46; keep the destination on the 8.0 branch.
- Connection details are entered locally and never copied — see `SECRET-RECONFIGURATION.md` §4.
- **Verify:** `mysql --version` reports 8.0.x and the service starts.

If the destination already hosts a MySQL instance that another application depends on, do not replace it; install
8.0 side by side and keep the ports distinct, or mark this phase as manual.

---

## Phase 5 — Restore configuration

1. Read `CONFIGURATION-MIGRATION.md` and review every exported template in `Configuration/`.
2. In `Configuration/configuration-map.csv`, set `Approved = true` only for rows you have reviewed, and set
   `Action` to `ReplaceWithBackup` (or `CopyWithBackup`) for those rows.
3. Dry run: `Scripts/Apply-PortableConfiguration.ps1 -ConfigurationRoot .\Configuration -MapPath .\Configuration\configuration-map.csv`
4. Apply: add `-Apply`. The script backs up an existing file as `<target>.bak.<timestamp>` before writing.
5. Merge anything that needs judgement by hand — JSON settings especially.

---

## Phase 6 — Verify the destination

Run `Scripts/Test-WorkstationPrerequisites.ps1 -IncludeOptional`, then work through `VERIFICATION-CHECKLIST.md`.
At minimum the destination must prove:

```powershell
dotnet --list-sdks
node -v; npx --version
python -c "import sys; print(sys.executable)"
uv tool list
java -version
copilot mcp list
dotnet build MTM_Waitlist.sln
dotnet test MTM_Waitlist.Tests\MTM_Waitlist.Tests.csproj
```

Build failures are diagnosed in this order: `WMC9999` is a masked XAML error, never an environment fault;
`PRI175`/`PRI224` mean stale `.pri` artifacts or a running app; `CS0579` means a leftover nested `obj\` project.
Path-length errors on `C:` point at `LongPathsEnabled = 0` (the source's state).

---

## Phase 7 — Optional extras present on the source

Windows Terminal, Pandoc, Typst, Mermaid CLI, CSharpier, ripgrep, Trivy, LM Studio, Zed, and the CUDA toolkit are
on the source but are not needed for this repository. Install them only for a stated reason; never copy
machine-specific settings (CUDA paths, LM Studio models, editor accounts).

## What is explicitly out of scope

- Copying `appsettings.json`, session stores, browser data, credentials or private keys.
- Replacing an existing SonarQube server or its container.
- Upgrading MySQL beyond the 8.0 branch.
- Restoring a PowerShell profile or other executable startup content.
