---
name: workstation-environment-replication
description: Inspect a Windows development workstation and build a self-contained, verified Sonicqube_Setup replication package for a second PC, including validated installer downloads, sanitized configuration exports, PowerShell automation, references, and a ready-to-run destination-agent prompt. Use for one-time workstation setup replication tasks.
disable-model-invocation: true
---

# Workstation Environment Replication

## Mission

Build a complete, accurate, portable package in the **repository root** at exactly `Sonicqube_Setup/`. The package must enable an AI agent on a second Windows PC to compare the destination with the source workstation, install only missing approved components, restore safe configuration, and verify the resulting development environment.

The source inventory is `docs/guides/guides-workstation-dev-environment-inventory.md` (tracked, canonical). This
skill bundles a byte-identical copy at `references/guides-workstation-dev-environment-inventory.md` as an offline
fallback, and `Initialize-ReplicationPackage.ps1` copies the tracked file whenever it exists. Read it completely
before beginning. Treat it as a point-in-time baseline dated 2026-12-13, not as live truth. Reinspect the source
workstation and document discrepancies.

If a script refuses to start because Windows will not run an unsigned script, the folder arrived from a downloaded
archive and carries mark-of-the-web: run `Get-ChildItem -Recurse -File | Unblock-File` in this skill folder once,
then retry.

## Required operating boundaries

### Source workstation — read and download only

Permitted without further approval:
- Read-only inventory of OS, hardware, runtimes, SDKs, applications, package managers, PATH, relevant non-secret environment variables, VS Code extensions/settings, Copilot/agent/MCP configuration, and repository tooling.
- Read configuration files for the purpose of producing sanitized copies.
- Create, update, and organize files strictly inside repository-root `Sonicqube_Setup/`.
- Download official installers into `Sonicqube_Setup/Installers/` for validation, because download-only validation is part of the requested task.
- Run read-only checks and parse/syntax validation on scripts created for this package.

Never on the source workstation:
- Run, launch, mount, install, or execute a downloaded installer or package.
- Install, remove, update, downgrade, or repair software.
- Change registry values, PATH, environment variables, OS features, Developer Mode, terminal profiles, application settings, or repository files outside `Sonicqube_Setup/`.
- Sign in, create tokens, or alter credentials.
- Copy secrets, private keys, authentication stores, browser data, session histories, or database connection strings.

Any proposed operation outside the explicit authorization above must be presented through the VS Code `askUser` tool before proceeding. Do not interrupt routine authorized inspection, package authoring, or installer downloads for approval.

### Destination workstation — compare before changing

The destination already has Docker Desktop and a local SonarQube service running in WSL. Preserve it. Never create a second SonarQube instance, replace its container, change its service configuration, or assume the Windows scanner can use Java installed only inside WSL.

Do not upgrade MySQL to 8.4. The supplied repository baseline calls for MySQL Server 8.0.

The destination agent must inventory first, classify each item as already suitable / missing / older / newer / conflict / manual setup, and install only approved missing components. Do not automatically downgrade newer software. Require explicit approval for disruptive changes and before each proposed change outside the approved replication plan. Use `askUser` as available in the agent host.

## Workflow

### 1. Read and reconcile the baseline

1. Read the entire bundled workstation inventory.
2. Inspect the current repository root and determine the actual location of `guides-workstation-dev-environment-inventory.md` if a live copy is present.
3. Run `scripts/Get-WorkstationInventory.ps1` from PowerShell 7, writing all output to `Sonicqube_Setup/Reports/Source/`.
4. Inspect live application registrations, executable resolution, package-manager output, SDKs/workloads, global tools, VS Code profile/extensions, and safe configuration metadata.
5. Record discrepancies from the bundled baseline, including changed versions, moved paths, duplicates, removed components, and newly discovered tooling.
6. Distinguish installed-and-used, installed-but-optional, repository-required, conditional, and machine-specific components. Do not assume that every installed workload is needed by the primary repository.

### 2. Create the package layout

Run `scripts/Initialize-ReplicationPackage.ps1` with the destination set to repository-root `Sonicqube_Setup`. It creates the working structure and copies this skill's reusable scripts, templates, the supplied source inventory, and technical references. Inspect the generated layout; do not overwrite pre-existing user files without review.

Required top-level deliverables:

- `README.md`
- `SOURCE-ENVIRONMENT-INVENTORY.md`
- `DESTINATION-SETUP-GUIDE.md`
- `DESTINATION-AGENT-PROMPT.md`
- `VERSION-COMPARISON.md`
- `DOWNLOAD-VALIDATION-REPORT.md`
- `DOWNLOAD-MANIFEST.csv`
- `DOWNLOAD-MANIFEST.json`
- `SECRET-RECONFIGURATION.md`
- `CONFIGURATION-MIGRATION.md`
- `VERIFICATION-CHECKLIST.md`
- `SHA256SUMS.txt`
- `PACKAGE-PLAN.csv` (the reviewed install plan `Install-RequiredPackages.ps1` consumes)
- `Installers/`, `Configuration/`, `Scripts/`, `References/`, `Reports/`, and `Logs/`

