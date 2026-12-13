---
name: csharp-xaml-graph-profile
description: 'Records or extends the C#/XAML conventions profile (csharp-xaml-graph.profile.json) from a repository''s own evidence. Use when asked to set up or update the profile for the C#/XAML Dependency Graph extension.'
---
<!-- csharp-xaml-graph: generated reference file; edits are replaced on the next update. -->

# C#/XAML conventions profile

The profile is csharp-xaml-graph.profile.json at the root of the workspace folder. It is committed with the code.

## How to answer

- Answer the questions asked in the conversation from the evidence quoted there. Never invent a
  type, call, attribute or root element the evidence does not show.
- Read `.github/instructions/csharp-xaml-graph-profile.instructions.md` for every key the profile accepts. Do not write a key that
  file does not name, and do not rename or re-nest one of these.
- Reply with one JSON object only, in the shape given in `.github/skills/csharp-xaml-graph-profile/references/reply-shape.md`. Leave out a key
  you are not sure about: an absent key keeps the built-in convention.
- When a profile already exists, propose additions only. Every declaration already in the file is
  kept as written, so a key you leave out stays exactly as it is.

## Scripts

`scripts/Get-ProfileEvidence.ps1` prints the conventions counts per category and whether a profile
already exists. Use it when the conversation has not quoted enough evidence to answer a question.

```powershell
pwsh -File scripts/Get-ProfileEvidence.ps1 -RepoPath .
```

## What reads the profile

- `layers` places types in the dependency graph, `links` recognises how a type is registered,
  resolved or bound, and `files` decides what is read.
- `findings.entryPoints` names the types that start the application. The Logic Workflows view
  also starts a sequence at the constructor of each type named there, so a type that begins work
  when the application starts belongs in that list even when the graph already reads it.
- `findings.transparentBases` names base types that declare no application members, and
  `findings.generatedMembers` names attributes that make the compiler generate a bindable member.
