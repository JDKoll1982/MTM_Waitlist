-- Create procedure: sp_waitlist_request_active_match_get
-- Engine: MySQL 5.7
-- Feature: 026-dependency-modernization-apply (DB-001, FR-006)
-- Contract: specs/026-dependency-modernization-apply/contracts/sp_waitlist_request_active_match_get.md
--
-- Purpose: answer the active request that already holds the draft's place, so a submission made on one
-- workstation can be refused when the same work was already raised from another. The submit path asks this
-- before it inserts; the in-memory check in front of it stays, and it is what refuses a duplicate raised on this
-- workstation without a round trip (FR-004).
--
-- Why this is a read of its own rather than a filter over an existing procedure
-- ---------------------------------------------------------------------------
-- `sp_waitlist_request_list` answers a whole building and is ordered for the board; `sp_waitlist_request_get`
-- answers one request by public id, which a submit does not have yet. Neither takes the four values a draft
-- knows, so a new read is the smallest artifact that answers "is this exact request already active".
--
-- Row shape: the same columns `sp_waitlist_request_get` returns, so the caller hands this row to the existing
-- duplicate result without a second read or a second shape. The column list below is copied from
-- `Database/StoredProcedures/sp_waitlist_request_get/create.sql` and must stay in step with it.
--
-- Active predicate: `status IN ('Pending', 'Accepted')`, the same rule `sp_waitlist_request_list` uses for its
-- open-only board, so a request cannot be active to the submit check and closed to the board.
--
-- No dynamic SQL and no new privilege: it reads the queue table the existing request reads already read (FR-006).
-- `input_value` is nullable, so the comparison against it is NULL-safe (`<=>`); with plain `=`, a draft carrying
-- no input value would compare as unknown and a duplicate would pass the check.
--
-- Duplicate detail for a generic part request: `input_value` holds the part number on new rows; an older
-- generic part row may have no `input_value`, so its recorded part answer (`part.number` in `answers_json`)
-- is the same detail. Two different parts at one work center are two requests, not a duplicate.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_request_active_match_get;

CREATE PROCEDURE sp_waitlist_request_active_match_get(
    IN p_building VARCHAR(64),
    IN p_work_center VARCHAR(64),
    IN p_item VARCHAR(64),
    IN p_input_value VARCHAR(255)
)
SELECT
    id,
    public_id,
    building,
    work_center,
    category,
    item,
    input_value,
    handler_status,
    answers_json,
    is_generic,
    description,
    accepted_warnings_json,
    active_setup_job_id,
    provenance_work_order,
    work_center_name,
    requester_employee_number,
    requester_employee_name,
    status,
    requested_utc,
    target_time_utc,
    is_overdue,
    assigned_material_handler,
    -- The handler's display name, resolved the same way `sp_waitlist_request_get` resolves it: from the entry
    -- the handler themselves wrote, matched to the current handler's own number.
    (SELECT a.actor_employee_name
       FROM waitlist_requests_audit a
      WHERE a.request_public_id = waitlist_requests_queue.public_id
        AND a.actor_employee_name IS NOT NULL
        AND a.actor_employee_number = waitlist_requests_queue.assigned_material_handler
      ORDER BY a.occurred_utc DESC
      LIMIT 1) AS assigned_material_handler_name,
    cancellation_reason,
    canceled_utc,
    canceled_by_employee_number,
    note,
    accepted_utc,
    completed_utc,
    released_utc,
    created_utc,
    updated_utc
FROM waitlist_requests_queue
WHERE building = p_building
  AND work_center = p_work_center
  AND item = p_item
  AND (
      input_value <=> p_input_value
      OR (
          p_input_value IS NOT NULL
          AND is_generic = 1
          AND JSON_UNQUOTE(JSON_EXTRACT(answers_json, '$."part.number"')) = p_input_value
      )
  )
  AND status IN ('Pending', 'Accepted')
ORDER BY requested_utc ASC
LIMIT 1;
