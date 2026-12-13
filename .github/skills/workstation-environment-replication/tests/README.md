# Validation tests

Run on Windows PowerShell 7:

```powershell
pwsh -NoProfile -File .github/skills/workstation-environment-replication/scripts/Test-SkillScripts.ps1
pwsh -NoProfile -File .github/skills/workstation-environment-replication/scripts/Export-ReplicationManifests.ps1 -PackageRoot "$PWD/Sonicqube_Setup"
```

The first command invokes PowerShell's parser only; it does not execute scripts. Run that parser check on Windows/PowerShell 7 before handing scripts to the destination agent. The manifest-export command writes only inside the package output folder and should be run after the download manifest is finalized. For a package under construction, also run safe read-only smoke tests:

```powershell
pwsh -NoProfile -File .github/skills/workstation-environment-replication/scripts/Get-WorkstationInventory.ps1 -OutputDirectory "$PWD/Sonicqube_Setup/Reports/Source"
pwsh -NoProfile -File .github/skills/workstation-environment-replication/scripts/Test-DownloadIntegrity.ps1 -ManifestPath "$PWD/Sonicqube_Setup/DOWNLOAD-MANIFEST.csv" -InstallerDirectory "$PWD/Sonicqube_Setup/Installers"
```

Do not run `Install-RequiredPackages.ps1 -Apply` or `Apply-PortableConfiguration.ps1 -Apply` on the source workstation. Those helpers are intended for the destination only after explicit approval.
