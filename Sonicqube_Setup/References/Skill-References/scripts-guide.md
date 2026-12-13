# PowerShell script guide

All script paths in the disposable skill are relative to `scripts/`. The initializer copies the destination-facing helpers into `Sonicqube_Setup/Scripts/` and does not copy itself.

| Script | Purpose | Mutates machine? | Gate |
|---|---|---|---|
| `Initialize-ReplicationPackage.ps1` | Creates `Sonicqube_Setup/`, copies templates/scripts/references | No; writes only package output | `ShouldProcess` |
| `Get-WorkstationInventory.ps1` | Captures source or destination software, PATH, SDKs, versions, extensions and safe command output | No; writes report files | `ShouldProcess` |
| `Export-PortableConfiguration.ps1` | Copies allowlisted settings after sanitizing secrets and profile paths | No; writes only package output | `ShouldProcess` |
| `Save-ValidatedInstaller.ps1` | Downloads approved HTTPS installer and checks redirect hosts, type, size, SHA-256, signature and metadata | No install/execute; writes download + manifest | `ShouldProcess` |
| `Test-DownloadIntegrity.ps1` | Rechecks downloaded file existence, size and SHA-256 | No; writes report | Read-only machine inspection |
| `Install-RequiredPackages.ps1` | Installs approved winget packages only after detection | Yes | Requires `-Apply`, approved plan row, and `ShouldProcess` |
| `Test-WorkstationPrerequisites.ps1` | Checks command availability, Python/PyMuPDF, and optional SonarQube endpoint | No; writes report | Read-only checks |
| `Apply-PortableConfiguration.ps1` | Applies approved sanitized templates and backs up existing targets | Yes | Requires `-Apply`, approved map row, and `ShouldProcess` |
| `Compare-WorkstationInventory.ps1` | Compares source and destination software/extensions/SDK reports | No; writes report | Read-only inputs |
| `Export-ReplicationManifests.ps1` | Writes JSON download manifest and final package SHA-256 list | No; writes only package output | `ShouldProcess` |
| `Test-SkillScripts.ps1` | Parses `.ps1` files with PowerShell parser | No | Parser only; does not execute scripts |

## Suggested source-side commands

```powershell
pwsh -NoProfile -File .github/skills/workstation-environment-replication/scripts/Initialize-ReplicationPackage.ps1 -DestinationPath "$PWD/Sonicqube_Setup"
pwsh -NoProfile -File .github/skills/workstation-environment-replication/scripts/Get-WorkstationInventory.ps1 -OutputDirectory "$PWD/Sonicqube_Setup/Reports/Source" -IncludeWingetExport
pwsh -NoProfile -File .github/skills/workstation-environment-replication/scripts/Export-PortableConfiguration.ps1 -OutputDirectory "$PWD/Sonicqube_Setup/Configuration"
pwsh -NoProfile -File .github/skills/workstation-environment-replication/scripts/Test-SkillScripts.ps1
```

Use `Save-ValidatedInstaller.ps1` only after the agent has verified the official product page, direct download endpoint, and all redirect hosts. Never run the downloaded file.

## Suggested destination-side commands

```powershell
pwsh -NoProfile -File .\Scripts\Get-WorkstationInventory.ps1 -OutputDirectory .\Reports\Destination
pwsh -NoProfile -File .\Scripts\Test-WorkstationPrerequisites.ps1 -IncludeOptional
pwsh -NoProfile -File .\Scripts\Install-RequiredPackages.ps1 -PlanPath .\PACKAGE-PLAN.csv
pwsh -NoProfile -File .\Scripts\Apply-PortableConfiguration.ps1 -ConfigurationRoot .\Configuration -MapPath .\Configuration\configuration-map.csv
```

The final two commands above are dry-run only by default. Add `-Apply` only after the destination owner has reviewed and approved each planned change. Never run these apply commands on the source workstation.
