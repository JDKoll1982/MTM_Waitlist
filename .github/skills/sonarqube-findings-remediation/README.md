# SonarQube Findings Remediation Skill

GitHub-ready agent skill package.

## Install

Copy `.github/skills/sonarqube-findings-remediation/` into the target repository's `.github/skills/` directory, or extract this ZIP at the repository root.

## Contents

- `SKILL.md` — end-to-end scan, triage, approval, remediation, validation, and re-analysis workflow.
- `scripts/Save-SonarQubeAuditToken.ps1` — securely prompts for a dedicated read-only User token and stores it with Windows DPAPI plus restrictive directory ACLs.
- Retrieval of issues, measures and Quality Gate status is done with `sonarqube-cli` (`sonar list issues`, `sonar quality-gate status`), authenticated once via `sonar auth login`. It reads a DPAPI-encrypted **User-type audit token** only for the least-privilege path held outside the repository.
- `references/sonarqube-web-api.md` — API/authentication and MQR notes.
- `references/mtm-waitlist-profile.md` — known MTM_Waitlist project and first-scan context.
- `references/remediation-playbook.md` — security, reliability, performance, WinUI, and database investigation checklists.
- `tests/Validate-SkillPackage.ps1` — dependency-free structural/safety validation.

## Important credential setup

The analysis credential used by the .NET scanner is separate from the read-only one, and it lives at a different path:

- Analysis token (scanner only): `%USERPROFILE%\Documents\SonarQube\MTM_Waitlist.token`, one line, read by `Invoke-SonarScan.ps1`.
- Audit token (least-privilege read): `%LOCALAPPDATA%\SonarQube\Secrets\MTM_Waitlist_Audit.dpapi`.
- `sonar` CLI credential: the Windows keychain, written by `sonar auth login`.

Create a separate **User-type token** for a user that has only `Browse` permission on `MTM_Waitlist`. Do not paste the token into chat or commit it. Run the included helper as the same Windows user who will read the project; it prompts securely and writes the DPAPI file:

```powershell
pwsh -NoProfile -File .\.github\skills\sonarqube-findings-remediation\scripts\Save-SonarQubeAuditToken.ps1
```

For the `sonarqube-cli` path, authenticate once. The token is read from standard input, so it never appears in the command line or in shell history:

```powershell
Get-Content "$env:USERPROFILE\Documents\SonarQube\MTM_Waitlist.token" |
    sonar auth login -s http://localhost:9000 --with-token
sonar auth status
```

Then retrieve findings:

```powershell
sonar list issues -p MTM_Waitlist
sonar quality-gate status -p MTM_Waitlist
```

On Windows PowerShell 5.1, use `powershell.exe` instead of `pwsh`.

## Validate package

```powershell
pwsh -NoProfile -File .\.github\skills\sonarqube-findings-remediation\tests\Validate-SkillPackage.ps1
```

The skill requires an IDE `askUser` interaction before every discrete code change. Retrieval through `sonar` or the audit token is read-only and makes no issue-state or configuration changes.
