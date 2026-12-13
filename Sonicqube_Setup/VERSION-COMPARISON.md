# Version comparison

Three columns of evidence and one recommendation, per component. **Confidence** is the skill's evidence
grade: *verified live* (observed on `JOHNSPC` during this run), *baseline* (only stated by the supplied
document) or *catalogue* (read from winget's current catalogue on 2026-12-13 — availability, not installation).

- Baseline = `References/guides-workstation-dev-environment-inventory.md`, which describes **MTMFG-161**.
- Live source = `JOHNSPC`, captured in `Reports/Source/inventory.json`.
- Catalogue = `winget show --id <id> --exact` on 2026-12-13.

| Component | Baseline (MTMFG-161) | Live source (JOHNSPC) | winget catalogue | Recommended for destination | Confidence |
| --- | --- | --- | --- | --- | --- |
| OS | Windows 11 Business 26200 | Windows 11 Home 26300 | — | Windows 11 24H2+ x64 | verified live |
| .NET SDK | 11.0.100 default, plus 10.0.405, 10.0.303 | **10.0.405 only** | `Microsoft.DotNet.SDK.10` 10.0.405 | 10.0.405 (the repo targets `net10.0`) | verified live |
| .NET workloads | android, ios, maccatalyst, maui-windows | **none** | — | none | verified live |
| Visual Studio | Community 2026 18.12 | **none** | `Microsoft.VisualStudio.Community` 18.13.0 | not needed to build; optional | verified live |
| Windows SDK | 10.1.28000.2270 via VS | **none** | — | not needed (WindowsAppSDK ships build tooling) | verified live |
| SQL Server LocalDB | 17.0.4025.3 | **none** | — | only if a future task uses LocalDB | verified live |
| Git | 2.55.0.2 | 2.56.0 | `Git.Git` 2.56.1.2 | 2.56.x | verified live |
| GitHub CLI | 2.102.0 | 2.102.0 | `GitHub.cli` 2.106.1 | 2.102.0 or newer | verified live |
| PowerShell 7 | 7.7.1 | 7.7.1 (MSIX) + 7.6.10 MSI duplicate | `Microsoft.PowerShell` 7.7.1.0 | 7.7.1, one install only | verified live |
| Node.js | 24.18.0 via NVM 1.2.2 | 24.22.0 system install, **no NVM** | `OpenJS.NodeJS.LTS` 26.15.0 / `OpenJS.NodeJS` 26.12.1 | LTS 26.15.0 (or match 24.22.0); no NVM | verified live |
| npm | not stated | 11.19.1 | bundled with Node | with Node | verified live |
| Python | 3.14.7 via Python Install Manager | **3.13.15** via python.org installer | `Python.Python.3.13` 3.13.17 | 3.13.17 | verified live |
| PyMuPDF | 2.1 | import succeeds | pip | install after Python | verified live |
| uv | 0.12.3 at `C:\ProgramData\uv` | 0.13.1 (winget package dir) | `astral-sh.uv` 0.13.15 | 0.13.15 | verified live |
| Spec Kit CLI | not stated | 1.4.3 | `uv tool install specify-cli` | 1.4.3 | verified live |
| Pandoc | 3.12 | **absent** | `JohnMacFarlane.Pandoc` 3.14 | optional (Markdown preview) | verified live |
| Typst | 0.15.1 | **absent** | `Typst.Typst` 0.15.1 | optional | verified live |
| Mermaid CLI | 12.0.0 | **absent** | npm `@mermaid-js/mermaid-cli` | optional | verified live |
| CSharpier | 1.3.0 (global + repo manifest) | **absent**, no repo manifest | `dotnet tool install csharpier` | optional | verified live |
| Windows Terminal | 1.25.3131.0 | 1.25.3131.0 | `Microsoft.WindowsTerminal` 1.25.3131.0 | match | verified live |
| Visual Studio Code | 1.150.0 | 1.150.0 | `Microsoft.VisualStudioCode` 1.149.1 | 1.150.0 (catalogue is older — do not downgrade) | verified live |
| VS Code extensions | 23 | 21 | gallery + 2 local VSIX | the 21 listed in the inventory | verified live |
| MySQL Server | 8.0.46 | **26.10** running, plus 8.4 installed | `Oracle.MySQL` 8.4.9 (8.0.43 also available) | **8.0.43 pinned** — repository requires 8.0 | verified live |
| MySQL Workbench | 26.10.0 | 26.10.0 | `Oracle.MySQL` bundle | Workbench 8.0 per repo baseline | verified live |
| Java runtime | **absent** | **absent** | `EclipseAdoptium.Temurin.21.JDK` 21.0.13.102 | **required** for `dotnet-sonarscanner` | verified live |
| Docker Desktop | absent | 29.10.1 engine / 4.102.0 package | `Docker.DockerDesktop` 4.102.0 | destination already has it — preserve | verified live |
| WSL | absent | `docker-desktop`, WSL2 | — | required only if Docker runs the scanner host | verified live |
| SonarQube server | absent | **26.12.0 UP on :9000** | — | destination already has one — preserve | verified live |
| `dotnet-sonarscanner` | not installed | 12.1.0 | dotnet tool | 12.1.0 | verified live |
| `dotnet-coverage` | not installed | 18.12.0 | dotnet tool | 18.12.0 | verified live |
| Copilot CLI | 1.0.98 npm + 1.0.104 shim | 1.0.98 npm + 1.0.117 shim | npm `@github/copilot` | one install, current | verified live |
| Copilot plugins | 14 from `awesome-copilot` | `dotnet@dotnet-agent-skills 0.2.6`, `sonarqube@awesome-copilot 2.8.1` | marketplace | those two | verified live |
| ripgrep | not stated | 15.2.0 | `BurntSushi.ripgrep.MSVC` | optional | verified live |
| Trivy / LM Studio / Zed / CUDA | not stated | present | — | machine-specific, not replicated | verified live |

## Where the three columns disagree in a way that matters

1. **MySQL.** The repository's stated engine is 8.0; the baseline source had 8.0.46; this source runs 26.10
   with 8.4 side by side. The destination must follow the repository (8.0.43 from winget, or the 8.0 line from
   Oracle's installer), not either source's arrangement.
2. **Java.** Both sources lack it, yet both expect the Sonar scan to run. The destination gets Java first.
3. **Node 26 is now LTS.** The baseline pinned 24.18.0 through NVM; nothing in this repository needs NVM, so
   the destination installs the LTS directly and skips NVM entirely.
4. **Visual Studio and the Windows SDK are not on this source and are not needed.** The baseline lists both as
   phase-one installs; that is true for a MAUI-style setup, not for this repository's NuGet-driven WinUI build.
5. **VS Code 1.150.0 is newer than the catalogue entry.** Install what winget offers and let VS Code update
   itself; do not force a downgrade to 1.149.1.

## Components that have no version to compare

Local VSIX packages (`mtm-local.csharp-xaml-graph` 0.8.2), marketplace-only extensions, the DeepSeek model
provider, SonarQube project keys, and every credential are manual steps — see `SECRET-RECONFIGURATION.md`.
