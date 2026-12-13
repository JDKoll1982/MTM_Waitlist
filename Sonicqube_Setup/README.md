# Development workstation replication package

Built on **2026-12-13** from a live inspection of `JOHNSPC` (Windows 11 Home, user `johnk`) for the
**MTM_Waitlist** repository. Purpose: let an agent on a second Windows PC compare itself with that source, install
only what is missing, restore reviewed configuration, and prove the result.

## Start here

1. `DESTINATION-AGENT-PROMPT.md` — the ready-to-paste prompt for the destination agent.
2. `DESTINATION-SETUP-GUIDE.md` — phased, dependency-ordered installation with commands and failure modes.
3. `VERIFICATION-CHECKLIST.md` — Part A is what this package already proved; Part B is what the destination must.

## What is inside

| Path | Contents |
| --- | --- |
| `SOURCE-ENVIRONMENT-INVENTORY.md` | Live facts for this source: OS, features, toolchain, editors, agent config, database, Sonar, component classification, gaps |
| `VERSION-COMPARISON.md` | Baseline vs live source vs winget catalogue vs recommendation, with confidence |
| `DOWNLOAD-VALIDATION-REPORT.md` | Why no binaries are bundled, and the verified identity/version evidence for each component |
| `DOWNLOAD-MANIFEST.csv` / `.json` | One row per component: identity, source version, official page, validation status |
| `PACKAGE-PLAN.csv` | Install plan the destination owner approves row by row |
| `SECRET-RECONFIGURATION.md` | Every credential to recreate by hand, and where it belongs |
| `CONFIGURATION-MIGRATION.md` | The 8 sanitized templates, their targets, placeholders and merge rules |
| `Configuration/` | The exported templates plus `configuration-map.csv` (all rows unapproved) |
| `Scripts/` | Inventory, comparison, install, configuration, download and validation helpers |
| `References/` | The bundled source inventory plus the skill's technical references |
| `Reports/Source/` | The live inventory capture (`inventory.json`, `inventory.md`, `winget-export.json`) |
| `Reports/download-integrity-check.csv` | Integrity result: every row `Not applicable: package-manager entry` |
| `Logs/` | Inspection and download logs |
| `SHA256SUMS.txt` | Hash of every file in this package |
| `Downloads/` | Installers fetched with `winget download` on the destination (2026-12-13), one folder per package, with `INSTALL-ORDER.md` and its own `SHA256SUMS.txt`. Git-ignored — the binaries never enter history. |

## Status and known limitations

- **No installer binaries came with the source capture.** The owner chose references-only on 2026-12-13, so
  nothing was downloaded, hashed or signature-checked on `JOHNSPC`. Install through winget or the stated package
  manager. A later run **on the destination** added `Downloads/` with winget-verified installers so the same set
  can be rebuilt offline; `Downloads/INSTALL-ORDER.md` lists them in dependency order.
- **The reference inventory describes a different machine** (`MTMFG-161`/`jkoll`). It is bundled for context; this
  package's live facts win.
- **The source has real gaps** (no Java, MySQL 26.10/8.4 instead of 8.0, long paths disabled). They are recorded,
  not reproduced.
- **Nothing was installed, changed or executed on the source.** Only files inside this folder were written.
- Destination parity is unproven until `VERIFICATION-CHECKLIST.md` Part B is completed on that PC.

## Safety

Credentials, session stores, browser data and connection strings are excluded by design — see
`SECRET-RECONFIGURATION.md`. Do not add secrets to this folder. Do not commit it with installer binaries or
captured personal data.

