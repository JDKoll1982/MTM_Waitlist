# Contract: `sp_waitlist_request_active_match_get`

**Owner proposal**: DB-001 · **Requirements**: FR-003, FR-004, FR-005, FR-006 · **Plan step**: 1.5 (schema), 4.2 (caller)

This is the interface the caller codes against and the deployment ships. Every identifier below is copied from the spec's Verbatim Constraints and from the neighbouring artifacts, and must not be renamed, recased or pluralized.

## Artifact

| Item | Value |
| --- | --- |
| procedure | `sp_waitlist_request_active_match_get` |
| create script | `Database/StoredProcedures/sp_waitlist_request_active_match_get/create.sql` |
| rollback script | `Database/StoredProcedures/sp_waitlist_request_active_match_get/rollback.sql` |
| database | `mtm_waitlist` |
| engine | MySQL 5.7, as every sibling artifact states |
| dynamic SQL | none |
| new privileges | none |

Both scripts ship in the same change. The procedure sits beside `sp_waitlist_request_insert`, `sp_waitlist_request_list` and `sp_waitlist_request_get`, and follows the same file shape as `sp_waitlist_request_get/create.sql` and its `rollback.sql`.

## Parameters

| Name | Type | Meaning |
| --- | --- | --- |
| `p_building` | matches the queue column's type | the building the draft names |
| `p_work_center` | matches the queue column's type | the work center the draft names |
| `p_item` | matches the queue column's type | the item the draft names |
| `p_input_value` | matches the queue column's type | the input value the draft names |

Exact column types are taken from the queue table's `create.sql` at implementation time rather than restated here, because the artifact is the authority and a restated type drifts.

## Duplicate detail

`p_input_value` is the request's detail (`input_value`). For a generic part request, new rows record the part number
there; an older row with an empty `input_value` is matched by its recorded part answer (`part.number` in
`answers_json`). Two different parts at the same work center are therefore two requests, not a duplicate.

## Result

A result set, not an out parameter, so the caller can reuse the row shape it already handles.

- **Columns**: the same columns `sp_waitlist_request_get` returns for one request, so the caller can hand the row to `WaitlistRequestSubmitResult.DuplicateWarning` without a second read or a second shape.
- **Zero rows**: no active request matches. The caller continues to `sp_waitlist_request_insert`.
- **One row**: an active request matches. The caller refuses with the existing duplicate result.
- **More than one row**: not reachable. The filter is the four parameters plus the active-state predicate, and the statement carries `LIMIT 1`.

## Behaviour the caller may rely on

1. **Failure is not a refusal.** A thrown error, a closed connection or a timeout is read by the caller as "no active match", and the submission continues unchanged (FR-005). The procedure does not signal "unknown" as a row.
2. **The fast path stays first.** The in-memory check runs before this read and refuses a duplicate raised on this workstation without a round trip (FR-004).
3. **The active predicate matches the board.** The predicate that decides "active" here is the one `sp_waitlist_request_list` uses for its open-only rule, so a request cannot be active to the submit check and closed to the board.
4. **No dynamic SQL and no new grant** (FR-006). The procedure reads the queue table the existing request reads already read.

## Rollback

`rollback.sql` drops the procedure and owns no data, so it cannot lose a row. It follows the sibling's shape:

```sql sketch Database/StoredProcedures/sp_waitlist_request_active_match_get/rollback.sql
-- Rollback Stored Procedure: sp_waitlist_request_active_match_get

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_request_active_match_get;
```

## Deployment

The procedure reaches a store only through `Database/DeployDatabase.cmd`, which copies the database to `{database}_backup` before its first statement. The plant host keeps no binary logs, so that backup is the only undo.

## Caller obligations

| Obligation | Where |
| --- | --- |
| Call before `sp_waitlist_request_insert`, after the in-memory check | `MTM_Waitlist.Waitlist.View/Services/WaitlistRequestService.cs`, `SubmitAsync` |
| Treat a failed read as no match, and surface no new failure state | same method |
| Reuse the existing duplicate result, so the operator sees the message they see today | `WaitlistRequestSubmitResult.DuplicateWarning` |

## Proof

| Case | Expected |
| --- | --- |
| duplicate present, raised by a second client | refused with the existing duplicate result |
| duplicate absent | accepted |
| duplicate read fails or times out | accepted, with no new failure state |
| duplicate present on this workstation only | refused before the store read, by the fast path |
