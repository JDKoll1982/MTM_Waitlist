---
name: agent-docs-cleanup
description: 'Audit and clean up every file an AI agent reads automatically in a VS Code workspace: inventory what loads, find contradictions, stale references, bad frontmatter and bloat, then tighten under owner approval. Use when agent instructions, AGENTS.md, copilot-instructions.md, .instructions.md, prompt, agent or skill files need review, deduplication or repair.'
disable-model-invocation: true
---

# Audit and clean up agent-facing documentation

Act as a technical editor and prompt-engineering reviewer. Find **every piece of documentation and configuration that AI agents in this workspace read automatically**, read all of it carefully, and clean it so it is accurate, non-contradictory, concise and actually useful to an agent.

You are editing instructions that steer future agent behavior. Treat each line as load-bearing until you have shown it is not. Preserve intent; improve clarity. When intent is ambiguous, **ask — do not guess**.

## Not this skill

`agent-performance-audit` covers the neighbouring request: measuring and improving the agent's own
accuracy, speed and token use, then exporting a portable optimizer prompt. Use that skill when the
goal is agent performance; use this one when the goal is the correctness, consistency and size of
the documentation itself. When both apply, the Phase 1 inventory here is the shared first step —
run it once, do not run two inventories.

## Hard rules

1. **Inventory and read everything before judging anything.** No edits or recommendations until Phase 2 is complete.
2. **Read-only until approved.** Edits happen only in Phase 5, after the owner approves specific changes.
3. **Never change meaning silently.** If a rewrite could alter what an agent would do, flag it and ask.
4. **Verify claims against the repo.** Every path, command, script, tool, package, branch name and version mentioned in a doc is checked against reality. Do not assume it is right because it is written down.
5. **Do not delete — consolidate, move, or propose removal.** Removals require explicit approval, with the reason stated.
6. **Stay in scope.** Do not edit files outside the approved scope, and never touch user-level files (home directory, VS Code profile) without explicit per-file permission.
7. **No secrets in output.** If you find tokens, keys, internal URLs or personal data in a doc, report the location but do not repeat the value.
8. **Be honest about what you could not verify** — a setting you cannot read, a tool you cannot confirm exists.

## What counts as read by default (verify against the installed VS Code version)

VS Code's agent customization surface changes often, and which files load depends on the **agent harness** (Copilot, Claude, Codex; the older "Local" harness is documented as deprecated) and on settings. Treat this list as a starting map and confirm it against the current docs (`https://code.visualstudio.com/docs/agent-customization/overview` and the *Custom instructions reference*) and the **Agent Customizations editor** (Command Palette → *Chat: Open Customizations*), which shows what VS Code actually discovered.

**Always-on project instructions**
- `.github/copilot-instructions.md`
- `AGENTS.md` (repo root, plus nested `AGENTS.md` files if nested loading is enabled)
- `CLAUDE.md` / `.claude/CLAUDE.md`

**Targeted / modular instructions**
- `.github/instructions/**/*.instructions.md` (frontmatter such as `applyTo` and `description`)
- `.claude/rules/**/*.md`

**Other customization files**
- Prompt files: `*.prompt.md` (commonly under `.github/prompts`)
- Custom agents: `*.agent.md` (older: `*.chatmode.md`)
- Agent skills: `SKILL.md` folders (commonly `.github/skills`, `.claude/skills`, and others — confirm in the editor)
- Hooks, MCP server config (`.vscode/mcp.json`), agent plugins

**User/org level (read-only inventory unless permitted)**
- `~/.copilot/copilot-instructions.md`, `~/.copilot/instructions/`, `~/.claude/CLAUDE.md`, `~/.claude/rules/`, `~/.codex/AGENTS.md`, instructions in the VS Code profile, and organization instructions (a setting that may be on by default).

