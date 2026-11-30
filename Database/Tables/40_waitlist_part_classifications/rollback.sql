-- Rollback table: waitlist_part_classifications
-- Engine: MySQL 5.7
--
-- Drops the part-classification conversion. The application falls back to the mapping it ships in code when the
-- table is absent or empty, so a rollback leaves the screens working and only loses the plant's own wording.

USE mtm_waitlist;

DROP TABLE IF EXISTS waitlist_part_classifications;
