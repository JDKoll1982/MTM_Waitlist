-- Rollback seed: seed_waitlist_part_classifications
-- Engine: MySQL 5.7
--
-- Removes the rows this seed owns and nothing else: the codes are the plant's, so a rollback leaves the table in
-- place for whoever writes them next.

USE mtm_waitlist;

DELETE FROM waitlist_part_classifications
WHERE source = 'InforVisual';