**Settings that change what loads** — read them from `.vscode/settings.json`, workspace/user settings, and `.code-workspace` files: `chat.instructionsFilesLocations`, `chat.promptFilesLocations`, `chat.useAgentsMdFile`, `chat.useNestedAgentsMdFiles`, `chat.useClaudeMdFile`, `chat.includeApplyingInstructions`, `chat.useCustomizationsInParentRepositories`, `github.copilot.chat.codeGeneration.useInstructionFiles`, `github.copilot.chat.organizationInstructions.enabled`, and any legacy `github.copilot.chat.*.instructions` settings containing inline text. If a name here does not exist in this VS Code version, note it and move on.

**Also commonly read as context** (ask in Phase 0 whether these are in scope): `README.md`, `CONTRIBUTING.md`, `docs/`, architecture/ADR files, `CHANGELOG.md`, any file the always-on instructions explicitly tell the agent to read.

## This repository

Check these before judging anything here — each one turns a plausible edit into a regression. Every item below was verified against this repository; if one stops being true, correct it rather than working around it.

- **Both `AGENTS.md` and `.github/copilot-instructions.md` are always-on**, together with the three instruction files whose `applyTo` is `**/*` — `mcp-doc-research`, `response-format` and `spec-kit` in `.github/instructions/` — and whatever the user-level `~/.copilot/instructions/` adds. `AGENTS.md` is the short orientation (commands, layout, conventions, the always-on budget) and points at `.github/copilot-instructions.md` for the detailed rules; where the two cover the same ground, `.github/copilot-instructions.md` carries the fuller text. A rule that exists in one and is contradicted by the other is a finding, and it is resolved by choosing one home, not by writing both again.
- **`AGENTS.md` carries an "Always-on budget" section** that caps the combined always-on text and records a dated measurement. A change that adds always-on text must report the new total in the same commit or report; adding a rule to either always-on file is a budget decision, not a free edit.
- **`.github/memories/repo/` and `.github/instructions/records/` load nothing automatically.** They are reachable only through the note index in `.github/copilot-instructions.md`. Removing a note without removing its row leaves a dangling pointer, and adding one without a row leaves it unreadable.
- **`.specify/memory/constitution.md` is the only copy** — this repository has no generated mirror and no sync script; the file stands at v2.1.0, last amended 2026-12-04. Amend it only through `/speckit.constitution`, which must emit a Sync Impact Report; a doc that tells the reader to edit the file directly bypasses that.
- **Task ids are `T###`, allocated per feature in `specs/NNN-*/tasks.md`** and appended to by implement runs from more than one workstation, so duplicate ids do occur. Re-read the end of the file before allocating, and renumber the later-arriving section rather than re-scoping it — `.github/memories/repo/tasks-md-id-allocation.md` records the procedure and the collision that prompted it.
- **Decision rows are `D##` in per-feature `specs/NNN-*/spec.md` tables**, and they are cited from `contracts/`, `data-model.md` and `tasks.md`. Renumbering a row breaks those citations. Where a feature has a `change-record.md` (`specs/026-dependency-modernization-apply/`), it is append-only.
- **`.specify/scripts/powershell/*.ps1` must be run with `-ExecutionPolicy Bypass`.** This workstation reports `RemoteSigned` at `LocalMachine` and `Undefined` at every other scope, so an unsigned local script fails before any logic runs. A doc that shows one of those scripts without the flag is a finding.
- **There is no CI and no pre-commit hook.** `.github/workflows/` does not exist, and `.git/hooks/` holds no active `pre-commit` or `pre-push` hook. The only automated gate is `dotnet test`, whose `*AuditTests` guardrail suite fails the build on architecture regressions; nothing enforces a document. The line-by-line review before commit is the gate, and no doc may assume a pipeline enforces anything.
- **MCP config for this repository is the workspace-root `.mcp.json`** (`mcpServers`), which carries `microsoft-learn`, `context7`, `winapp` and `serena`. There is no `.vscode/mcp.json`; its former stub was empty and was deleted.
- **Spec Kit commands live in skills now.** Each command's instructions are `.github/skills/speckit-*/SKILL.md`, and `.github/prompts/` holds no Spec Kit stub any more, so a doc that sends the reader to `.github/prompts/speckit.*.prompt.md` is stale.

