-- ============================================================
-- Seed: seed_generic_request_mirror
-- Database: mtm_mock
-- Engine:   MySQL 8.0
-- Kind:     Seed / create
-- Created:  2026-12-05
-- Feature:  generic work centre request (offline testability)
-- ============================================================
--
-- Purpose
-- -------
-- The baseline seed (`seed_visual_mirror_baseline`) is a capture of shapes 1-7, and the capture script still
-- enumerates only those seven. The generic work centre request reads four shapes that arrived afterwards —
-- 9 (part_matches), 10 (part_sequences), 11 (part_sequence_state) and 12 (die_search) — plus shape 7
-- (part_warehouse_quantities). On a mirror that has never been refreshed, those four tables are empty, so with
-- Infor Visual unreachable the part step answers "nothing typed matches", the sequence step has nothing to
-- offer, and the die step answers "no die matches". The request cannot be exercised at all.
--
-- This artifact supplies a small, coherent, hand-authored set of rows for exactly those shapes so the generic
-- request is testable off the plant network. It is CONTENT, not a capture: the part, sequence and state values
-- are chosen to match each other and to line up with shape 7 rows already in the baseline capture, so a part
-- the search offers also has a quantity to report.
--
-- What it covers
-- --------------
--   part_matches (shape 9)         6 parts, each with the plant's own product/commodity codes
--   part_sequences (shape 10)      8 rows over 5 parts, with own-part and requirement relations
--   part_sequence_state (shape 11) 7 rows, one per (part, sequence) listed by shape 10
--   die_search (shape 12)          6 rows: two die numbers, part associations, and the bare-number retry
--
-- The walk these rows make possible (Visual unreachable, mirror answering):
--   1. Part step -> type `13272` -> 13272-3994 is offered (shape 9).
--   2. Sequences -> 10, named by the part's own order and by a requirement (shape 10, merged by the step).
--   3. Quantity  -> sequence 10 is open (R), so the floor is asked and answers zero (a real answer).
--   4. Part `A18-57345-000` sequence 10 is closed (C), so the part-wide Visual quantity is reported
--      (shape 7: 123,311).
--   5. `78597A-ISE` sequence 10 is cancelled-only and is deliberately not offered.
--   6. Die step   -> `FGT0602-01` finds its die, `PART-9003` finds two, and `602` finds the padded die
--      number FGT0000602.
--
-- Re-runnable
-- -----------
-- `INSERT IGNORE` respects each mirror's primary and unique keys, so re-running neither duplicates rows nor
-- overwrites refreshed content. Every row carries `is_seed_content = 1`, which is what lets the read-status
-- surface say "seeded content, not yet refreshed" rather than fabricating a cache age (FR-017, FR-022).
-- A successful refresh replaces each live table wholesale, so these rows disappear then.
-- ============================================================

USE mtm_mock;

SET NAMES utf8mb4;

-- Shape 9: part_matches
-- One row per part. `term` is the shape's declared input and holds the part's own number, exactly as the
-- population read projects it; the get procedure filters on the output column.
-- `warehouse_quantity` is the part-wide stock the completion card states, and is the same figure
-- `visual_part_warehouse_quantities_result` holds for the part, so the card and the quantity step agree.
INSERT IGNORE INTO `visual_part_matches_result`
    (`term`, `part_number`, `description`, `product_code`, `commodity_code`, `warehouse_quantity`, `refreshed_utc`, `is_seed_content`)
VALUES
    ('13272-3994',     '13272-3994',     'Plate',                            'FG_PRESS', 'E Stamped Item', 130215.0000, '2026-12-05 00:00:00', 1),
    ('A18-57345-000',  'A18-57345-000',  'Plate Assy-nut, B Plr, Grab Hdl',  'FG_PRESS', 'E Assy Item',    123311.0000, '2026-12-05 00:00:00', 1),
    ('29507757',       '29507757',       'Bracket-Shipping, Converter',      'FG_PRESS', 'E Stamped Item',  43264.0000, '2026-12-05 00:00:00', 1),
    ('485801',         '485801',         'Supp, PP, 60-160XP',               'FG_PRESS', 'E Mach Item',     45321.0000, '2026-12-05 00:00:00', 1),
    ('78597A-ISE',     '78597A-ISE',     'Shredder, Rotating CPL',           'FG_PRESS', 'E Assy Item',     78008.0000, '2026-12-05 00:00:00', 1),
    ('24 090 05',      '24 090 05',      'Lever, Choke',                     'FG_PRESS', 'E Mach Item',     60398.0000, '2026-12-05 00:00:00', 1);

