---
name: migrate-skills
description: 'Install the agent-docs-cleanup and devwinui-modernization skills into the repository this prompt is run in, re-deriving the repo-specific parts from that repository instead of copying them.'
disable-model-invocation: true
argument-hint: '[source skills directory, default C:\Users\johnk\Source\repos\MTM_WIP\.github\skills]'
---
# Migrate two portable skills into this repository

Two Agent Skills were authored in another repository and are being installed here. Your job is not
to copy files. Your job is to install them **and make every statement about "this repository" true
of this repository**, because a skill that describes the wrong repo is worse than no skill: it reads
as authoritative, it is loaded automatically, and it instructs future agents to edit the wrong file.

## How to use this file

This file lives in the authoring repository's root so it can be carried elsewhere. Two ways to run
it against another repository:

1. **As a slash command** — copy it to the target repository's prompt location (`.github/prompts/`
   unless that repository sets `chat.promptFilesLocations`), reload the window, then run
   `/migrate-skills`. Optionally pass a different source skills directory as the argument.
2. **As an attachment** — attach it to a chat in the target repository and ask the agent to follow
   it. Same instructions, no discovery required.

Either way, check the source path in Phase 0 before anything is written.

## The payload

Four files, two skills:

| Skill | Files |
| --- | --- |
| `agent-docs-cleanup` | `SKILL.md` |
| `devwinui-modernization` | `SKILL.md`, `references/control-catalog.md`, `references/recommendation-schema.md` |

Source directory: the `argument-hint` value, defaulting to
`C:\Users\johnk\Source\repos\MTM_WIP\.github\skills`. Confirm it before reading; if the directory
does not resolve, stop and ask for the correct path. Record the source repository and its commit
(`git -C <source> rev-parse --short HEAD`) — the migration report carries them.

## Hard rules

1. **Verify the source before you write anything.** All four files must exist and be readable. A
   partial migration is worse than none.
2. **Never overwrite an existing skill of the same name.** If `.github/skills/<name>/` already
   exists in this repository, diff the two, report the differences, and ask which version wins.
3. **Adapt, do not transplant.** Sections that assert facts about the authoring repository are
   placeholders here until you have checked this repository. A wrong repo fact is a defect to fix
   in the same change, not a detail to carry along.
4. **No invented repository facts.** Investigate the repository and write what you find. If you
   cannot establish a fact, delete the claim rather than guess at it — an absent sentence costs
   nothing, a false one costs a wrong edit.
5. **A skill only belongs where its subject exists.** Do not install a WinUI 3 skill into a
   repository with no WinUI 3 project unless the owner says so explicitly.
6. **Read-only until approved.** Creating the skill folders is the only write that is pre-approved.
   Anything beyond that — deleting, moving, editing an unrelated file, committing — needs its own
   approval.
7. **Drift is the enemy.** Do not reformat, "improve" or restructure the skill bodies during
   migration. Change only what is factually wrong for this repository. The report lists every
   deviation from the source so the two copies can be diffed later.
8. **Discovery is not compliance.** A file on disk is not a working skill. Prove it loads.

## Phase 0 — Preflight and the one batch of questions

Establish ground truth, then ask everything at once.

- **Repository shape:** git root, current branch, whether the working tree is clean. Determine the
  technology stack from `.csproj`/`package.json`/`pyproject.toml`/`go.mod`/`README` — you need it
  for rule 5.
- **Existing skills:** list `.github/skills/`, `.agents/skills/` and `.claude/skills/`. Note every
  directory already present, and any near-duplicate of either skill by purpose even under a
  different name.
- **Where skills are discovered here:** read `.vscode/settings.json`, any `.code-workspace`, and
  run `copilot skill list` to see which sections this workspace actually reports.
- **What the repository already provides:** look for `AGENTS.md`, `.github/copilot-instructions.md`,
  `CLAUDE.md`, `.github/instructions/`, `.github/agents/`, `.github/prompts/`, and any generated or
  mirrored documentation with a sync script. Phase 2 needs these.

Then ask, in one batch, with a recommendation for each:

1. **Destination:** `.github/skills/` (default) · `.agents/skills/` · `.claude/skills/` — whichever
   the repository and harness actually read.
