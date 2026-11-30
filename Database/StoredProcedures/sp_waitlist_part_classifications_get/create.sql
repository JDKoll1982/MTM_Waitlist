-- Create procedure: sp_waitlist_part_classifications_get
-- Engine: MySQL 5.7
-- Purpose: Return every active part-classification code with the words a person reads and the part kind it names.
--          The application reads this once per session and answers every "what kind of part is this?" question
--          from that snapshot, so a part step, a card and a snapshot all name a code the same way.
-- Read-only: this procedure writes nothing and must not be reused to write anything.
-- Columns: source, code_kind, code, display_name, part_type, sort_rank. The identifiers and the audit timestamps
--          are not part of the read contract.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_part_classifications_get;

CREATE PROCEDURE sp_waitlist_part_classifications_get()
SELECT
    source,
    code_kind,
    code,
    display_name,
    part_type,
    sort_rank
FROM waitlist_part_classifications
WHERE is_active = 1
ORDER BY
    source ASC,
    code_kind ASC,
    sort_rank ASC,
    code ASC;
