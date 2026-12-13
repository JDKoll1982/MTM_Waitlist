# Download validation report

**Decision on record:** the owner chose **references only** on 2026-12-13. No installer binary was downloaded,
hashed or signature-checked for this package. Every entry in `DOWNLOAD-MANIFEST.csv` therefore carries
`ValidationStatus = Not attempted` and `LocalFile` empty, and `Test-DownloadIntegrity.ps1` reports all 24 rows as
`Not applicable: package-manager entry` (report: `Reports/download-integrity-check.csv`).

That is an honest "not validated", not a pass. Nothing in this package should be read as evidence that an
installer's bytes, version or publisher were verified.

## What was verified instead

For every component, the package records three things that are true without a download:

1. the **live installed version on the source** (`Reports/Source/inventory.json`, `INSTALLED-` column of the
   manifest), observed on 2026-12-13;
2. the **package identity and official source** — the exact winget / dotnet-tool / npm / VSIX identifier, read
   from `winget show --id <id> --exact` on 2026-12-13;
3. the **currently published catalogue version**, read in the same call, so the destination can see whether the
   catalogue is ahead of, level with, or behind the source before it installs anything.

## Per-component evidence (source-check date 2026-12-13)

| Component | Identity | Catalogue version on 2026-12-13 | Source version | Note |
| --- | --- | --- | --- | --- |
| PowerShell 7 | `Microsoft.PowerShell` | 7.7.1.0 | 7.7.1 (+ MSI 7.6.10 duplicate) | One install only on the destination |
| .NET SDK 10 | `Microsoft.DotNet.SDK.10` | 10.0.405 | 10.0.405 | Exact match |
| Git | `Git.Git` | 2.56.1.2 | 2.56.0.2 | Patch ahead |
| GitHub CLI | `GitHub.cli` | 2.106.1 | 2.102.0 | Minor ahead |
| Visual Studio Code | `Microsoft.VisualStudioCode` | 1.149.1 | 1.150.0 | **Catalogue behind the source — never downgrade** |
| Node.js LTS | `OpenJS.NodeJS.LTS` | 26.15.0 | 24.22.0 | LTS lane moved |
| Python 3.13 | `Python.Python.3.13` | 3.13.17 | 3.13.15 | Patch ahead |
| uv | `astral-sh.uv` | 0.13.15 | 0.13.1 | Minor ahead |
| Windows Terminal | `Microsoft.WindowsTerminal` | 1.25.3131.0 | 1.25.3131.0 | Exact match |
| Docker Desktop | `Docker.DockerDesktop` | 4.102.0 | 4.102.0 package / 29.10.1 engine | Destination already has it — preserve |
| Temurin JDK 21 | `EclipseAdoptium.Temurin.21.JDK` | 21.0.13.102 | **not installed** | Required for the Sonar scanner |
| MySQL | `Oracle.MySQL` | 8.4.9 default; **8.0.43 available** | 26.10 server + 8.4 server | Pin 8.0.43 for this repository |
| Pandoc | `JohnMacFarlane.Pandoc` | 3.14 | not installed | Optional |
| Typst | `Typst.Typst` | 0.15.1 | not installed | Optional |
| Visual Studio Community | `Microsoft.VisualStudio.Community` | 18.13.0 | not installed | Optional |
| ripgrep | `BurntSushi.ripgrep.MSVC` | 16.0.0 | 15.2.0 | Optional |
| Trivy | `AquaSecurity.Trivy` | 0.77.0 | 0.77.0 | Optional |
| NVM for Windows | `CoreyButler.NVMforWindows` | 1.2.2 | not installed | Not required |
| SonarScanner for .NET | global dotnet tool | 12.1.0 | 12.1.0 | Needs Java |
| dotnet-coverage | global dotnet tool | 18.12.0 | 18.12.0 | — |

## Status vocabulary used

- **Not attempted** — no binary was requested; the package manager owns distribution.
- **Passed / Partial / Failed / Unavailable** — none used in this package, because no download was attempted.

## If the owner later wants binaries

Run `Save-ValidatedInstaller.ps1` per component with an explicit `-AllowedHost` list traced to the vendor, then
re-run `Test-DownloadIntegrity.ps1` and `Export-ReplicationManifests.ps1`. The script refuses non-HTTPS URLs and
unapproved redirect hosts, never executes the file, and records signature status separately from download success.
