# Workstation Environment Replication

A GitHub Copilot skill for building a verified, portable Windows development-environment replication package.
It is installed in this repository at `.github/skills/workstation-environment-replication/`.

## Run

Ask the coding agent to use `workstation-environment-replication` to build the source-to-destination setup
package. The task output belongs in the repository-root folder `Sonicqube_Setup/`.

The source inventory is `docs/guides/guides-workstation-dev-environment-inventory.md`; it is a baseline dated
2026-12-13, not proof of the current live state. The agent must re-check the live workstation.

Before the first run, unblock the folder if it came from a downloaded archive:

```powershell
Get-ChildItem -Recurse -File .github/skills/workstation-environment-replication | Unblock-File
```

## Disposable lifecycle

This skill is intended for one-time use. Keep `Sonicqube_Setup/` after the task. Once the package is completed
and reviewed, `.github/skills/workstation-environment-replication/` can be removed without affecting the
resulting setup package.

## Safety model

- Source machine: inspect and download only. Never install, uninstall, upgrade, change PATH/registry/settings, or execute downloaded installers.
- Authorized writes: only the repository-root `Sonicqube_Setup/` output folder and files created by this skill within that folder.
- Downloads: official sources only; validate file identity, size, SHA-256, and signature where applicable.
- Credentials: never export secrets, authentication stores, session databases, or connection strings.
- Destination machine: inspect first; use explicit approval and `-Apply` switches before changing settings or installing software.
- Preserve the existing Docker/WSL/SonarQube arrangement. Do not install a second SonarQube instance or upgrade MySQL to 8.4.

See `SKILL.md` for the complete workflow and `references/` for checklists and technical guidance.

