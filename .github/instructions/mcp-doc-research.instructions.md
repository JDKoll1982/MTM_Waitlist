---
applyTo: "**/*"
---
# MCP-First Documentation and Code Sample Retrieval

Use available MCP servers to ground implementation decisions before writing or changing code.

## Bottom line (constitution Principle IV, NON-NEGOTIABLE)

Whenever you are unsure about anything code-related, or you do not know how to implement something,
consulting Context7 and Microsoft Learn is **NON-NEGOTIABLE**. Model memory alone is not sufficient
grounds for a decision, and deferring the question to the user does not replace a documentation lookup.

This applies at minimum to: API names, signatures, and syntax; configuration and setup; version
migration and breaking-change behaviour; library-specific debugging; CLI and tool usage; and official
platform guidance.

## Repository Exploration (local)

- Use Serena (`serena_repl`, and `initial_instructions` before the first coding task) for symbol discovery,
  cross-file navigation and symbol-level edits; it reads the working tree through its LSP backend.
- Use the editor's code-intelligence tools (symbol lookup, find references) when Serena is unavailable or a
  session holds a stale tool snapshot — that fallback needs no setup.
- Use `grep`/`glob` for text search and `view` to read files.
- Map the relevant Views, ViewModels and registration structures before editing, and use what you find to
  narrow and validate edits before applying them.

### Where the doc servers actually live (verified 2026-11-26)

The registrations are split across two scopes, which is why "it is not in the repository `.mcp.json`" is
**not** evidence that a server is unavailable. User-scope registrations are machine-local, so this table
states where they live rather than copying one workstation's contents:

| Scope | File | What it holds on this workstation (2026-12-04) |
| --- | --- | --- |
| **user (Copilot CLI and agent hosts)** | `%USERPROFILE%\.copilot\mcp-config.json` | empty (`{"mcpServers": {}}`) |
| **user (VS Code)** | `%APPDATA%\Code\User\mcp.json` | empty (`{"servers": {}}`) |
| **repository** | `.mcp.json` | `microsoft-learn` (http, `https://learn.microsoft.com/api/mcp`), `context7` (stdio, `npx @upstash/context7-mcp`), `winapp` (stdio, `cmd /c npx -y winapp-mcp` — UI Automation over native Windows apps) and `serena` (stdio, `uvx --from serena-agent serena start-mcp-server --project-from-cwd`), with their prerequisites recorded in the same file |

`winapp` was briefly registered at user scope on 2026-12-04 and removed the same day: both user files are
empty again. It cost 54 tool definitions on every request in every workspace and bought nothing here,
because the repository declaration serves this repo once the folder is trusted. The CLI needs
`trustedFolders` in `%USERPROFILE%\.copilot\config.json` before it will read a workspace `.mcp.json` — it
otherwise reports one warning line on `copilot mcp list` and ignores the file. That key is set here.

`microsoft/playwright-mcp` is not registered anywhere on this workstation. Check the two user files
before concluding a server is missing; do not assume their contents from this table.

The repository declares those servers, so a fresh clone has documentation lookup and code exploration without
any machine-local setup beyond Node.js and `uv`: `microsoft-learn` answers over HTTPS with nothing installed,
and `context7`, `winapp` and `serena` are launched through `npx` and `uvx` rather than a global install, with
`winapp` wrapped in `cmd /c` because `npx` is a `.cmd` shim on Windows. The documentation pair was declared
together, in `024-dependency-modernization` (AI-003); Serena and winapp were added on 2026-12-04 — Serena
superseded the earlier "no code-exploration server" decision recorded in
`.github/memories/repo/tool-budget.md`. The rule for any server added later is unchanged — a declaration
whose runtime is missing is a failed launch on every session. `.vscode/mcp.json` stays gone:
it held a duplicate `csv-mcp-server` whose storage path did not exist. The CSV server was retired because
its `load_csv` fails on the repository's own schema exports and no fixed release exists; read those
exports with `Import-Csv -Delimiter "`t"` instead.

`xamlmcp` is intentionally unregistered: the WinUI in-process agent it attaches to is absent from this
repository, so the server has nothing to serve. Restore its registration in the same change that adds the
agent, not before. `winapp` drives a running window and does not stand in for it — and it is not a stand-in
for the PowerShell driver either: it was tested in full on 2026-12-04 and **two of its 54 tools are broken**
(`list_windows` fails on every top-level window, `wait_for_input_idle` is unimplemented). Read
`docs/guides/guides-winapp-mcp.md` before driving the app with it.

Server launch commands carry **workstation-absolute paths** when a server is registered by path
(`C:\Users\<profile>\...`). A profile-folder change between environments (`jkoll` at work, `johnk` at home)
breaks those, so a server that fails to launch must be checked against the current profile before anything
else is blamed. None of the four repo servers has that problem: one is HTTPS, two run through `npx`, and
Serena runs through `uvx` and finds its project from the client's working directory.

Check both user files before concluding a tool is missing, and check the *tool* name rather than the server
name — the ids a session lists are the authority, not a name written in a note.

### When a doc MCP tool reports "currently disabled by the user"

The full diagnosis is in `.github/memories/repo/mcp-tooling.md`; the short form:

1. It is not a config gate, and it is usually not the server. A session that started before the server was
   registered or enabled holds a **stale tool snapshot** — start a **new chat session** and the tools appear.
2. **Meanwhile, do the lookup anyway.** "Disabled" is not a licence to answer from memory: fetch the same
   Microsoft Learn page with the web-fetch tool and state in the answer which source was used.

## General Libraries and Frameworks

- Resolve a library first with the Context7 resolve tool, then fetch focused docs with its query tool.
- Prefer MCP documentation over memory for APIs that may have changed.

## Microsoft and Windows Topics

- Use the Microsoft Learn docs-search tool first for official Microsoft guidance.
- Use the Microsoft Learn code-sample search when generating Microsoft/Azure code.
- Use the Microsoft Learn docs fetch for complete page details when snippets are insufficient.

The tool ids seen in older notes (`mcp_context7_*`, `mcp_microsoft_lea_*`) are CLI-side names; use whatever
the current session lists rather than assuming an id.

## Repo-Specific Focus

For this repository, prioritize MCP-backed validation for:

- WinUI 3 and Windows App SDK APIs
- App notifications and packaging flows
- Local AI and Foundry-related guidance
- The external-read fallback: how `MTM_Waitlist.Mock` detects Infor Visual unreachability and serves the twelve
  read shapes from the `mtm_mock` mirror (`sp_visual_<shape>_get`), plus how the on-host
  `MTM_Waitlist.Mock.Service` refreshes that mirror (`sp_visual_<shape>_refresh`) and exposes it over the
  token-gated API
- The retired-systems boundary: internal stores (`mtm_waitlist`, `mtm_wip_application_winforms`,
  `mtm_receiving_application`) are always read and written live, and there is no manual demo/mock mode
  (see the feature spec at `specs/001-module-mock-visual-fallback`, FR-001/FR-003/FR-014)
