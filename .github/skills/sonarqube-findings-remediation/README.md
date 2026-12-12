# SonarQube Findings Remediation Skill

GitHub-ready agent skill package.

## Install

Copy `.github/skills/sonarqube-findings-remediation/` into the target repository's `.github/skills/` directory, or extract this ZIP at the repository root.

## Contents

- `SKILL.md` — end-to-end scan, triage, approval, remediation, validation, and re-analysis workflow.
- `scripts/Save-SonarQubeAuditToken.ps1` — securely prompts for a dedicated read-only User token and stores it with Windows DPAPI plus restrictive directory ACLs.
- `scripts/Export-SonarQubeFindings.ps1` — read-only PowerShell exporter for issues, project measures, and Quality Gate status. It reads a DPAPI-encrypted **User-type audit token** from outside the repository.
- `references/sonarqube-web-api.md` — API/authentication and MQR notes.
- `references/mtm-waitlist-profile.md` — known MTM_Waitlist project and first-scan context.
- `references/remediation-playbook.md` — security, reliability, performance, WinUI, and database investigation checklists.
- `tests/Validate-SkillPackage.ps1` — dependency-free structural/safety validation.

## Important credential setup

The existing `MTM_Waitlist_Local.dpapi` credential discussed during setup is a **Project Analysis token** used by the .NET scanner. The exporter defaults to a separate file:

`%LOCALAPPDATA%\SonarQube\Secrets\MTM_Waitlist_Audit.dpapi`

Create a separate **User-type token** for a user that has only `Browse` permission on `MTM_Waitlist`. Do not paste the token into chat or commit it. API access is read-only. Run the included helper as the same Windows user who will run the exporter:

```powershell
pwsh -NoProfile -File .\.github\skills\sonarqube-findings-remediation\scripts\Save-SonarQubeAuditToken.ps1
```


Then run the exporter:

```powershell
pwsh -NoProfile -File .\.github\skills\sonarqube-findings-remediation\scripts\Export-SonarQubeFindings.ps1
```

On Windows PowerShell 5.1, use `powershell.exe` instead of `pwsh`.

## Validate package

```powershell
pwsh -NoProfile -File .\.github\skills\sonarqube-findings-remediation\tests\Validate-SkillPackage.ps1
```

The skill requires an IDE `askUser` interaction before every discrete code change. The exporter itself is read-only and makes no issue-state or configuration changes.