-- Shape 10: part_sequences
-- One row per (part, sequence, relation). The descriptions are the operation's shop resource, as the live read
-- answers them. Sequence 10 of 13272-3994 is named by both relations, which the part step merges into one
-- option carrying both sources.
INSERT IGNORE INTO `visual_part_sequences_result`
    (`part_number`, `sequence`, `description`, `operation_status`, `is_last_operation`, `next_resource`,
     `cancelled_only`, `sequence_source`, `refreshed_utc`, `is_seed_content`)
VALUES
    ('13272-3994',    '10',  'Operation 10 / 100-03',    'R', 1, '',                0, 'OwnPart',     '2026-12-05 00:00:00', 1),
    ('13272-3994',    '10',  'Operation 10 / 100-03',    'R', 1, '',                0, 'Requirement', '2026-12-05 00:00:00', 1),
    ('A18-57345-000', '10',  'Operation 10 / 100-03',    'C', 1, '',                0, 'OwnPart',     '2026-12-05 00:00:00', 1),
    ('29507757',      '10',  'Operation 10 / 100-12',    'R', 0, 'Outside Service', 0, 'OwnPart',     '2026-12-05 00:00:00', 1),
    ('29507757',      '919', 'Operation 919 / V880-GRP', 'U', 1, '',                0, 'Requirement', '2026-12-05 00:00:00', 1),
    ('485801',        '19',  'Operation 19 / 100-16',    'C', 1, '',                0, 'OwnPart',     '2026-12-05 00:00:00', 1),
    ('78597A-ISE',    '10',  'Operation 10 / 100-25',    'X', 0, '',                1, 'OwnPart',     '2026-12-05 00:00:00', 1),
    ('24 090 05',     '10',  'Operation 10 / 100-1806',  'R', 1, '',                0, 'OwnPart',     '2026-12-05 00:00:00', 1);

-- Shape 11: part_sequence_state
-- At most one row per (part, sequence): the operation that speaks for the sequence, from the OPEN order's
-- operation where there is one. The quantity step classifies the status against RequestDispositionStatusCodes:
-- R/U are open (floor owns the quantity), C is closed (Visual owns it).
INSERT IGNORE INTO `visual_part_sequence_state_result`
    (`part_number`, `sequence`, `operation_status`, `is_last_operation`, `next_resource`,
     `refreshed_utc`, `is_seed_content`)
VALUES
    ('13272-3994',    '10',  'R', 1, '',                '2026-12-05 00:00:00', 1),
    ('A18-57345-000', '10',  'C', 1, '',                '2026-12-05 00:00:00', 1),
    ('29507757',      '10',  'R', 0, 'Outside Service', '2026-12-05 00:00:00', 1),
    ('29507757',      '919', 'U', 1, '',                '2026-12-05 00:00:00', 1),
    ('485801',        '19',  'C', 1, '',                '2026-12-05 00:00:00', 1),
    ('78597A-ISE',    '10',  'X', 0, '',                '2026-12-05 00:00:00', 1),
    ('24 090 05',     '10',  'R', 1, '',                '2026-12-05 00:00:00', 1);

-- Shape 12: die_search
-- One row per (term, die, association). The term is what a die can be found BY: the die's own number for a
-- direct match, the part's number for an association. Association drives the read's precedence
-- (Die, then Explicit, then History). `602` is answered by the bare-number retry, which pads the typed number
-- to the plant's ten-character die-number form.
INSERT IGNORE INTO `visual_die_search_result`
    (`term`, `die_number`, `description`, `association`, `part_number`, `location`, `refreshed_utc`, `is_seed_content`)
VALUES
    ('FGT0602-01', 'FGT0602-01', 'BASE DIE',   'Die',      '',            'U-B0-01', '2026-12-05 00:00:00', 1),
    ('PART-9003',  'FGT0602-01', 'BASE DIE',   'Explicit', 'PART-9003',   'U-B0-01', '2026-12-05 00:00:00', 1),
    ('FGT0610-02', 'FGT0610-02', 'PIERCE DIE', 'Die',      '',            'U-B0-02', '2026-12-05 00:00:00', 1),
    ('PART-9003',  'FGT0610-02', 'PIERCE DIE', 'History',  'PART-9003',   'U-B0-02', '2026-12-05 00:00:00', 1),
    ('13272-3994', 'FGT0602-01', 'BASE DIE',   'History',  '13272-3994',  'U-B0-01', '2026-12-05 00:00:00', 1),
    ('FGT0000602', 'FGT0000602', 'TRIM DIE',   'Die',      '',            'U-B0-03', '2026-12-05 00:00:00', 1);
