-- Create table: waitlist_part_classifications
-- Engine: MySQL 5.7
--
-- What a plant code means, in words a person reads, and the part kind it names.
--
-- Why a table
--   Infor Visual already classifies every part twice: `PART.PRODUCT_CODE` says which business the part belongs to
--   (`RM_PRESS` press raw material, `FG_PRESS` press-room finished goods, `EXP_PKG` packaging expense, …) and
--   `PART.COMMODITY_CODE` says what the part physically is (`M Matl Coil` coil stock, `M Matl Flat` flatstock,
--   `E Stamped Item` a stamped part, …). Neither column carries a description a person can read: measured on the
--   live install (VISUAL/MTMFG, 2026-12-01) `COMMODITY.DESCRIPTION` is empty for all 18 codes, and `PRODUCT`
--   descriptions are accounting headings ("PRESS RAW MATERIAL"). The application therefore read the commodity
--   strings as its own vocabulary and, where no code applied, guessed a kind from the part number's `MMC`/`MMF`
--   prefix. That guess misreads the plant's own data: `MMC` also holds flatstock parts and `MMF` holds coils.
--
--   So the conversion lives here instead: one row per code, naming the code in words and the part kind it means.
--   The application reads this table through `sp_waitlist_part_classifications_get` and no longer carries the
--   mapping in code.
--
-- `part_type` is the application's own vocabulary, spelled exactly as `MTM_Waitlist.Module_Settings.Models.
-- RequestPartType` spells its members, so the read needs no second conversion. `Unknown` is a real answer: it says
-- this code names no kind, which is what lets the other column decide instead of one column overriding the other.
--
-- `code_kind` separates the two Visual columns, because `PRODUCT_CODE` and `COMMODITY_CODE` are different
-- vocabularies that happen to share a table. `source` is here so a second system's codes can be carried later
-- without a schema change; every row shipped today is `InforVisual`.
--
-- The empty code is a row, not a hole
--   On the live install 285 of 8,895 parts carry no commodity code and 40 carry no product code at all, and a part
--   with neither is a legitimate part. The empty string is therefore a value this table names ("No commodity
--   code", kind Unknown) rather than a row the reader has to special-case.
--
-- Rows are seeded by Database/Seeds/Migrate/seed_waitlist_part_classifications, and re-running that seed keeps one
-- row per code.

USE mtm_waitlist;

SET NAMES utf8mb4;

CREATE TABLE IF NOT EXISTS waitlist_part_classifications (
    id BIGINT NOT NULL AUTO_INCREMENT,
    public_id CHAR(36) NOT NULL COMMENT 'Public UUID for the classification row.',
    source VARCHAR(32) NOT NULL DEFAULT 'InforVisual' COMMENT 'The system that sets this code. InforVisual for every row shipped today.',
    code_kind VARCHAR(16) NOT NULL COMMENT 'Product or Commodity: which of PART.PRODUCT_CODE and PART.COMMODITY_CODE the code is read from.',
    code VARCHAR(16) NOT NULL COMMENT 'The code exactly as the system spells it. The empty string is the "not set" code, which real parts carry.',
    display_name VARCHAR(80) NOT NULL COMMENT 'What a person reads for this code.',
    part_type VARCHAR(32) NOT NULL COMMENT 'The RequestPartType member this code names, spelled as the enum spells it. Unknown says this code names no kind and the other column decides.',
    sort_rank INT NOT NULL DEFAULT 0 COMMENT 'Order the codes are listed in where a screen lists them.',
    is_active TINYINT(1) NOT NULL DEFAULT 1 COMMENT 'Whether the code is still in use. A retired code keeps its row and stops being read.',
    created_utc DATETIME NOT NULL COMMENT 'UTC timestamp when the row was created.',
    updated_utc DATETIME NOT NULL COMMENT 'UTC timestamp of the last write.',
    PRIMARY KEY (id),
    UNIQUE KEY uq_waitlist_part_classifications_public_id (public_id),
    UNIQUE KEY uq_waitlist_part_classifications_code (source, code_kind, code),
    KEY idx_waitlist_part_classifications_part_type (part_type)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci COMMENT = 'What each plant part-classification code means, in words a person reads, and the part kind it names.';
