# AI extension findings — `assess`, `harness`, `optimize`, `spectest`

Feature: `specs/026-dependency-modernization-apply` (AI-003, FR-048).

One section per extension that is installed and leaves no trace of its own. Each records what is installed, what
evidence of use exists in this repository, whether it is intended for future use, and a recommendation. Nothing
here removes or disables an extension: all four stay installed, because the absence of an artifact is not proof
that nobody intends to use one.

The evidence was read from the tree on 2026-11-29, after the wireframe extension's install entry, hooks, agents
and skill folders were removed by this same change.

## `assess`

**What is installed.** Five agents — `speckit.assess.intake`, `speckit.assess.define`,
`speckit.assess.research`, `speckit.assess.shape`, `speckit.assess.decide` — with a matching skill folder each
(`.github/skills/speckit-assess-*`), and the extension's own command files under
`.specify/extensions/assess/commands/`. It contributes no hook to `.specify/extensions.yml`, so nothing in this
repository ever invokes it on its own.

**Evidence of use.** None that can be attributed to it. The five commands write an intake note, a problem
definition, an evidence file, a concept shape and a go/kill decision, and no file of any of those kinds exists
under `specs/`: every feature directory carries `spec.md`, `plan.md`, `tasks.md` and `research.md`, and no
`intake`, `define`, `shape` or `decide` document. `specs/*/spec.md` carries no section of the kind the `define`
step writes. The `research.md` files that do exist are the plan workflow's own Phase 0 research — stock
spec-kit, written by `speckit.plan` — and nothing distinguishes them from an assess output, which is part of why
this extension's use cannot be inferred from them either way.

**Intended for future use.** Not recorded. The repository holds no statement of intent for this extension, so
this can only be a recommendation.

**Recommendation.** Keep it installed and unmeasured. It is the front door for a raw idea that has not become a
specification yet, and this repository's own workflow (specify → plan → tasks → implement) assumes the idea is
already shaped. If the team wants it to be the entry point, say so in `AGENTS.md` and run it once on the next
idea so there is an artifact to point at; if it stays unused for another release, removing it is a one-line
change in `.specify/extensions.yml` and six file deletions.

## `harness`

**What is installed.** Five agents — `speckit.harness.init`, `speckit.harness.explore`, `speckit.harness.verify`,
`speckit.harness.report`, `speckit.harness.status` — with five skill folders, the extension's own files under
`.specify/extensions/harness/` (including a `harness-config.yml` and a `config-template.yml`), and **two hooks**:
`speckit.harness.init` after `speckit.specify` and `speckit.harness.verify` after `speckit.tasks`. Both hooks are
`optional: true`, so a run may decline them.

**Evidence of use.** None. The extension keeps its state in a per-feature set of files (a budget, a candidate
list, a curated set, evidence, verification and observations). No such file exists under any feature directory,
and no `harness`-named file exists anywhere outside `.specify/extensions/harness/` itself. Twenty-five feature
directories have been written in this repository and not one carries harness state, which is what a declined
optional hook looks like every time.

**Intended for future use.** Not recorded.

**Recommendation.** Keep it, but decide deliberately. It is the only extension here with hooks, so it is the one
that costs something on every future specification: two prompts per run that have always been declined. Either
adopt it on a feature where a budgeted exploration loop genuinely helps, or remove its two hook entries from
`.specify/extensions.yml` and leave the commands available for the day they are wanted. Removing the hooks loses
nothing that has ever been used.

## `optimize`

**What is installed.** Three agents — `speckit.optimize.run`, `speckit.optimize.learn`,
`speckit.optimize.tokens` — with three skill folders and the extension's own files under
`.specify/extensions/optimize/` (a `catalog-entry.json`, an `optimize-config.yml`, a config template). No hook.

**Evidence of use.** None. The extension audits and rewrites governance documents (`AGENTS.md`, the constitution)
and reports token usage across them; no such audit is recorded, and `.specify/memory/constitution.md` carries no
"optimized on" note or the structure the `run` command leaves behind. `AGENTS.md` itself is 96 lines and reads as
hand-written.

**Intended for future use.** Not recorded.

**Recommendation.** Keep it. It is the one extension here whose subject matter — the token cost of the
instruction surface — grows every time an agent or skill is added, and this change alone removed twelve files
from that surface. Running `speckit.optimize.tokens` once would give the next review a number to argue from.

## `spectest`

**What is installed.** Four agents — `speckit.spectest.plan`, `speckit.spectest.generate`,
`speckit.spectest.coverage`, `speckit.spectest.gaps` — with four skill folders and the extension's own files under
`.specify/extensions/spectest/`, including a `.specify-dev/agent-commands/copilot/` set. **One hook**:
`speckit.spectest.gaps` after `speckit.implement`, `optional: true`.

**Evidence of use.** None that can be attributed to it. It writes a test-plan document, generated test
scaffolds, a requirement-coverage map and a gap list; no test-plan or coverage document exists under `specs/` or
`docs/`. This repository does test-by-requirement coverage by hand — every `tasks.md` here names the test file that
discharges each requirement, and this feature's own `tasks.md` does exactly that (for example T029 for FR-029 and
T044 for FR-037) — so the extension's output would duplicate a habit the workflow already has, which is the most
likely reason its hook is always declined.

**Intended for future use.** Not recorded.

**Recommendation.** Keep it, and use it at least once on a finished feature: `speckit.spectest.coverage` would
turn the hand-maintained requirement-to-test mapping into something checkable, which is the one thing this
repository does not currently automate. If that run shows the hand mapping and the extension agree, the hook can
stop being declined.

## What this document does not claim

It does not claim any of the four is unused by design, and it does not claim the absence of an artifact proves
absence of use: an agent can be run and produce nothing that is kept. What it records is that this repository
holds no evidence that any of them ran, and that nobody has written down an intention to run one.
