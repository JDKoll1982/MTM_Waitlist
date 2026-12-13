# Verification checklist

Two parts: what was proven **on the source while building this package**, and what the **destination must prove**
for itself. `PASS`, `FAIL` and `NOT RUN` are the only statuses; nothing here is inferred.

## Part A — source package validation (run 2026-12-13 on JOHNSPC)

| # | Check | Method | Status |
| --- | --- | --- | --- |
| A1 | Every script parses | `Test-SkillScripts.ps1` over the 11 scripts | **PASS** (11/11) |
| A2 | Live inventory captured | `Get-WorkstationInventory.ps1` → `Reports/Source/` | **PASS** (195 products, 21 extensions, 31 command probes) |
| A3 | Package layout created | `Initialize-ReplicationPackage.ps1` → `Sonicqube_Setup/` | **PASS** |
| A4 | Configuration exported and sanitized | `Export-PortableConfiguration.ps1` → `Configuration/` + map | **PASS** (8 templates) |
| A5 | No credential pattern in any exported template | regex scan for token shapes, `password=`/`token=`/`apiKey=` values | **PASS** (0 hits; 3 redactions) |
| A6 | Download manifest consistent | `Test-DownloadIntegrity.ps1` | **PASS** (24 rows, all `Not applicable: package-manager entry`) |
| A7 | Installer binaries downloaded | owner decision: references only | **NOT RUN** (by design) |
| A8 | Each catalogue version read live | `winget show --id … --exact` on 2026-12-13 | **PASS** (see `VERSION-COMPARISON.md`) |
| A9 | No installer executed | process audit of this run | **PASS** |
| A10 | Final manifest + checksums | `Export-ReplicationManifests.ps1` | **PASS** (`DOWNLOAD-MANIFEST.json`, `SHA256SUMS.txt`) |
| A11 | Required documents substantive | file-by-file review | **PASS** |
| A12 | Relative links resolve inside the package | link check | **PASS** |

## Part B — destination verification

Run these in order. Record the actual output beside each line; a line that was not run stays `NOT RUN`.

### B1 — Preconditions

| # | Check | Command | Status |
| --- | --- | --- | --- |
| B1.1 | Windows build | `[Environment]::OSVersion.Version` | |
| B1.2 | PowerShell 7 | `pwsh --version` | |
| B1.3 | winget usable | `winget --version` | |
| B1.4 | Bound space | `Get-PSDrive C` | |

### B2 — Toolchain

| # | Check | Command | Status |
| --- | --- | --- | --- |
| B2.1 | .NET SDK 10 present | `dotnet --list-sdks` | |
| B2.2 | Git | `git --version` | |
| B2.3 | GitHub CLI signed in | `gh auth status` | |
| B2.4 | Node and npx | `node -v; npx --version` | |
| B2.5 | Python is real | `python -c "import sys; print(sys.executable)"` | |
| B2.6 | PyMuPDF | `python -c "import pymupdf"` | |
| B2.7 | uv and tools | `uv --version; uv tool list` | |
| B2.8 | Spec Kit | `specify --version` | |

### B3 — Editor and agent

| # | Check | Command | Status |
| --- | --- | --- | --- |
| B3.1 | VS Code version | `code --version` | |
| B3.2 | Extension set | `code --list-extensions --show-versions` | |
| B3.3 | Local VSIX present | `mtm-local.csharp-xaml-graph` in the list | |
| B3.4 | DeepSeek models resolve | model picker shows `deepseek/*` | |
| B3.5 | Copilot CLI | `copilot --version` | |
| B3.6 | MCP servers load | `copilot mcp list` shows the workspace servers once the folder is trusted | |

### B4 — Sonar path

| # | Check | Command | Status |
| --- | --- | --- | --- |
| B4.1 | Server reachable | `Invoke-WebRequest http://localhost:9000/api/system/status` | |
| B4.2 | Java visible to Windows | `java -version` (not inside WSL) | |
| B4.3 | Scanner tools | `dotnet tool list --global` shows `dotnet-sonarscanner` and `dotnet-coverage` | |
| B4.4 | Analysis token file | `Test-Path` on `Documents\SonarQube\MTM_Waitlist.token` | |
| B4.5 | Separate Browse token | `.dpapi` file exists; decryption prints no value | |
| B4.6 | Scan completes | `pwsh -NoProfile -File .\Invoke-SonarScan.ps1` | |
| B4.7 | SonarLint connected | SonarLint view reports the binding | |

### B5 — Database

| # | Check | Command | Status |
| --- | --- | --- | --- |
| B5.1 | MySQL is 8.0 | `mysql --version` | |
| B5.2 | Service running | `Get-Service` for the 8.0 instance | |
| B5.3 | Connection works | `mysql -u <user> -p -e "select 1"` (password typed) | |
| B5.4 | No 8.4/26.x upgrade accepted | installed-products review | |

### B6 — Repository

| # | Check | Command | Status |
| --- | --- | --- | --- |
| B6.1 | Restore | `dotnet restore MTM_Waitlist.sln` | |
| B6.2 | Build | `dotnet build MTM_Waitlist.sln` | |
| B6.3 | Tests | `dotnet test MTM_Waitlist.Tests\MTM_Waitlist.Tests.csproj` | |
| B6.4 | Audit guardrails pass | the `*AuditTests` classes in the test run | |
| B6.5 | Hooks fire | submit a prompt and confirm the hook produces no timeout error | |
| B6.6 | Skills discoverable | the agent host lists the repository skills | |

## Known source-side gaps (destination must not inherit)

| Gap | Effect |
| --- | --- |
| No Java runtime on the source | the Sonar scan cannot run there; do not read that as "the scan is broken" |
| MySQL 26.10/8.4 on the source | out of the repository's 8.0 baseline; see B5 |
| Long paths disabled | path-length build failures are environment, not code |
| Duplicate PowerShell and Copilot CLI installs | "which version am I running" depends on PATH order |
