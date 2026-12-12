# Changelog

## 2026-12-12 — Skill workflow and evidence helpers

- Updated `SKILL.md` to use the original Windows snapshot only once, keep per-plateau checkpoints separate,
  make dry-run restoration read-only, and require a restore plus independent verify after any Windows change.
- Added a user approval gate before every source-change batch.
- Added the user-facing report template and script reference guide.
- Added helpers for external run creation, display checkpoints, final repository inventory comparison,
  restore/verify evidence, non-focus-stealing window screenshots, report validation, and package parsing.
- Hardened `windows-display-state.ps1` save behaviour so it refuses to overwrite a snapshot unless
  `-OverwriteExisting` is explicitly supplied; added stricter snapshot validation and stable encoding for
  binary registry data.
- Retained schema-version-2 snapshot compatibility; new snapshots remain schema version 3.

## Validation note

The package contents and paths are checked during packaging. PowerShell parser checks and live Windows API,
registry, display-driver, and WinUI runtime tests must be run on a Windows machine; those integration tests
cannot be completed from this Linux build environment.
