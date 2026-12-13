# Configuration export and portability

## Allowlist-first

Export only configuration files with an identified destination and purpose. Good candidates include VS Code user settings/keybindings/MCP config, Copilot CLI settings/config/MCP config, selected Serena YAML, safe Git configuration, and Windows Terminal settings.

Do not copy:
- VS Code `globalStorage`, `workspaceStorage`, `History`, `state.vscdb`, secret storage, or extension auth state.
- Copilot session/conversation databases or auth state.
- Browser profiles/cookies/password stores.
- Windows Credential Manager, DPAPI blobs, private keys, or certificates with private keys.
- `.env`, local appsettings, connection strings, tokens, password files, database dumps, machine caches, build output, or shell history.

## Redaction

Use recursive key-based redaction before copying structured files. At minimum treat property names matching password, token, secret, API key, client secret, credential, authorization, private key, cookie, connection string, or access key as sensitive. Also redact recognizable token formats and URL userinfo/sensitive query parameters.

Preserve placeholders/references such as `${input:NAME}`, `$env:NAME`, or `<ENTER_VALUE>` only when it is clear that the value is a reference and not the secret itself.

## Path conversion

Replace source-profile-specific absolute paths with explicit placeholders such as:

- `__USERPROFILE__`
- `__APPDATA__`
- `__LOCALAPPDATA__`
- `__PROGRAMFILES__`

Maintain a configuration map with source relative path, destination path, dependencies, redactions, and approval status. The apply script must resolve placeholders using the destination environment (parse and re-serialize JSON so Windows backslashes remain valid), make a backup before replacement, and require explicit `-Apply` plus approval.

Do not blindly overwrite existing settings. Prefer review/merge guidance for JSON settings. If automation replaces a file, it must make a recoverable timestamped backup first and show the exact file operation.
