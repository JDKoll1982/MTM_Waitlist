-- ============================================================
-- Rollback Seed: seed_generic_request_mirror
-- Database: mtm_mock
-- ============================================================
--
-- Removes ONLY this artifact's seed content (is_seed_content = 1). Refreshed rows are kept, and the deletion
-- is restricted to the keys this seed writes so that a future seed covering the same shapes keeps its rows.
-- ============================================================

USE mtm_mock;

DELETE FROM visual_part_matches_result
WHERE is_seed_content = 1
  AND part_number IN ('13272-3994', 'A18-57345-000', '29507757', '485801', '78597A-ISE', '24 090 05');

DELETE FROM visual_part_sequences_result
WHERE is_seed_content = 1
  AND (part_number, sequence, sequence_source) IN (
        ('13272-3994', '10', 'OwnPart'),
        ('13272-3994', '10', 'Requirement'),
        ('A18-57345-000', '10', 'OwnPart'),
        ('29507757', '10', 'OwnPart'),
        ('29507757', '919', 'Requirement'),
        ('485801', '19', 'OwnPart'),
        ('78597A-ISE', '10', 'OwnPart'),
        ('24 090 05', '10', 'OwnPart'));

DELETE FROM visual_part_sequence_state_result
WHERE is_seed_content = 1
  AND (part_number, sequence) IN (
        ('13272-3994', '10'),
        ('A18-57345-000', '10'),
        ('29507757', '10'),
        ('29507757', '919'),
        ('485801', '19'),
        ('78597A-ISE', '10'),
        ('24 090 05', '10'));

DELETE FROM visual_die_search_result
WHERE is_seed_content = 1
  AND (term, die_number, association) IN (
        ('FGT0602-01', 'FGT0602-01', 'Die'),
        ('PART-9003', 'FGT0602-01', 'Explicit'),
        ('FGT0610-02', 'FGT0610-02', 'Die'),
        ('PART-9003', 'FGT0610-02', 'History'),
        ('13272-3994', 'FGT0602-01', 'History'),
        ('FGT0000602', 'FGT0000602', 'Die'));
