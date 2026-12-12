# SonarQube Web API reference notes

These notes support the skill; the live Web API documentation bundled with the running SonarQube instance is authoritative for that instance's exact version.

## Authentication and least privilege

- SonarQube Server documentation recommends the HTTP bearer scheme for Web API calls: `Authorization: Bearer <user-token>`.
- The documented bearer flow uses a **User-type token**. Use a dedicated user that has only `Browse` permission on the target project for reading issue lists and measures.
- `GET /api/issues/search` requires `Browse` permission on the project.
- A Project Analysis token is intended for analysis execution and may not have Browse rights. Keep scanner and read/report credentials separate.
- Do not use the system passcode or an administrator token for routine export.
- Never log, print, commit, or include token values in generated reports.

## Read-only endpoints used by the exporter

| Endpoint | Purpose | Required input |
|---|---|---|
| `GET /api/server/version` | Confirm server version | None |
| `GET /api/issues/search` | Paginated project issue export | `componentKeys`, `p`, `ps` |
| `GET /api/qualitygates/project_status` | Current quality-gate status | `projectKey` |
| `GET /api/measures/component` | Project measures | `component`, `metricKeys` |

The exact endpoint parameters and response schemas can change. Open `<server>/web_api` and inspect the endpoint before altering a script for a newer or older version.

## Issue search

Typical read-only request:

```http
GET /api/issues/search?componentKeys=PROJECT_KEY&p=1&ps=500
Authorization: Bearer <user-token>
```

`api/issues/search` is paginated and requires project Browse permission. SonarQube Community Build/Server commonly enforces a 10,000-result ceiling for this endpoint. If `paging.total` indicates that the export reached the ceiling, the result must be labelled incomplete. Do not silently treat a capped export as complete.

Important issue fields include `key`, `rule`, `component`, `project`, `line`, `message`, `status`, `resolution`, `type`, `severity`, `impacts`, `effort`, `debt`, `creationDate`, and `updateDate`. The actual response may omit fields or add fields according to version and analysis mode.

## MQR versus Standard Experience

SonarQube may classify findings in Multi-Quality Rule (MQR) mode. When an issue contains `impacts`, inspect each impact's `softwareQuality` and `severity`. Do not infer MQR impact from the top-level legacy `severity` alone. Preserve both representations in reports when present.

In Standard Experience, legacy issue type/severity are more directly representative. Always label which fields were available rather than inventing missing values.

## Quality gate and measures

`GET /api/qualitygates/project_status?projectKey=...` returns the gate status and condition details. Statuses can include `OK`, `WARN`, `ERROR`, or `NONE`; `NONE` means no gate is associated.

`GET /api/measures/component?component=...&metricKeys=...` can retrieve selected project measures. Metric keys must be confirmed against the installed instance. Commonly useful measures include `bugs`, `vulnerabilities`, `code_smells`, `coverage`, `duplicated_lines_density`, `ncloc`, and rating measures. Missing metrics are not necessarily zero.

## API failure handling

- `401`: token is invalid/expired or authentication was not accepted.
- `403`: authenticated principal likely lacks Browse permission for the project.
- `503` from issue search: issue indexing may be in progress after analysis; wait and retry once processing is complete.
- `404` for a quality-gate status: project/analysis key may be wrong, or the resource is not available.
- `400`: inspect the live Web API docs for parameter changes; do not guess and retry arbitrary parameter combinations.

## Current external documentation

- Web API overview and bearer authentication: https://docs.sonarsource.com/sonarqube-server/2026.1/extension-guide/web-api
- Current local API explorer: `http://localhost:9000/web_api` (for the user's local instance)
- Issue search permission and pagination are documented on the `api/issues/search` endpoint in the local explorer.
- Quality gate project status: `api/qualitygates/project_status` in the local explorer.
