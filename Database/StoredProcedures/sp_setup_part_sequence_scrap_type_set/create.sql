-- Stored Procedure: sp_setup_part_sequence_scrap_type_set
-- Engine: MySQL 5.7
-- Purpose: Write one scrap type against every operation sequence of a part number in one call.
--
-- Owner decision (2026-12-16): the scrap type belongs to the part, not to one operation, so a save writes the
-- chosen scrap type against every sequence of the part on the work order. Each sequence keeps whatever else its
-- row already carries (dunnage, subordinate-part JSON); a sequence with no row yet gets a row carrying only the
-- scrap type. Sequence numbers arrive as a comma-separated list from the caller (the sequences read from
-- Infor Visual for this work order and part), split with the classic substring_index counting technique so the
-- procedure stays MySQL 5.7 compatible.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_setup_part_sequence_scrap_type_set;

CREATE PROCEDURE sp_setup_part_sequence_scrap_type_set(
    IN p_part_number VARCHAR(64),
    IN p_sequence_numbers TEXT,
    IN p_selected_scrap_type VARCHAR(128),
    IN p_updated_by_user_id BIGINT
)
INSERT INTO setup_part_sequence_custom_data (
    public_id,
    part_number,
    sequence_number,
    selected_scrap_type,
    created_by_user_id,
    updated_by_user_id,
    created_utc,
    updated_utc
)
SELECT
    UUID(),
    TRIM(p_part_number),
    TRIM(SUBSTRING_INDEX(SUBSTRING_INDEX(p_sequence_numbers, ',', n.n), ',', -1)),
    NULLIF(TRIM(p_selected_scrap_type) COLLATE utf8mb4_unicode_ci, ''),
    p_updated_by_user_id,
    p_updated_by_user_id,
    UTC_TIMESTAMP(),
    UTC_TIMESTAMP()
FROM (
    SELECT ones.n + tens.n * 10 + 1 AS n
    FROM (SELECT 0 AS n UNION ALL SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3 UNION ALL SELECT 4
          UNION ALL SELECT 5 UNION ALL SELECT 6 UNION ALL SELECT 7 UNION ALL SELECT 8 UNION ALL SELECT 9) AS ones
    CROSS JOIN (SELECT 0 AS n UNION ALL SELECT 1 UNION ALL SELECT 2 UNION ALL SELECT 3 UNION ALL SELECT 4
          UNION ALL SELECT 5 UNION ALL SELECT 6 UNION ALL SELECT 7 UNION ALL SELECT 8 UNION ALL SELECT 9) AS tens
) AS n
WHERE
    p_sequence_numbers IS NOT NULL
    AND TRIM(p_part_number) <> ''
    AND NULLIF(TRIM(p_selected_scrap_type), '') IS NOT NULL
    AND n.n <= 1 + (LENGTH(p_sequence_numbers) - LENGTH(REPLACE(p_sequence_numbers, ',', '')))
    AND TRIM(SUBSTRING_INDEX(SUBSTRING_INDEX(p_sequence_numbers, ',', n.n), ',', -1)) <> ''
ON DUPLICATE KEY UPDATE
    selected_scrap_type = VALUES(selected_scrap_type),
    updated_by_user_id = VALUES(updated_by_user_id),
    updated_utc = UTC_TIMESTAMP();
