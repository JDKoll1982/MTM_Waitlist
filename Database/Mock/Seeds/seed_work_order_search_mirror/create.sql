-- ============================================================
-- Seed: seed_work_order_search_mirror
-- Database: mtm_mock
-- Engine:   MySQL 8.0
-- Kind:     Seed / create
-- Created:  2026-12-06
-- Feature:  the work order search dialog and sign-in by employee number (offline testability)
-- ============================================================
--
-- Purpose
-- -------
-- The baseline capture covers shapes 1-7 and `seed_generic_request_mirror` added 9-12, but two shapes that a
-- workflow reads on the way in were still empty on every mirror that has never been refreshed:
--
--   work_order_search (shape 8)     the "Find a Work Order" dialog, which is how the setup flow picks a job
--   employee_by_number (shape 3)    the plant lookup behind signing in with a four-digit number
--
-- With Infor Visual unreachable and those tables empty, the dialog answers "No open work orders match those
-- filters" no matter what is typed, and an employee number the store does not already hold cannot be resolved
-- at all. Both are real states of the product - an empty search is a legitimate answer - but neither can be
-- exercised, so the workflow they belong to cannot be tested off the plant network.
--
-- This artifact supplies a small, coherent, hand-authored set of rows for exactly those two shapes.
--
-- What it covers
-- --------------
--   work_order_search   (shape 8)  5 open work orders, each with the part, description and work centre its
--                                  `visual_work_order_lookup_result` row already carries
--   employee_by_number  (shape 3)  the employee numbers the seeded user profiles already hold
--
-- The walk these rows make possible (Visual unreachable, mirror answering):
--   1. Work order search dialog -> search `55300` -> WO-055300 is offered, with its part and work centre.
--   2. Search `074141` -> WO-074141 is offered, and choosing it fills the setup step's work order.
--   3. Search nothing -> the mirror's own open work orders list, newest want date first.
--   4. Sign-in -> type `9001` -> the plant lookup resolves it to Test Admin.
--
-- Content, not a capture
-- ----------------------
-- The work order numbers, parts, descriptions and work centres are the values the mirror already holds, so a
-- work order chosen here also has operations and subordinate parts to continue into. `customer_name` has no
-- source in this mirror at all - no other mirror table carries a customer - so the value used here is chosen
-- for readability and says nothing about the plant. Every row is marked `is_seed_content = 1`, which is what
-- lets the read-status surface report "seeded content, not yet refreshed" instead of inventing a cache age.
--
-- Re-runnable
-- -----------
-- `INSERT IGNORE` respects each mirror's primary and unique keys, so re-running neither duplicates rows nor
-- overwrites refreshed content. A successful refresh replaces each live table wholesale, so these rows
-- disappear then - which is the point: live data always wins once the plant system can be reached.
-- ============================================================

USE mtm_mock;

SET NAMES utf8mb4;

-- Shape 8: work_order_search
-- The three filter columns are the shape's declared inputs; they record the filters the row was captured under,
-- and the get procedure filters on the output columns rather than these. A search that names no part or
-- customer still has to be matched, so they are written empty.
INSERT IGNORE INTO `visual_work_order_search_result`
    (`work_order_text`, `part_filter`, `customer_filter`, `work_order`, `part_number`, `part_description`,
     `customer_name`, `work_center`, `status`, `want_date`, `refreshed_utc`, `is_seed_content`)
VALUES
    ('WO-055300', '', '', 'WO-055300', 'S16678',        'Arm, Center Suspension',            'Expo Drive', '500-GRP', 'U', '2026-12-09', '2026-12-06 00:00:00', 1),
    ('WO-074141', '', '', 'WO-074141', '78816603-PKG',  'Bracket, Upper Hood Hinge RH Assy', 'Expo Drive', '500-GRP', 'R', '2026-12-10', '2026-12-06 00:00:00', 1),
    ('WO-074610', '', '', 'WO-074610', '24375453-PKG',  'Bracket, Injector Coolant Line 11L','Expo Drive', '500-GRP', 'R', '2026-12-11', '2026-12-06 00:00:00', 1),
    ('WO-075101', '', '', 'WO-075101', 'A22-76574-000', 'Brkt-Step Mtg, HDEP, GATS, Fwd',    'Expo Drive', '500-GRP', 'R', '2026-12-12', '2026-12-06 00:00:00', 1),
    ('WO-075102', '', '', 'WO-075102', 'A22-76574-001', 'Brkt-Step Mtg, HDEP, GATS, Aft',    'Expo Drive', '500-GRP', 'R', '2026-12-12', '2026-12-06 00:00:00', 1);

-- Shape 3: employee_by_number
-- The numbers are the `employee_identifier` values the shipped user seed already writes, so the plant lookup
-- and the store agree about who a number belongs to rather than offering a name the store has never heard of.
INSERT IGNORE INTO `visual_employee_by_number_result`
    (`employee_number`, `first_name`, `last_name`, `refreshed_utc`, `is_seed_content`)
VALUES
    ('6229', 'John', 'Koll',             '2026-12-06 00:00:00', 1),
    ('9001', 'Test', 'Admin',            '2026-12-06 00:00:00', 1),
    ('9002', 'Test', 'Developer',        '2026-12-06 00:00:00', 1),
    ('9003', 'Test', 'Plant Manager',    '2026-12-06 00:00:00', 1),
    ('9004', 'Test', 'Setup Lead',       '2026-12-06 00:00:00', 1),
    ('9005', 'Test', 'Production Lead',  '2026-12-06 00:00:00', 1),
    ('9006', 'Test', 'Setup',            '2026-12-06 00:00:00', 1),
    ('9007', 'Test', 'Production',       '2026-12-06 00:00:00', 1),
    ('9008', 'Test', 'Material Handler', '2026-12-06 00:00:00', 1);
