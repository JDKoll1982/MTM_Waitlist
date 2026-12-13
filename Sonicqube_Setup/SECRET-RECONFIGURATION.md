# Secret reconfiguration

Nothing in this package contains a credential, token, key, session store or connection string. This file lists
every secret the destination must recreate **by hand**, where it lives, and how to verify it without printing it.

Do not paste any of these values into chat, a script, a log, an issue or this package.

## 1. GitHub (CLI and VS Code)

| Item | Where it lives on the source | What the destination does |
| --- | --- | --- |
| GitHub sign-in | Windows credential manager, written by `gh auth login` | Run `gh auth login` and sign in as `JDKoll1982`. Verify with `gh auth status`; the command prints the account and scopes, never the token. |
| VS Code GitHub sign-in | VS Code secret storage | Sign in from the Accounts menu, then verify with the GitHub pull-request view showing your account. |

## 2. DeepSeek model provider

The repository's subagent policy requires models supplied by `vizards.deepseek-v4-for-copilot`. The extension
stores the API key in **VS Code secret storage**, which is not exportable and is not in this package.

1. Install the extension (see `PACKAGE-PLAN.csv`).
2. Open its settings and paste the DeepSeek API key when prompted.
3. Verify by running a trivial `task` subagent call or by checking that the model picker lists `deepseek/*`
   models. If the key is missing, the repository's subagent-model hook denies `task` calls and the failure names
   the model policy, not the key.

## 3. SonarQube tokens

Two **separate** User tokens are required. A badge token (`sqb_…`) is refused by `Invoke-SonarScan.ps1`; the
analysis token must be a user token (`sqp_…`).

| Token | Purpose | Where the destination stores it |
| --- | --- | --- |
| Analysis token | `dotnet-sonarscanner begin/end` | One line in `%USERPROFILE%\Documents\SonarQube\MTM_Waitlist.token`, or `SONAR_TOKEN` if the file is absent |
| Browse/audit token | reading issues and hotspots | `%LOCALAPPDATA%\SonarQube\Secrets\MTM_Waitlist_Audit.dpapi`, written by the findings-remediation skill's `Save-SonarQubeAuditToken.ps1` (DPAPI, current user) |

Create both in SonarQube under **My Account → Security**. Verify without disclosure:

```powershell
Test-Path "$([Environment]::GetFolderPath('MyDocuments'))\SonarQube\MTM_Waitlist.token"
Test-Path "$env:LOCALAPPDATA\SonarQube\Secrets\MTM_Waitlist_Audit.dpapi"
```

Do not paste a token into a PowerShell command line; the scanner accepts the token file.

## 4. MySQL credentials

The repository's `appsettings.json` connection details were **not** copied and must never be copied between
machines. Create the destination's MySQL 8.0 account locally, keep the password out of source control, and put
the working values only in the destination's own untracked configuration.

Verification: run the application's database check or `mysql -u <user> -p -e "select 1"` and type the password at
the prompt.

## 5. Context7 MCP key

`%APPDATA%\Code\User\mcp.json` is exported with the `${input:CONTEXT7_API_KEY}` **reference** intact — that is a
prompt definition, not a secret. VS Code asks for the value on first use and stores it itself. If the destination
prefers the repository `.mcp.json` registration (which launches context7 without a key), no key is needed there.

## 6. Plant / Infor Visual credentials

The application's external reads reach Infor Visual on the plant network. Those credentials exist only on that
network and are recreated by whoever administers the destination's plant access. The application falls back to
the cached mirror when the source is unreachable, so a missing credential surfaces as a per-screen unavailable
state, not a crash.

## 7. Wakatime and other editor accounts

`wakatime.vscode-wakatime` is installed on the source and is bound to a personal account. If the destination
wants it, sign in through the extension; nothing is transferred.

## 8. Items deliberately excluded from the export

| Excluded | Reason |
| --- | --- |
| `.copilot/session-store.db` | conversation history, machine state |
| VS Code `globalStorage`, `workspaceStorage`, `History`, `state.vscdb` | caches and secret storage |
| Browser profiles, credential stores, private keys | never portable |
| Repository `appsettings.json` connection details | live credentials for operational stores |
| PowerShell profile | executable startup content; excluded unless the owner asks |

Two redactions were applied automatically inside exported files: two values in
`Configuration/Serena/serena_config.yml.template` and one in `Configuration/VSCode/mcp.json.template`. Review both
before approving those rows in `Configuration/configuration-map.csv`.