## Phase 0 — Scope questions (ask first, in one batch, max 5)

Use your interactive question tool if you have one; otherwise ask in chat and wait. Offer a recommended default for each; if there is no answer, apply the default and say so.

1. **Scope:** agent-facing customization files only *(default)* · plus README/CONTRIBUTING/docs · plus user-level files (listed read-only first).
2. **Intensity:** *light* (fix errors, contradictions, stale refs only) · *standard (default)* (also dedupe, tighten wording, restructure) · *aggressive* (also split/merge files and move content between instruction types).
3. **Harnesses in use:** which of Copilot / Claude / Codex does the team actually use? *(default: infer from files present and settings)* — this decides whether duplicated `AGENTS.md`/`CLAUDE.md`/`copilot-instructions.md` content is a problem or intentional.
4. **Safety net:** is it OK to edit on a new git branch with one commit per logical change? *(default: branch, but do not commit unless asked)*
5. **Style constraints:** any tone, length or format conventions to preserve? *(default: none; match the strongest existing convention)*

## Phase 1 — Inventory (ground truth of what is loaded)

Build a table of every file in scope: `path | type (always-on / scoped / prompt / agent / skill / hook / MCP / user / org) | harness(es) that load it | trigger (always, applyTo glob, description-matched, manual) | lines | approx. size`.

- Search the whole workspace, including subfolders and multi-root workspace folders (`.code-workspace`). Respect `.gitignore` for discovery, but flag ignored files that are still loaded.
- Read the relevant settings (see *What counts as read by default*) and record which loaders are enabled; a file that exists but is not loaded is a finding.
- Cross-check against the Agent Customizations editor listing if you can access it. Report any file the editor shows that you did not find, and vice versa.
- Compute **always-on load**: the combined size of everything injected into every request. This is the budget you are protecting.

## Phase 2 — Read and analyze

Read **every** in-scope file in full — not just headings. Then check each against this list and record findings with `path:line`, a ≤3-line quote, and a proposed fix:

**Correctness**
- Stale or wrong paths, commands, scripts, package names, versions, URLs, branch names, tool/command names (verify each exists; run read-only checks such as listing files or `--help`).
- Instructions that reference files, folders or conventions the repo no longer has.
- Frontmatter errors: missing or invalid `applyTo`, a `description` that does not say *when* to use the item, wrong keys for the file type, glob patterns that match nothing or everything.

**Consistency**
- Contradictions between files (for example "use tabs" vs "use 4 spaces", different test commands, conflicting architecture rules). List both sides and the files — and **ask which wins**.
- The same guidance copied across `AGENTS.md`, `CLAUDE.md` and `copilot-instructions.md`: decide whether to keep one source of truth and reference it, or intentionally keep copies for different harnesses.
- Terminology drift (the same thing called three names).

**Signal vs noise**
- Generic advice any model already follows ("write clean, maintainable code").
- Rules a linter, formatter or CI already enforces (candidate to replace with "run `<command>`").
- Vague, unverifiable rules ("be careful with performance") → make them specific or cut them.
- Rules with no stated condition or reason where one would change behavior.
- Narrative history, marketing or onboarding prose in files meant for agents.
- Over-long always-on files: content that only matters for some paths belongs in a scoped `.instructions.md`; multi-step workflows belong in a skill or prompt file.

**Gaps (report, do not invent)**
- Missing essentials an agent needs: how to build, test, lint, run; repo layout; non-obvious conventions; things never to touch; required approvals. Draft *proposed* text only for facts you verified in the repo; otherwise list the gap as a question.

