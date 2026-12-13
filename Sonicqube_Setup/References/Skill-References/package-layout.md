# Replication package layout

The generated package belongs at repository root as `Sonicqube_Setup/`. Keep the exact spelling supplied by the user.

```text
Sonicqube_Setup/
├── README.md
├── SOURCE-ENVIRONMENT-INVENTORY.md
├── DESTINATION-SETUP-GUIDE.md
├── DESTINATION-AGENT-PROMPT.md
├── VERSION-COMPARISON.md
├── DOWNLOAD-VALIDATION-REPORT.md
├── DOWNLOAD-MANIFEST.csv
├── DOWNLOAD-MANIFEST.json
├── SECRET-RECONFIGURATION.md
├── CONFIGURATION-MIGRATION.md
├── VERIFICATION-CHECKLIST.md
├── SHA256SUMS.txt
├── PACKAGE-PLAN.csv
├── Installers/
│   └── README.md
├── Configuration/
│   ├── configuration-map.csv
│   ├── VSCode/
│   ├── Copilot/
│   ├── Serena/
│   ├── Git/
│   ├── PowerShell/
│   ├── WindowsTerminal/
│   └── Other/
├── Scripts/
├── References/
│   └── guides-workstation-dev-environment-inventory.md
├── Reports/
│   ├── Source/
│   └── Destination/
└── Logs/
    ├── SOURCE-INVENTORY-LOG.md
    └── DOWNLOAD-LOG.md
```

Do not create empty final deliverables. A report can document an unavailable item, but it must contain a meaningful status and explanation. Keep installer binaries separate from scripts and configuration. Generated reports should distinguish source evidence from destination verification.
