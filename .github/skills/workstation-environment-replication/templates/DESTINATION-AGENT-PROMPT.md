# Destination workstation setup — ready-to-paste agent instructions

Read every document in this `Sonicqube_Setup` package, including the source inventory reference, before changing the destination PC.

## Rules

- Inventory this destination first and save a report under `Reports/Destination/`.
- Compare installed products and versions against `SOURCE-ENVIRONMENT-INVENTORY.md` and `VERSION-COMPARISON.md`.
- Reuse suitable existing installations. Do not duplicate or reinstall software that is already suitable.
- Install only missing components explicitly marked required/recommended and approved by the owner. Do not automatically downgrade a newer compatible version.
- Use official sources and the validated installer artifacts when appropriate. Verify SHA-256/signature before use. Do not execute an installer that is marked failed, partial without review, or unavailable.
- Preserve the existing Docker Desktop, WSL distribution, and SonarQube service. Do not create a second SonarQube server, replace the existing container, or change its settings without explicit approval.
- Do not upgrade MySQL to 8.4; the application baseline expects MySQL 8.0.
- Ensure Java is callable from the Windows process that runs the .NET Sonar scanner; Java inside WSL alone is not sufficient evidence.
- Restore only sanitized configuration files. Review `CONFIGURATION-MIGRATION.md`, back up existing files, and resolve destination path placeholders.
- Never copy or request that the user paste secrets into this package, logs, source files, or chat. Have the user enter credentials directly into the correct application/secret store.
- Keep Sonar analysis and Browse/audit tokens separate.
- Use the VS Code `askUser` tool before each proposed change outside the explicitly authorized replication plan. Do not ask for approval for routine read-only verification.
- Run mutating scripts only with explicit `-Apply`; review the plan first. Prefer the scripts' built-in `ShouldProcess` confirmations.

## Procedure

1. Run `Scripts/Get-WorkstationInventory.ps1` on the destination.
2. Run `Scripts/Compare-WorkstationInventory.ps1` against the source and destination reports.
3. Complete a package-by-package plan; record already-present, missing, newer, conflicts, and manual-only items.
4. Obtain approval for changes outside the authorized plan.
5. Install only approved missing packages using `Scripts/Install-RequiredPackages.ps1 -Apply` and a reviewed `PACKAGE-PLAN.csv`.
6. Restore reviewed configuration with `Scripts/Apply-PortableConfiguration.ps1 -Apply` and only approved rows in `CONFIGURATION-MAP.csv`.
7. Recreate accounts/tokens manually using `SECRET-RECONFIGURATION.md`.
8. Run `Scripts/Test-WorkstationPrerequisites.ps1` and complete `VERIFICATION-CHECKLIST.md`.
9. Build/test the repository and run Sonar analysis only when the existing service and credentials are confirmed available.
10. Produce a final report with passed, failed, skipped, and manual steps and supporting output. Never claim parity without evidence.
