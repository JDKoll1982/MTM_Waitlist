# Destination deployment runbook

1. Read the package, source inventory, destination guide, migration report, and credential checklist.
2. Run destination inventory and export a report before changing anything.
3. Compare by product identity and capability, not just display-name substring. Note duplicate installs, PATH precedence, architecture, and version constraints.
4. Mark each component suitable, missing, older, newer, conflicting, optional, or manual-only.
5. Present disruptive or out-of-plan changes with `askUser`; do not downgrade a newer compatible version automatically.
6. Apply only the explicitly approved install plan. Use the package-install helper with `-Apply` and approved rows; package IDs must be exact and version pins must be deliberate.
7. Restore sanitized configuration only after reviewing the file map. Back up existing files. Manually merge where necessary.
8. Enter secrets directly into the target applications or secret stores. Never paste tokens into prompts, scripts, logs, or package files.
9. Verify each component with the commands in the guide. Run repository build/tests and Sonar checks only when prerequisites and credentials are available.
10. Report all passed, failed, skipped, and manual tasks with evidence. Do not claim full parity if any required step remains unverified.

## Special conditions from the supplied inventory

- The destination is described as having Docker Desktop and SonarQube in WSL. Verify it, but do not replace or duplicate it.
- The Sonar scanner executes from Windows; verify Java is callable by that Windows process. Do not assume WSL Java satisfies this.
- Keep Sonar analysis token separate from the Browse/audit token.
- Preserve MySQL Server 8.0 compatibility; do not upgrade to 8.4.
- Recreate GitHub, DeepSeek, Context7, SonarQube, MySQL, and plant-network credentials manually as appropriate.
- The destination profile can differ from the source profile; never copy `C:\Users\jkoll\...` paths literally.
