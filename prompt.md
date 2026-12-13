You are setting up this Windows PC as a development workstation for the MTM_Waitlist repository, at parity with
the source workstation documented in the replication package at the repository root: Sonicqube_Setup/.

## Inputs

- The repository must already be cloned. If it is not, stop and ask me for its location; do not clone it yourself.
- The package folder is Sonicqube_Setup/ (README.md, SOURCE-ENVIRONMENT-INVENTORY.md, DESTINATION-SETUP-GUIDE.md,
  VERSION-COMPARISON.md, DOWNLOAD-VALIDATION-REPORT.md, SECRET-RECONFIGURATION.md, CONFIGURATION-MIGRATION.md,
  VERIFICATION-CHECKLIST.md, PACKAGE-PLAN.csv, DOWNLOAD-MANIFEST.csv, Configuration/, Scripts/, References/,
  Reports/, Logs/). If it is somewhere else, ask me for the path before doing anything.
- Read the whole package before changing anything. Start with README.md, DESTINATION-SETUP-GUIDE.md and
  VERIFICATION-CHECKLIST.md.

## Context you must not get wrong

- The source is JOHNSPC: Windows 11 Home, user johnk, .NET SDK 10.0.405 only, Node 24, Python 3.13, uv, VS Code
  1.150.0, Docker Desktop with WSL2, and SonarQube 26.12 answering on http://localhost:9000.
- References/guides-workstation-dev-environment-inventory.md describes a DIFFERENT machine (MTMFG-161, user
  jkoll). Treat it as a component wish-list for the destination side. This package's live facts win wherever the
  two disagree.
- The source itself has known gaps that must NOT be copied: no Java runtime, MySQL 26.10 with 8.4 beside it,
  long paths disabled, duplicate PowerShell and Copilot CLI installs.
- No installer binaries are bundled (owner decision, 2026-12-13). Install through winget or the stated package
  manager, then verify the installed version. Do not look in Installers/ for files.

## Rules

1. Inventory this PC before installing anything:
   pwsh -NoProfile -ExecutionPolicy Bypass -File .\Sonicqube_Setup\Scripts\Get-WorkstationInventory.ps1 -OutputDirectory .\Sonicqube_Setup\Reports\Destination
   If the scripts are blocked as unsigned, run this once in the package folder:
   Get-ChildItem -Recurse -File | Unblock-File
2. Compare with the source capture:
   pwsh -NoProfile -ExecutionPolicy Bypass -File .\Sonicqube_Setup\Scripts\Compare-WorkstationInventory.ps1 -SourceInventoryPath .\Sonicqube_Setup\Reports\Source\inventory.json -DestinationInventoryPath .\Sonicqube_Setup\Reports\Destination\inventory.json
3. Classify every component as already suitable, missing, older, newer, conflict or manual. Report conflicts
   instead of forcing a match. Never downgrade a newer compatible component.
4. Obtain my explicit approval before installing. Mark only approved rows Approval=Approved in PACKAGE-PLAN.csv,
   dry-run, then apply:
   pwsh -NoProfile -ExecutionPolicy Bypass -File .\Sonicqube_Setup\Scripts\Install-RequiredPackages.ps1 -PlanPath .\Sonicqube_Setup\PACKAGE-PLAN.csv
   Same command with -Apply only after I confirm the dry run.
5. Preserve what this PC already has. Do not replace, duplicate or reconfigure Docker Desktop, its WSL
   distribution, or an existing SonarQube server and its containers.
6. MySQL stays on the 8.0 branch: winget install --id Oracle.MySQL --exact --version 8.0.43. Refuse any upgrade to
   8.4 or later.
7. Java must be callable from Windows: winget install --id EclipseAdoptium.Temurin.21.JDK --exact, then prove
   java -version works in a Windows shell. Java inside WSL does not count. Install the scanner tools with
   dotnet tool install --global dotnet-sonarscanner --version 12.1.0 and --global dotnet-coverage --version 18.12.0.
8. Secrets are entered by me, by hand, following SECRET-RECONFIGURATION.md. Never ask me to paste a secret into
   chat or into a file in the package; never write one to a log. Keep the Sonar analysis token separate from the
   Browse/audit token.
9. Restore configuration only from a reviewed map. Edit Configuration/configuration-map.csv (Approved=true and
   Action=ReplaceWithBackup or CopyWithBackup per row), dry-run, then apply:
   pwsh -NoProfile -ExecutionPolicy Bypass -File .\Sonicqube_Setup\Scripts\Apply-PortableConfiguration.ps1 -ConfigurationRoot .\Sonicqube_Setup\Configuration -MapPath .\Sonicqube_Setup\Configuration\configuration-map.csv
   Add -Apply only after I approve. Existing files are backed up automatically; merge JSON settings by hand when
   one already exists.
10. Use the askUser tool before every change outside the approved plan. Do not ask for routine read-only checks.
11. After setup, work through VERIFICATION-CHECKLIST.md Part B and record PASS, FAIL or NOT RUN for every line,
    with the command output that proves it.
12. Finish with a report that separates successful, failed, skipped and manual steps, names every unverified item,
    and does not claim parity for anything not proven. If the Sonar scan, database access or a plant-network read
    cannot be proven here, say so and stop rather than guessing.

## Out of scope

Replacing or reconfiguring the existing SonarQube server; upgrading MySQL beyond 8.0; copying appsettings.json,
session stores, browser data or credentials; restoring a PowerShell profile; adding any mock or demo data path to
the application; committing secrets or the Reports/ captures to git.