2. **`devwinui-modernization`:** install (this is a WinUI 3 C# repo) · install as a parked skill
   that will rarely apply · skip. If the repository is not WinUI 3, recommend skip.
3. **Adaptation depth:** adapt only the repository-specific sections (default) · also reconcile the
   skill against this repository's existing conventions and vocabulary · copy verbatim and report
   the mismatches for a later pass.
4. **Branch:** new branch for the change (default) · straight onto the current branch. Committing is
   a separate decision and is never implied by this one.

## Phase 1 — Install

Copy the four files into the chosen root, preserving paths exactly:
`<root>/agent-docs-cleanup/SKILL.md`,
`<root>/devwinui-modernization/SKILL.md`,
`<root>/devwinui-modernization/references/control-catalog.md`,
`<root>/devwinui-modernization/references/recommendation-schema.md`.

Byte-for-byte. No reformatting, no line-ending "fixes", no reordering.

## Phase 2 — Adapt the repository-specific sections

This is the part that makes the migration correct. Each item below is a place where the source skill
states something that may be false here.

### `agent-docs-cleanup`

- **The "This repository" section is the authoring repository's, not yours.** Its current content
  names files, generated mirrors, identifier grammars, a decision register and a no-CI policy that
  belong to where the skill was written. Rebuild it from this repository's ground truth, and keep
  only the items that hold here:
  - Which agent-facing files exist, and which of them is **canonical** when two say the same thing.
    A "you must change both" or "this one is generated, never edit it" rule is exactly the kind of
    landmine that belongs in this section.
  - Any file generated from another file, with its regeneration command and its verify-only flag.
  - Any identifier format a tool or script parses — task ids, issue ids, decision ids — and the
    fact that it is parsed, because that is what makes a reformat a regression.
  - Any append-only or never-renumber register, and where it lives.
  - Whether automated checks exist (CI, pre-commit hooks). If the answer is "no automated gate",
    say so: it changes what a reviewer can rely on.
  - Anything else where a good-faith edit would silently break something.
- **If this repository has none of those characteristics, delete the section.** Do not leave the
  authoring repository's facts in it and do not write a section full of hedges.
- The read-by-default inventory is a property of the VS Code version and the harnesses in use, not
  of a repository. Keep it, but verify the settings names it lists still appear in this VS Code
  version, and correct any that do not.
- The "Not this skill" note distinguishes it from a neighbouring skill. Keep it only if a
  neighbouring skill with that purpose exists here; otherwise generalise the sentence to name the
  boundary without naming a skill that is absent.

### `devwinui-modernization`

- **The "Related skills in this repository" section names five `winui3-*` skills that may not exist
  here.** Keep the names that exist in this repository's skill directories, drop the rest, and
  delete the section entirely if none are present — a reference to a skill that cannot load sends
  the next agent looking for a file that is not there.
- **If this repository has no WinUI 3 C# project** and the owner chose "install" anyway, say in the
  report that the skill will rarely trigger here, and do not invent a relationship to projects that
  do not exist.
- The toolkit facts, the version gate, the breaking-change table and the approval model are facts
  about DevWinUI and about process, not about a repository. Leave them alone even if they read
  oddly — they are the part that was verified.
- The control catalog already warns that it is unverified and non-exhaustive. Do not "tidy" that
  warning or re-sort the names; it is the load-bearing sentence in the file.

### Both

- A command the skill tells the reader to run must exist here. `dotnet build`, `pwsh`, a sync
  script: check it resolves in this repository, and adjust or generalise the wording if it does not.
- Vocabulary: if this repository calls the decision-maker something other than "the owner", use its
  word. That is the one style change worth making, because it is the agent's address to a person.
- Nothing else. Every other edit is drift.

## Phase 3 — Verify

Do not report success from file presence.

- **Frontmatter:** `name` equals the directory name; lowercase `a-z`, `0-9` and `-` only, no leading
  or trailing hyphen, no `--`; `description` under 1024 characters and containing a "use when…"
  trigger; every scalar containing `: ` quoted. Confirm with a parser if you have one — a
  hand-written YAML block is exactly where a colon breaks the file silently.
- **Body budget:** each `SKILL.md` under 500 lines and comfortably under ~5000 tokens. Report the
  actual counts.
- **Links:** every relative link in the bodies resolves to a file that exists (the two
  `./references/*.md` links in `devwinui-modernization`).
- **Leftover source facts:** search the migrated files for the authoring repository's identifiers —
  its name, its absolute paths, its decision or task id prefixes, its product nouns. Any hit is
  either a deliberate, explained retention or a defect. Do not ship a hit you cannot explain.
- **Discovery:** `copilot skill list` must show both skills under the project section with their
  descriptions parsed, not as a bare name. If the description is missing, the frontmatter is
  invalid — fix it before continuing.

## Phase 4 — Report

Deliver, in chat:

1. Source: path, repository, commit, date.
2. Files installed, with line counts before and after.
3. **Every deviation from the source**, one line each: file, what changed, why it was wrong here.
   If the answer is "none", say none.
4. Sections deleted outright and what replaced them.
5. Verification results, item by item from Phase 3, including `copilot skill list` output for the
   two skills.
6. What you could not verify.
7. A note that both copies now exist and will drift: state the source commit so a later sync can
   diff against it.

Offer to save the report as a Markdown file in a location the owner picks. Do not create planning,
notes or tracking files unasked. Do not commit unless asked.

## Do not

- Copy the authoring repository's facts into this one, even where the sentence reads fine.
- Install a WinUI 3 skill into a repository that has no WinUI 3 project without an explicit decision.
- Overwrite, merge or partially replace an existing skill of the same name.
- Reformat, re-sort, re-wrap or "polish" the skill bodies.
- Add a "last synced" line to the skill files themselves — provenance belongs in the report, not in
  the instructions a future agent reads on every session.
- Claim the skills are working because the files are on disk.
- Stop after installing the first skill.