`Export-PortableConfiguration.ps1` also writes `Configuration/configuration-map.csv`, the reviewed row set
`Apply-PortableConfiguration.ps1` consumes.

The exact package layout is described in `references/package-layout.md`. Additional files are welcome when useful. Do not create empty files just to satisfy a checklist.

### 3. Inventory all relevant development tooling

Use the matrix in `references/inventory-matrix.md`. At minimum inspect:

- Windows edition/build/architecture, hardware, storage, Developer Mode, long paths, relevant optional features, WSL/Docker/Java status, PowerShell versions/profiles, Windows Terminal, PATH, and relevant safe environment variables.
- .NET SDKs, workloads, runtime packs, Visual Studio editions/instances/workloads/components, Windows SDK/app development tools, LocalDB, and .NET global/local tools.
- Git, GitHub CLI, PowerShell 7, Node.js/NVM/npm, Python/Python Install Manager/pip packages, uv/uvx/tools, Pandoc, Typst, MySQL components, terminal and editor tools.
- VS Code version/profiles/extensions and local VSIX packages; user settings, keybindings, MCP files, workspace settings/tasks/launch/extensions recommendations, and snippets where present.
- Copilot CLI, agent models/subagents, plugins/marketplaces, user/repository MCP servers, hooks, Spec Kit/Companion, Serena, and supporting runtimes.
- Repository build/test/documentation/diagram/PDF scripts, manifests, hooks, skills, and configuration dependencies.

Avoid printing or exporting credentials. Environment-variable inventory should record names and only safe allowlisted values; redact variables whose names or values look credential-like. Never call commands such as `gh auth token`, read secret stores, dump process environments, or inspect browser credential stores.

### 4. Export safe configuration

Run `scripts/Export-PortableConfiguration.ps1` with output under `Sonicqube_Setup/Configuration/`. Review every exported file and its generated `configuration-map.csv`.

Default allowlist includes VS Code user `settings.json`, `keybindings.json`, and `mcp.json` when present; Copilot CLI `settings.json`, `config.json`, and `mcp-config.json`; Serena configuration; safe Git config; and Windows Terminal settings. PowerShell profiles and other executable startup scripts are excluded unless the user expressly authorizes them.

Sanitize recursively:
- Secret-like property names and values (password, token, API key, secret, authorization, credential, private key, connection string, cookie, client secret, etc.).
- Recognizable bearer/API token patterns and URLs containing userinfo or sensitive query parameters.
- Source-profile absolute paths; replace them with explicit placeholders such as `__USERPROFILE__`, `__APPDATA__`, and `__LOCALAPPDATA__` and map them for destination resolution.

Keep non-secret environment-variable/input references (for example `${input:CONTEXT7_API_KEY}`) when they are references rather than literal secrets. Record all redactions and omitted files in `SECRET-RECONFIGURATION.md`. Do not copy `session-store.db`, `workspaceStorage`, `History`, `globalStorage`, VS Code secret storage, browser profiles, credential stores, caches, or repository `appsettings.json` connection details.

Do not claim a sanitized copy is a byte-for-byte backup. Retain only what is safe and portable. Explain manual destination setup and the precise UI/secret-storage location for each credential.

### 5. Validate actual installer downloads

For every feasible installable component, research the vendor's official distribution page and determine the exact installed version, product identity, architecture, package identifier, and official download endpoint. Record the event date/source-check date where release pages are time-sensitive. Use current web research or the vendor site directly to confirm the currently published distribution URL, version, and release notes; do not rely on remembered URLs. Prefer official vendor websites, Microsoft sources, official GitHub releases, or verified package-manager sources. Consult `references/installer-validation.md`.

Download the actual installer into `Sonicqube_Setup/Installers/` using `scripts/Save-ValidatedInstaller.ps1`. The script must only download and inspect; it must never execute the file. For each file:
- Validate HTTPS and the approved source/final download host.
- Record the official page and direct URL when it is safe to disclose (redact signed/query URLs containing credentials or expiring signatures).
- Check non-zero/plausible file size and file signature/magic bytes; reject HTML/login/error pages.
- Record product/file version when readable, architecture when verifiable, SHA-256, digital-signature status, publisher, download date, and validation outcome.
- Distinguish “download succeeded” from “identity/version/signature validated”.
- Compare downloaded version to the live installed version. If exact version is unavailable, document the nearest official alternative and do not claim parity.

For packages installed by winget/npm/uv/dotnet or other package managers, document the exact package ID, official source, install command, and version pinning capability. Use download-only package-manager operations only where supported and understood. Do not run install commands on the source machine. Do not fabricate a direct download URL when the package manager owns the distribution.

Use `scripts/Test-DownloadIntegrity.ps1` after downloads. Use `scripts/Export-ReplicationManifests.ps1` after documentation and downloads are complete to generate the JSON manifest and final package SHA-256 list. Never run installers, even to inspect metadata. Authenticode inspection is permitted; launching the file is not.

If the size, legal terms, network restrictions, or lack of an official installer prevents a download, mark it unavailable and retain the official download page and a specific reason.

