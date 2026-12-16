-- ============================================================
-- Stored Procedure: sp_visual_work_order_notes_get
-- Database:   mtm_mock
-- Engine:     MySQL 5.7 (verified on 9.6)
-- Kind:       StoredProcedure / create  (read, shape 13 of 13)
-- Created:    2026-12-13
-- Feature:    001-module-mock-visual-fallback (read shape 13, playbook step 3)
-- Shape key:  work_order_notes
-- ============================================================
--
-- Parameterized read of the LIVE mirror. Returns exactly the column shape the live Infor Visual read
-- returns, so a caller cannot distinguish cached from live (FR-004):
--   live : NoteSource, NoteText
--   here : same names and order.
--
-- The work-order-level note is stored under the empty sequence key and is returned for every selected
-- sequence, exactly as the live read joins WORKORDER_BINARY independently of the selected operation.
-- ============================================================

USE mtm_mock;

DROP PROCEDURE IF EXISTS sp_visual_work_order_notes_get;

CREATE PROCEDURE sp_visual_work_order_notes_get(
    IN p_normalized_work_order VARCHAR(30),
    IN p_sequence_number VARCHAR(20)
)
SELECT
    matched.note_source AS NoteSource,
    COALESCE(matched.note_text, '') AS NoteText
FROM visual_work_order_notes_result AS matched
WHERE
    matched.normalized_work_order = TRIM(COALESCE(p_normalized_work_order, ''))
    AND (
        matched.sequence_number = ''
        OR matched.sequence_number = TRIM(COALESCE(p_sequence_number, ''))
    )
ORDER BY
    matched.sequence_number,
    matched.note_source;
