# Installer downloads and install order

Everything here was fetched with `winget download` on 2026-12-13 for `MTMFG-161`. Each package sits in its
own folder; the `.yaml` beside each installer is winget's manifest for it. `SHA256SUMS.txt` holds the hash of
every file. Nothing here is committed to git — `.gitignore` in this folder excludes the binaries.

**State of this PC before you install anything:** .NET SDK 10.0.405, Git 2.56.1, uv 0.13.15, Temurin JDK 21,
VS Code 1.150.0, GitHub CLI 2.102.0, Node 24.18.0 (NVM), Python 3.14.7, MySQL Server 8.0.46 (running),
Windows Terminal 1.25.3131.0, Docker Desktop 4.102.0, and the Sonar scanner tools are already present. The
installers below exist so the same set can be rebuilt on a clean machine, and so nothing has to be re-fetched.

## Order for a clean machine

Install in this sequence; each step assumes the ones above it.

| # | Folder | File | Why this position |
| --- | --- | --- | --- |
| 1 | `Microsoft.DotNet.SDK.10_10.0.405` | `Microsoft .NET SDK 10.0_10.0.405_Machine_X64_burn_en-US.exe` | Nothing else depends on it, but every build needs it. Machine-wide, so run it first. |
| 2 | `Microsoft.PowerShell_7.7.1` | `PowerShell_7.7.1.0_X64_msix_en-US.msix` | The package scripts use `pwsh`. Double-click to install through the Store app installer. |
| 3 | `Git.Git_2.56.1.2` | `Git_2.56.1.2_User_X64_inno_en-US.exe` | Needed before `gh auth login` and before the repository is usable. |
| 4 | `Dependencies` | `Microsoft Visual C++ v14 Redistributable (x64)_…exe` | Docker Desktop and Python's wheels need the VC++ runtime; install before them. |
| 5 | `GitHub.cli_2.106.1` | `GitHub CLI_2.106.1_Machine_X64_wix_en-US.msi` | Sign-in is manual afterwards: `gh auth login`. |
| 6 | `OpenJS.NodeJS.LTS_26.15.0` | `Node.js (LTS)_26.15.0_Machine_X64_wix_en-US.msi` | `npx` hosts the `context7` and `winapp` MCP servers. |
| 7 | `Python.Python.3.13_3.13.17` | `Python 3.13_3.13.17_User_X64_burn_en-US.exe` | Every repository hook runs `python`. Tick "Add python.exe to PATH". Then `python -m pip install pymupdf`. |
| 8 | `astral-sh.uv_0.13.15` | `uv_0.13.15_X64_portable_en-US.zip` | It is a portable zip: unzip to `%LOCALAPPDATA%\Microsoft\WinGet\Packages\astral-sh.uv_…\` or anywhere on PATH. Then `uv tool install specify-cli` and `uv tool install serena-agent`. |
| 9 | `EclipseAdoptium.Temurin.21.JDK_21.0.13.102` | `Eclipse Temurin JDK with Hotspot 21_21.0.13.102_Machine_X64_wix_en-US.msi` | `dotnet-sonarscanner` needs a JRE **visible to Windows**. Verify `java -version` in a Windows shell. |
| 10 | `Microsoft.VisualStudioCode_Latest` | `Microsoft Visual Studio Code_1.149.1_User_X64_inno_en-US.exe` | Install and let VS Code update itself; do not stay on 1.149.1. |
| 11 | — | `code --install-extension …` (see the source inventory §4) | 21 extensions; the local `mtm-local.csharp-xaml-graph` VSIX is not on any gallery and must come from the source workstation. |
| 12 | `Oracle.MySQL_8.0.43` | `MySQL_8.0.43_Machine_X86_wix_en-US.msi` | **8.0 branch only.** Skip this step if the machine already has a MySQL instance other software depends on; install side by side on separate ports instead. |
| 13 | `Docker.DockerDesktop_4.102.0` | `Docker Desktop_4.102.0_Machine_X64_exe_en-US.exe` | Install **after** WSL and a reboot. Requires virtualization in BIOS. |
| 14 | — | `wsl --install --no-distribution` (elevated), then reboot | Only if WSL is absent; Docker Desktop needs the WSL2 backend. |
| 15 | — | `docker run -d --name sonarqube -p 9000:9000 sonarqube:community` | Only after Docker is running. Creates the server the Sonar path needs. |

## What is on this PC already, so the installer is only a spare

.NET SDK 10, PowerShell 7, Git, GitHub CLI, Node, Python, uv, Temurin JDK 21, VS Code, MySQL 8.0.46, Docker
Desktop and Windows Terminal. Reinstalling over them is unnecessary and can disturb working state.

## Manual steps no installer covers

1. `gh auth login` — GitHub account sign-in.
2. DeepSeek API key in the `vizards.deepseek-v4-for-copilot` extension (VS Code secret storage).
3. Two SonarQube tokens — analysis token to `%USERPROFILE%\Documents\SonarQube\MTM_Waitlist.token`, Browse
   token through the findings-remediation helper (`.dpapi`). Create them in the running SonarQube UI.
4. MySQL credentials for the destination's own account.
5. Re-enter the two `<REDACTED>` values in `Configuration/Serena/serena_config.yml.template` if you apply it.