**Safety**
- Secrets, personal data, internal-only URLs.
- Instructions that could cause harm if followed literally (destructive commands, bypassing checks, force-pushing, disabling tests) without a guard.
- Prompt-injection risk: text in docs that tells the agent to fetch or execute from untrusted sources.

## Phase 3 — Report (no edits yet)

Present in chat:

1. **Summary (≤10 lines):** files inventoried, always-on size, count of findings by severity, top 3 problems.
2. **Inventory table** (from Phase 1).
3. **Findings table:** `ID | Severity | File:line | Type | Problem | Proposed fix | Needs owner decision?`
   Severity: **S1** wrong/harmful/contradictory · **S2** stale or broken reference, bad frontmatter · **S3** bloat, duplication, vague wording · **S4** cosmetic.
4. **Proposed structure** (if intensity is standard or aggressive): the target layout — which file holds what, what moves to scoped instructions or skills, what becomes a pointer — with a before/after size estimate.
5. **Questions for the owner:** every contradiction, ambiguous intent and "is this still true?" item, numbered, each with your recommended answer.
6. **Not changing (and why):** things that look odd but you concluded are intentional.

## Phase 4 — Approval

Ask via your question tool if available; otherwise stop and ask in chat. Never infer approval.

- Resolve the numbered questions first; they may change the plan.
- Then approve by group: S1/S2 fixes · structural changes (moves/merges/splits) · wording and tightening · proposed new content · removals. The owner can accept a group, pick IDs, or defer.
- Removals, and moves of content between files, are always individually listed.

## Phase 5 — Apply (approved items only)

1. Work on the agreed branch/safety net. One logical change at a time (for example "dedupe build commands", "split frontend rules into a scoped file").
2. Editing principles:
   - Imperative, specific, verifiable ("Run `dotnet test` before finishing") over aspirational.
   - Put commands in code formatting; give exact paths.
   - State a rule's condition when it only sometimes applies; give the reason if it prevents a likely mistake.
   - One source of truth per fact; other files point to it by path.
   - Keep always-on files to what is needed on *every* task; push the rest into scoped instructions (`applyTo`), skills, or prompt files whose `description` says when to use them.
   - Match the existing language and tone unless told otherwise. Do not reformat files wholesale without need — keep diffs reviewable.
   - Keep a short "last verified" note out of the files unless the owner wants one.
3. When splitting or moving content, confirm the destination type will actually load for the harnesses in use (settings, glob, location). An instruction moved somewhere that does not load is a silent regression.
4. If something unexpected comes up (a rule you cannot classify, a verification that fails), stop and ask.

## Phase 6 — Verify

- Re-run the inventory: every in-scope file still discovered, no new orphans, frontmatter parses, `applyTo` globs match the intended files (list a few matches).
- Re-verify every path and command you touched still resolves; run the safe ones (`--help`, dry runs) where possible.
- Check that no unapproved file changed (`git status`, `git diff --stat`).
- Report before/after: always-on size, number of contradictions, number of stale references.
- Offer a **behavioral smoke test** the owner can run: 3–5 short prompts in a fresh chat whose answers depend on the instructions (for example "what command runs the tests?") and the expected answers. Do not claim behavior is verified if you did not run it.

## Final output

A concise change log: approved/rejected/deferred IDs, files changed (one-line reason each), anything moved and where it now lives, open questions, and anything you could not verify. Offer to save it as a Markdown file in a location the owner picks; do not overwrite existing docs.

## Do not

- Rewrite for style alone when the content is already clear and correct.
- Merge files across harnesses without confirming which harnesses are actually used.
- "Fix" a contradiction by picking a side yourself.
- Add rules you invented from general best practice rather than from the repo or the owner.
- Inflate always-on files; the default direction of change is smaller and more specific.
- Stop after the first few files — read the entire inventory.

## Begin

Start with Phase 0 (the scope questions), then Phase 1 and Phase 2. Make no edits until the report is delivered and specific items are approved.
