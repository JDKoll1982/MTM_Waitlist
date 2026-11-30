-- Seed: seed_waitlist_part_classifications
-- Engine: MySQL 5.7
--
-- The plant's part-classification codes, named in words and mapped to the part kind each one means.
--
-- Where the codes come from
--   Read from the live install (VISUAL/MTMFG, 2026-12-01) rather than invented: `SELECT COMMODITY_CODE, COUNT(*)
--   FROM PART GROUP BY COMMODITY_CODE` returned 16 codes across 8,895 parts (plus 285 parts with no code) and
--   `SELECT PRODUCT_CODE, …` returned 10 codes (plus 40 parts with none). Every one of them is a row here, so no
--   part the plant already holds falls outside the conversion.
--
-- The part kind column
--   `part_type` spells a member of `RequestPartType` exactly. Where a code names no kind — a press-room finished
--   good is a stamped or assembled part, not a kind of its own — the row says `Unknown`, and the application then
--   lets the other column decide. That is the whole precedence rule the classifier applies, and it is why
--   `EXP_*` product codes outrank the commodity: a packaging expense is an expense whatever material it is made of.
--
-- The customer-supplied exception
--   `M Matl Cust Sup` says only that the customer supplied the material, so the classifier still separates coil,
--   flatstock and bar from the commodity and the number's own prefix (`MMCCS`, `MMFCS`, `MMRCS`), and falls back to
--   the description's first material word. That rule needs the part's text, so it stays in code and this table
--   supplies only the words for the code itself.
--
-- Re-running
--   `ON DUPLICATE KEY UPDATE` against the (source, code_kind, code) twin, so a second run refreshes the wording and
--   the kind and never makes a second row.

USE mtm_waitlist;

SET NAMES utf8mb4;

INSERT INTO
    waitlist_part_classifications (
        public_id,
        source,
        code_kind,
        code,
        display_name,
        part_type,
        sort_rank,
        is_active,
        created_utc,
        updated_utc
    )
VALUES
    -- Commodity codes: what a part physically is.
    (UUID(), 'InforVisual', 'Commodity', 'M Matl Coil', 'Coil stock', 'Coil', 10, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', 'S Matl Coil', 'Customer coil stock', 'Coil', 20, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', 'M Matl Flat', 'Flatstock', 'Flatstock', 30, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', 'M Matl Round', 'Bar and round stock', 'BarRound', 40, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', 'M Matl Net-Shap', 'Net-shape material', 'RawOther', 50, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', 'S Matl Net-Shap', 'Customer net-shape material', 'RawOther', 60, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', 'M Matl Misc', 'Other raw material', 'RawOther', 70, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', 'M Matl Cust Sup', 'Customer-supplied material', 'CustomerSupplied', 80, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', 'M Fast Fastener', 'Fasteners and hardware', 'Hardware', 90, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', 'E Stamped Item', 'Stamped part', 'StampedPart', 100, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', 'E Assy Item', 'Welded or assembled part', 'Assembly', 110, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', 'E Mach Item', 'Machined part', 'MachinedPart', 120, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', 'T MFG Use Tools', 'Tooling and fixtures', 'Tooling', 130, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', 'M Die Punch', 'Die punch', 'DieComponent', 140, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', 'E Tooling', 'Die-shop tooling', 'DieComponent', 150, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', 'E Trim Tooling', 'Trim tooling', 'DieComponent', 160, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', 'E Fixture Item', 'Fixture', 'Tooling', 170, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', 'E Repair Item', 'Repair item', 'Tooling', 180, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Commodity', '', 'No commodity code', 'Unknown', 900, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    -- Product codes: which business the part belongs to. Only the expense families and the tooling family name a
    -- kind of their own; the rest defer to the commodity.
    (UUID(), 'InforVisual', 'Product', 'RM_PRESS', 'Press raw material', 'Unknown', 10, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Product', 'RM_DIE', 'Die raw material', 'Unknown', 20, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Product', 'FG_PRESS', 'Press-room finished goods', 'Unknown', 30, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Product', 'FG_DIE', 'Die-shop finished goods', 'Unknown', 40, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Product', 'MFG_TOOLING', 'Manufacturing tooling and fixtures', 'Tooling', 50, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Product', 'EXP_PKG', 'Packaging expense', 'Expense', 60, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Product', 'EXP_COOLANT', 'Coolant expense', 'Expense', 70, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Product', 'EXP_SUPPLIES', 'Supplies expense', 'Expense', 80, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Product', 'EXP_TOOLING', 'Tooling expense', 'Expense', 90, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP()),
    (UUID(), 'InforVisual', 'Product', '', 'No product code', 'Unknown', 900, 1, UTC_TIMESTAMP(), UTC_TIMESTAMP())
ON DUPLICATE KEY UPDATE
    display_name = VALUES(display_name),
    part_type = VALUES(part_type),
    sort_rank = VALUES(sort_rank),
    is_active = VALUES(is_active),
    updated_utc = VALUES(updated_utc);
