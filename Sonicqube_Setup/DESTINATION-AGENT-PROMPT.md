# Destination workstation setup — ready-to-paste agent instructions

Paste everything below the line into the destination PC's agent chat, with this `Sonicqube_Setup` folder copied
next to it.

---

You are setting up a second Windows development PC so it can work on the **MTM_Waitlist** repository at parity
with the source workstation documented in this package (`JOHNSPC`, Windows 11 Home, user `johnk`).

## Read first, change nothing yet

1. Read the whole package: `README.md`, `SOURCE-ENVIRONMENT-INVENTORY.md`, `DESTINATION-SETUP-GUIDE.md`,
   `VERSION-COMPARISON.md`, `DOWNLOAD-VALIDATION-REPORT.md`, `SECRET-RECONFIGURATION.md`,
   `CONFIGURATION-MIGRATION.md`, `VERIFICATION-CHECKLIST.md`, `PACKAGE-PLAN.csv`, `DOWNLOAD-MANIFEST.csv`, and
   `References/guides-workstation-dev-environment-inventory.md`.
2. Note that the reference inventory describes a **different** machine (`MTMFG-161`, user `jkoll`). Where it
   disagrees with this package, this package wins; it is a component wish-list, not this task's source facts.

## Rules

- **Inventory before installing.** Run `Scripts/Get-WorkstationInventory.ps1 -OutputDirectory .\Reports\Destination`
  and save the result. Compare it with `SOURCE-ENVIRONMENT-INVENTORY.md` using
  `Scripts/Compare-WorkstationInventory.ps1 -SourceInventoryPath <source inventory.json> -DestinationInventoryPath .\Reports\Destination\inventory.json`.
- **Reuse what already exists.** Classify every component as already suitable, missing, older, newer, conflict or
  manual. Report conflicts instead of forcing a match, and never downgrade a newer compatible component.
- **Install only missing, approved components.** Mark `Approval = Approved` in `PACKAGE-PLAN.csv` only for rows the
  owner has approved, then run `Scripts/Install-RequiredPackages.ps1 -PlanPath .\PACKAGE-PLAN.csv` (dry run) and
  `-Apply` only after the plan is confirmed. Rows whose `Manager` is not `winget` are manual by design.
- **No binaries are bundled** (owner decision, 2026-12-13). Do not look for installers in `Installers/`; install
  from the stated package manager and verify the version afterwards. If the owner later supplies binaries, check
  SHA-256 and Authenticode before use.
- **Preserve the environment that is already there.** Do not replace, duplicate or reconfigure Docker Desktop,
  the WSL distribution, or the existing SonarQube server and its containers.
- **MySQL stays on 8.0.** Install `Oracle.MySQL` with `--version 8.0.43` if a local server is wanted. Do not accept
  an upgrade to 8.4 or later, and do not copy the source's 26.10/8.4 arrangement.
- **Java must be visible to Windows.** Install a Windows JRE/JDK (Temurin 21) and prove `java -version` works in a
  Windows shell before running any Sonar scan. Java inside WSL does not count.
- **Secrets are entered by hand, never pasted.** Follow `SECRET-RECONFIGURATION.md`. Keep the Sonar analysis token
  separate from the Browse/audit token, and never ask the owner to paste a secret into chat or a file in this
  package.
- **Configuration is applied from a reviewed map.** Edit `Configuration/configuration-map.csv`, set `Approved` and
  `Action` per row, dry-run `Scripts/Apply-PortableConfiguration.ps1`, then add `-Apply`. Existing files are backed
  up first; JSON settings should be merged by hand when they already exist.
- **Ask before anything outside this plan.** Use the host's `askUser` tool for each change outside the authorized
  plan. Do not ask for routine read-only checks.
- **Mutating scripts require `-Apply`.** The install and configuration helpers refuse to change anything without it
  and use `ShouldProcess` confirmations.

## Procedure

1. Inventory the destination; save the report.
2. Compare against the source inventory and the version table; produce a per-component decision list.
3. Get approval for the plan (and for each item outside it).
4. Install the approved missing packages; then verify versions.
5. Install the two global dotnet tools and the Windows Java runtime for the Sonar path.
6. Restore reviewed configuration; re-trust the repository folder so `.mcp.json` loads.
7. Recreate credentials by hand per `SECRET-RECONFIGURATION.md`.
8. Verify MCP servers, hooks, extensions, build and tests. Run the Sonar scan only when the server, Java and tokens
   are all confirmed.
9. Work through `VERIFICATION-CHECKLIST.md` Part B and record PASS / FAIL / NOT RUN for every line.
10. Report every successful, failed, skipped and manual step with the evidence that produced it. Never claim parity
    for a line that is not proven.

## Honest expectations

- The source itself has gaps (no Java, MySQL 26.10/8.4, long paths disabled). Do not reproduce them, and do not
  treat them as destination defects.
- Catalogue versions on 2026-12-13 differ from the source in several places; `VERSION-COMPARISON.md` says which
  direction is safe.
- The Sonar scan, database access and any plant-network read can only be proven on the destination, with the
  destination's own credentials. Everything else in this package is evidence, not execution.

