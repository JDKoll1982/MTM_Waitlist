-- ============================================================
-- Stored Procedure: sp_visual_die_search_get
-- Database:   mtm_mock
-- Engine:     MySQL 5.7 (verified on 9.6)
-- Kind:       StoredProcedure / create  (read, shape 12 of 12)
-- Created:    2026-11-15
-- Feature:    001-module-mock-visual-fallback (read shape 12, playbook step 3)
-- Shape key:  die_search
-- ============================================================
--
-- Parameterized read of the LIVE mirror. Returns exactly the column shape the live Infor Visual read
-- returns, so a caller cannot distinguish cached from live (FR-004):
--   live : DieNumber, Description, Association, Location, PartNumber
--   here : same names and order, with the same matching, association precedence and cap.
--
-- An exact term in the mirror names that item alone: containing matches apply only when the term is not an exact
-- stored term or die number, which is the same exact-wins rule the live read uses.
--
-- The matching is copied from GetDieSearch.sql: the term matches the die's own number or the part the die is
-- tied to, exactly or as a substring, which is what lets a half-typed term answer instead of claiming there
-- is no such die. The LIKE metacharacters are escaped the way the live script escapes them, so a typed '%'
-- or '_' is matched literally.
--
-- A die named more than once is reported once, under the strongest association: Die before Explicit before
-- History.
-- ============================================================

USE mtm_mock;

DROP PROCEDURE IF EXISTS sp_visual_die_search_get;

DELIMITER $$

CREATE PROCEDURE sp_visual_die_search_get(
    IN p_term VARCHAR(190)
)
BEGIN
    DECLARE v_term VARCHAR(190);
    DECLARE v_pattern VARCHAR(580);
    DECLARE v_has_exact TINYINT DEFAULT 0;

    SET v_term = TRIM(COALESCE(p_term, ''));
    SET v_pattern = CONCAT(
        '%',
        REPLACE(REPLACE(REPLACE(v_term, '\\', '\\\\'), '%', '\\%'), '_', '\\_'),
        '%');
    SET v_has_exact = IFNULL(
        (SELECT 1 FROM visual_die_search_result AS exact_row
         WHERE IFNULL(exact_row.term, '') = v_term OR exact_row.die_number = v_term
         LIMIT 1),
        0);

    SELECT
        matched.die_number AS DieNumber,
        COALESCE(matched.description, '') AS Description,
        matched.association AS Association,
        COALESCE(matched.location, '') AS Location,
        COALESCE(matched.part_number, '') AS PartNumber
    FROM visual_die_search_result AS matched
    INNER JOIN
    (
        SELECT
            candidates.part_number AS part_number,
            candidates.die_number AS die_number,
            MIN(CASE candidates.association
                    WHEN 'Die' THEN 0
                    WHEN 'Explicit' THEN 1
                    ELSE 2
                END) AS strongest_rank
        FROM visual_die_search_result AS candidates
        WHERE
            v_term <> ''
            AND (
                candidates.term = v_term
                OR candidates.die_number = v_term
                OR (v_has_exact = 0
                    AND (candidates.term LIKE v_pattern
                         OR candidates.die_number LIKE v_pattern))
            )
        GROUP BY candidates.part_number, candidates.die_number
    ) AS strongest
        ON strongest.part_number = matched.part_number
        AND strongest.die_number = matched.die_number
        AND strongest.strongest_rank = CASE matched.association
                WHEN 'Die' THEN 0
                WHEN 'Explicit' THEN 1
                ELSE 2
            END
    WHERE
        v_term <> ''
        AND (
            matched.term = v_term
            OR matched.die_number = v_term
            OR (v_has_exact = 0
                AND (matched.term LIKE v_pattern
                     OR matched.die_number LIKE v_pattern))
        )
    ORDER BY
        strongest.strongest_rank,
        matched.part_number,
        matched.die_number
    LIMIT 200;
END $$

DELIMITER ;
