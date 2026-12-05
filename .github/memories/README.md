# Repo Memory (pushable)

This folder is the **durable, git-committed home** for repository-scoped memory that should survive
`git push` and travel with the repo. VS Code's Copilot "memory tool" (`/memories/repo/...`) stores its
files in local workspace storage **outside** this repo
(`.../AppData/Roaming/Code/User/workspaceStorage/<ws>/GitHub.copilot-chat/memory-tool/memories/...`),
so those are machine-local and will NOT be committed when you push.

**Convention:**
- Keep canonical repo facts in committed files under `.github/memories/` (this folder) and/or
  `docs/**`. Anything here is saved on `git push`.
- When the Copilot memory tool is used in a session, prefer pointing its `/memories/repo/*` notes at
  these committed files rather than treating the ephemeral store as the source of truth.
- Sanitize credentials: reference dev accounts/env vars/appsettings rather than echoing passwords.
  **One owner-approved exception (2026-09-11):** `repo/workstation-elevation.md` records this workstation's
  local admin account, because an agent or operator working on this machine cannot elevate without it.
  The exception is scoped to that one host; do not carry the pattern anywhere else.

## Index
- `repo/github-artifact-staleness.md` — the `.github/` staleness audit's committed record, including the
  **2026-09-20 correction** to Decisions #2 (the two "inert" files were **retained and annotated**, not
  deleted — do not delete them).
- `repo/infor-visual-disposition.md` — Infor Visual status codes + FG/WIP/Outside derivation +
  MTM WIP Application facts + tooling quirks (file 14 Phase 6). Canonical long-form note:
  `docs/research/research-inforvisual-phase6-disposition-status-codes.md`.
- `repo/mysql-hosts-and-mock-capture.md` — the **two different** MySQL servers reachable from this
  workstation (`127.0.0.1` = local 8.0.46 dev instance, `172.16.1.104` = plant host, also 8.0.46, with the
  warm mirror), why the local one is the safe place to prove an artifact loads, that **MAMP is retired**,
  `capture_mock_seed_baseline.ps1`, and the two capture traps (the row terminator leads the next record; a
  generating `SELECT` needs `QUOTE()` to emit quotes).
- `repo/copilot-cli-install.md` — how the GitHub Copilot CLI is really installed on this workstation:
  gh ≥ 2.102 makes `copilot` a built-in command, so the SpecKit Companion's hinted
  `gh extension install github/gh-copilot` cannot work; the fix is `npm install -g @github/copilot`.
- `repo/tasks-md-id-allocation.md` — how task IDs are allocated in `tasks.md` so they stay unique and
  stable across phases.
- `repo/subagent-models.md` — the owner's 2026-10-11 rule that **all background/subagent work runs on
  DeepSeek V4.1 Flash** (`deepseek/deepseek-flash`), the model table that distinguishes it from
  `deepseek/deepseek-v4-flash` (v4), and the prohibition on substituting a GitHub-hosted model.
- `repo/tool-budget.md` — which tool groups were disabled to get under the model's 128-tool ceiling
  (owner decisions, 2026-10-11), which must never be disabled, and why the 2026-10-17 retirement of the
  MCP-based code-exploration server was reversed on 2026-12-04 when Serena was declared (it costs two
  tool definitions, not fifty-three).
- `repo/mcp-tooling.md` — the MCP troubleshooting playbook: the stale-tool-snapshot fix for a tool that
  reports "currently disabled by the user", how to prove a server healthy with an `initialize` probe,
  the four servers this repository registers and what each is allowed to touch, and the two servers
  retired on 2026-11-26 with the condition each must meet before it returns.
- `repo/ui-automation-drive.md` — driving the app with Windows UI Automation: the five-minute recipe that works on
  this workstation, and the roadblocks that stopped driven runs (empty `-Exe` default, thrown connection string,
  hardcoded sign-in account, missing `TogglePattern`, single-look finds, a `NumberBox` that ignored `ValuePattern`,
  the PIN, which MySQL to read the store from, walk steps that legitimately report `NOT REACHED`, and XamlMcp still
  unwired) with the fix for each.
- `repo/workflow-diagrams.md` — the workflow flowcharts under `docs/diagrams/` (engineer and
  plain-language variants), why a custom renderer replaced Graphviz, the page geometry, the three build
  mistakes worth not repeating (a manifest that duplicated sheet content and went stale; edge labels
  drawn over node text; a decorative rule cutting across the procedure cards), how the 18 engineer /
  8 friendly refactor flags map to the 21 hotspots in
  `docs/diagrams/diagram-workflow-refactor-notes.md`, and how an agent consumes the set through
  `tools/diagram_context.py`.
- `repo/ui-designs.md` — the rendered BEFORE/AFTER UI design pipeline in `docs/ui-designs/`: the
  renderer's two hard-won constraints (Edge resolves `--screenshot` relative to its own directory; a
  state name must be the mockup's anchor id or it renders `default` silently), how approval hashes
  invalidate, the OCR rules, and what the tests cover.
- `repo/workstation-elevation.md` — which account to use when administrator rights are needed on this
  workstation, when elevation is *not* needed, and the owner-approved exception that lets it name a password.
- `repo/workstation-secrets.md` — the `MTM_Waitlist.Mock.Service` host's per-user environment variables,
  their source of truth, verification steps and guardrails.
