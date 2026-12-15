-- ============================================================
-- Stored Procedure: sp_visual_part_sequences_refresh
-- Database:   mtm_mock
-- Engine:     MySQL 5.7 (verified on 9.6)
-- Kind:       StoredProcedure / create  (refresh, shape 10 of 12)
-- Created:    2026-11-15
-- Feature:    001-module-mock-visual-fallback (read shape 10, playbook step 3)
-- Shape key:  part_sequences
-- ============================================================
--
-- Purpose
-- -------
-- Replace the live mirror `visual_part_sequences_result` with a complete new result set, atomically.
-- Readers address only the live table name, so they always observe either the complete previous
-- snapshot or the complete new one — never a partial set (FR-006, SC-005).
--
-- Contract
-- --------
--   p_rows : JSON array of result objects. Keys are the shape's declared inputs followed by its output
--            columns: "PartNumber", "Sequence", "Description", "OperationStatus", "IsLastOperation",
--            "NextResource", "CancelledOnly", "SequenceSource".
--            A NULL or empty array produces an empty snapshot.
--
-- Steps
-- -----
--   1. TRUNCATE the stage twin.
--   2. Expand p_rows into the stage twin (refreshed_utc = UTC_TIMESTAMP(), is_seed_content = 0).
--   3. Validate: the loaded row count must equal JSON_LENGTH(p_rows); otherwise SIGNAL and abort.
--   4. Atomic swap in ONE statement:
--          result -> result_prev, result_stage -> result, result_prev -> result_stage
--
-- Any error before step 4 leaves the live table untouched. That covers a payload with two rows for the
-- same (part, sequence, relation), which the mirror's unique key refuses.
-- ============================================================

USE mtm_mock;

DROP PROCEDURE IF EXISTS sp_visual_part_sequences_refresh;

DELIMITER $$

CREATE PROCEDURE sp_visual_part_sequences_refresh(
    IN p_rows JSON
)
BEGIN
    DECLARE v_expected INT DEFAULT 0;
    DECLARE v_loaded   INT DEFAULT 0;

    -- 1. Clear the stage twin (also discards any partially loaded previous attempt).
    TRUNCATE TABLE visual_part_sequences_result_stage;

    -- 2. Load the complete new result set into the stage twin.
    SET v_expected = IFNULL(JSON_LENGTH(p_rows), 0);

    INSERT INTO visual_part_sequences_result_stage (
        part_number,
        sequence,
        description,
        operation_status,
        is_last_operation,
        next_resource,
        cancelled_only,
        sequence_source,
        work_order_type,
        work_order_base_id,
        work_order_lot_id,
        work_order_split_id,
        work_order_sub_id,
        next_sequence,
        next_resource_id,
        refreshed_utc,
        is_seed_content
    )
    SELECT
        COALESCE(JSON_UNQUOTE(JSON_EXTRACT(p_rows, CONCAT('$[', n.i, '].PartNumber'))), ''),
        COALESCE(JSON_UNQUOTE(JSON_EXTRACT(p_rows, CONCAT('$[', n.i, '].Sequence'))), ''),
        JSON_UNQUOTE(JSON_EXTRACT(p_rows, CONCAT('$[', n.i, '].Description'))),
        JSON_UNQUOTE(JSON_EXTRACT(p_rows, CONCAT('$[', n.i, '].OperationStatus'))),
        IFNULL(JSON_EXTRACT(p_rows, CONCAT('$[', n.i, '].IsLastOperation')), 0),
        JSON_UNQUOTE(JSON_EXTRACT(p_rows, CONCAT('$[', n.i, '].NextResource'))),
        IFNULL(JSON_EXTRACT(p_rows, CONCAT('$[', n.i, '].CancelledOnly')), 0),
        COALESCE(JSON_UNQUOTE(JSON_EXTRACT(p_rows, CONCAT('$[', n.i, '].SequenceSource'))), ''),
        COALESCE(JSON_UNQUOTE(JSON_EXTRACT(p_rows, CONCAT('$[', n.i, '].WorkOrderType'))), ''),
        COALESCE(JSON_UNQUOTE(JSON_EXTRACT(p_rows, CONCAT('$[', n.i, '].WorkOrderBaseId'))), ''),
        COALESCE(JSON_UNQUOTE(JSON_EXTRACT(p_rows, CONCAT('$[', n.i, '].WorkOrderLotId'))), ''),
        COALESCE(JSON_UNQUOTE(JSON_EXTRACT(p_rows, CONCAT('$[', n.i, '].WorkOrderSplitId'))), ''),
        COALESCE(JSON_UNQUOTE(JSON_EXTRACT(p_rows, CONCAT('$[', n.i, '].WorkOrderSubId'))), ''),
        COALESCE(JSON_UNQUOTE(JSON_EXTRACT(p_rows, CONCAT('$[', n.i, '].NextSequence'))), ''),
        COALESCE(JSON_UNQUOTE(JSON_EXTRACT(p_rows, CONCAT('$[', n.i, '].NextResourceId'))), ''),
        UTC_TIMESTAMP(),
        0
    FROM (
        SELECT (ones.n + tens.n * 10 + hundreds.n * 100 + thousands.n * 1000 + ten_thousands.n * 10000) AS i
        FROM (SELECT 0 AS n UNION ALL SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3 UNION ALL SELECT 4
              UNION ALL SELECT 5 UNION ALL SELECT 6 UNION ALL SELECT 7 UNION ALL SELECT 8 UNION ALL SELECT 9) AS ones
        CROSS JOIN (SELECT 0 AS n UNION ALL SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3 UNION ALL SELECT 4
              UNION ALL SELECT 5 UNION ALL SELECT 6 UNION ALL SELECT 7 UNION ALL SELECT 8 UNION ALL SELECT 9) AS tens
        CROSS JOIN (SELECT 0 AS n UNION ALL SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3 UNION ALL SELECT 4
              UNION ALL SELECT 5 UNION ALL SELECT 6 UNION ALL SELECT 7 UNION ALL SELECT 8 UNION ALL SELECT 9) AS hundreds
        CROSS JOIN (SELECT 0 AS n UNION ALL SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3 UNION ALL SELECT 4
              UNION ALL SELECT 5 UNION ALL SELECT 6 UNION ALL SELECT 7 UNION ALL SELECT 8 UNION ALL SELECT 9) AS thousands
        CROSS JOIN (SELECT 0 AS n UNION ALL SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3 UNION ALL SELECT 4
              UNION ALL SELECT 5 UNION ALL SELECT 6 UNION ALL SELECT 7 UNION ALL SELECT 8 UNION ALL SELECT 9) AS ten_thousands
    ) AS n
    WHERE n.i < v_expected;

    -- 3. Validate the load before it can become visible.
    SELECT COUNT(*) INTO v_loaded FROM visual_part_sequences_result_stage;

    IF v_loaded <> v_expected THEN
        SIGNAL SQLSTATE '45000'
            SET MESSAGE_TEXT = 'sp_visual_part_sequences_refresh: staged row count does not match payload length; live snapshot left untouched.';
    END IF;

    -- 4. Atomic swap — the live name always resolves to a complete snapshot.
    RENAME TABLE visual_part_sequences_result       TO visual_part_sequences_result_prev,
                 visual_part_sequences_result_stage TO visual_part_sequences_result,
                 visual_part_sequences_result_prev  TO visual_part_sequences_result_stage;
END $$

DELIMITER ;