### 6. Create the destination automation kit

Copy the skill's PowerShell scripts into `Sonicqube_Setup/Scripts/`. Tailor only via parameters or documented templates; avoid hardcoding the source account name or machine paths.

Scripts must support safe dry runs and clear logging. The destination-facing helpers are documented in `references/scripts-guide.md`. `Install-RequiredPackages.ps1` must require `-Apply` and an approved package-plan row, use exact package IDs, detect existing installs conservatively, and refuse ambiguous detection rather than reinstalling. `Apply-PortableConfiguration.ps1` must require `-Apply`, respect approved rows in `configuration-map.csv`, create backups before replacing files, resolve destination placeholders, and use `ShouldProcess`/confirmation. Read-only inventory and validation scripts must not mutate machine configuration.

Validate script syntax with `scripts/Test-SkillScripts.ps1` on a machine with PowerShell 7. If PowerShell is not available in the current execution environment, state that syntax validation was not run here and provide the exact destination validation command; do not pretend a static text review is a parser test.

### 7. Write the documentation

Produce detailed, self-contained documents:

- `SOURCE-ENVIRONMENT-INVENTORY.md`: live facts, exact versions/paths/evidence, category and requirement status, and baseline discrepancies.
- `DESTINATION-SETUP-GUIDE.md`: phased dependency-aware installation; what/why/required status/version/install method/validated link/command/dependencies/config/PATH/verification/failure modes/restart needs for each item.
- `VERSION-COMPARISON.md`: baseline vs live source vs installer version vs recommended destination; show mismatch and confidence.
- `DOWNLOAD-VALIDATION-REPORT.md`: per-download evidence; successful, failed, unavailable, or partial checks.
- `SECRET-RECONFIGURATION.md`: credentials excluded, manual recreation location, token scope/type distinction, and verification without disclosing values.
- `CONFIGURATION-MIGRATION.md`: each exported file, target path, placeholder changes, dependencies, redactions, backup/merge instructions, and manual follow-up.
- `VERIFICATION-CHECKLIST.md`: source package validation and destination final checks, with explicit pass/fail/not-run states.
- `DESTINATION-AGENT-PROMPT.md`: complete ready-to-paste prompt for the second PC agent.
- `README.md`: package navigation, assumptions, quick start, status, and known limitations.

The destination-agent prompt must say:
1. Read the whole package and bundled references before changes.
2. Inventory the destination first and compare versions/features.
3. Reuse suitable existing installs and report conflicts.
4. Install only missing, approved components.
5. Preserve Docker Desktop, WSL, and the existing SonarQube deployment.
6. Do not install a second SonarQube server and do not upgrade MySQL to 8.4.
7. Ensure the Java runtime is callable from the Windows process launching the scanner, and verify the scanner's actual runtime requirement.
8. Recreate credentials manually; keep the analysis token separate from the Browse/audit token.
9. Restore safe configuration using destination paths and backups.
10. Verify MCPs, hooks, extensions, build, tests, and Sonar scan where credentials and environment permit.
11. Use `askUser` before each proposed change outside the explicit authorized plan; do not ask for routine read-only checks.
12. Report successful, failed, skipped, and manual steps with evidence.

### 8. SonarQube and database-specific handling

Follow the supplied source inventory as the baseline, but re-check the repository and destination live state. Destination checks include:
- Docker Desktop and WSL are already installed and the existing local SonarQube server is preserved.
- Windows can reach `http://localhost:9000`.
- `java -version` works in Windows PowerShell and meets the current scanner requirement; do not infer that WSL's Java is visible to Windows.
- `dotnet-sonarscanner` and `dotnet-coverage` are present and appropriate.
- SonarLint is installed and connected to the destination's locally configured connection ID.
- Analysis and Browse/audit tokens are separate and stored by the documented secure helpers/locations.
- MySQL Server remains on supported 8.0 branch; never accept an automatic upgrade to 8.4.

Do not generate tokens or change server settings. Ask the user to create and enter secrets directly into the proper application/secret store.

### 9. Final quality gate

Before reporting completion:
- Compare live source inventory with the supplied baseline.
- Confirm each claimed installed version has live evidence.
- Confirm every installer listed as downloaded exists, is non-empty, and has a hash.
- Confirm validation status accurately reflects signature/version uncertainty.
- Confirm no installer was executed.
- Confirm every copied config was sanitized and mapped to a destination.
- Confirm no credential/session/cache artifacts were copied.
- Confirm scripts use safe defaults and explicit apply switches.
- Parse all scripts if PowerShell is available.
- Confirm all required Markdown, manifests, scripts, and references exist and contain substantive content.
- Confirm relative links and paths resolve within `Sonicqube_Setup/`.
- Report incomplete downloads, unsupported versions, unknowns, and untested steps honestly.

The package is complete only when the evidence and documentation are complete—not merely when files exist.

## Required final response

Summarize the exact output path, live inventory coverage, installer attempts/passes/failures/unavailable items, configuration files exported/redacted, scripts authored/validated, baseline discrepancies, manual credential steps, and all limitations. Do not claim full parity or successful execution when it has not been verified.
