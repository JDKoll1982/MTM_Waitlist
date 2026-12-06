-- ============================================================
-- Seed: seed_work_order_search_mirror
-- Database: mtm_mock
-- Engine:   MySQL 8.0
-- Kind:     Seed / rollback
-- Created:  2026-12-06
-- ============================================================
--
-- Removes exactly what `create.sql` inserted, matched on the seed marker and the row's own natural key, so a
-- row that arrived from a successful refresh - which carries `is_seed_content = 0` - is never deleted by a
-- rollback. The mirror is disposable: an empty table is a legitimate state, so deleting nothing is not an error.
-- ============================================================

USE mtm_mock;

SET NAMES utf8mb4;

DELETE FROM visual_work_order_search_result
WHERE is_seed_content = 1
  AND work_order IN (
        'WO-055300',
        'WO-074141',
        'WO-074610',
        'WO-075101',
        'WO-075102');

DELETE FROM visual_employee_by_number_result
WHERE is_seed_content = 1
  AND employee_number IN (
        '6229',
        '9001',
        '9002',
        '9003',
        '9004',
        '9005',
        '9006',
        '9007',
        '9008');
