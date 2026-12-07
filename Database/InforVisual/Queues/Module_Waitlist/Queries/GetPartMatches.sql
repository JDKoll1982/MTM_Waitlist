-- ========================================
-- Module: Waitlist (incorrect part, fuzzy search)
-- Queue Script: Get Part Matches
-- Purpose: Return the parts a term matches: the part whose number IS the term, and every part whose
--          number CONTAINS the term, so the operator correcting an incorrect part can pick the right
--          one instead of typing free text (FR-082, FR-083). The part's description travels with each
--          row, so a completion the requester picks can be drawn as a number and a line of words
--          (spec 017 FR-001).
-- Target: Infor Visual SQL Server (VISUAL / MTMFG)
-- Template: Module_Waitlist GetInventoryLocations.sql (PART table, verbatim/verbatim-contains match)
-- Parameters:
--   @Term - the term to match, already upper-cased and zero-padded by the application when it starts
--           with a known part-number prefix (MMC coil, MMF flatstock, FGT die). The application's input
--           rule is PartMatchSearchInput.Normalize; this script matches what it is handed.
--
-- TWO CALLERS, TWO RULES. PartMatchSearchService (the incorrect-part screen) reads this script live only and
-- never reaches for cached rows, which is what FR-084 protects for that screen: a stale part list must not
-- decide a correction. The generic work centre request's part page reads the same question through read shape
-- 9 (part_matches), which attempts this read and serves the mtm_mock mirror when the plant system cannot be
-- reached, so a requester can still complete a part number off the plant network. The mirror's population read
-- is Database/InforVisual/Queues/Module_Mock/Populations/part_matches_population.sql, and it must keep this
-- projection and this ordering identical or the cached answer stops being the same answer (FR-004).
--
-- The exact match is returned FIRST when it exists. The caller resolves it at once in that case rather
-- than offering a list, which is the rule FR-083 asks for; ordering it first means the same answer is
-- visible to a person reading this script's output by hand.
--
-- The plant's CLASSIFICATION travels with each row
--   ProductCode and CommodityCode are PART.PRODUCT_CODE and PART.COMMODITY_CODE: what business the part
--   belongs to and what it physically is. The part step asks them because it has to know whether the
--   accepted number is a coil or a flatstock (stocked as whole pieces, at no sequence) or an inventoried
--   part standing at an operation, and the plant's own codes answer that while a prefix guess does not —
--   `MMC` also holds flatstock parts and `MMF` holds coils on this install. The words a person reads for
--   each code come from the application's waitlist_part_classifications table, not from this script.
--
-- WarehouseQuantity is the part's own stock summed over every location, so a completion can state what is
-- on hand beside the number (owner direction, 2026-12-07). It is the same figure GetPartWarehouseQuantities.sql
-- answers for one part, computed here for all of the term's matches in the same read: the caller would otherwise
-- ask Visual once per card, on every keystroke. A part known but stocked nowhere answers zero, exactly as that
-- script does. The sum is applied per matched part with OUTER APPLY, so it costs nothing for a part the term
-- never matches.
--
-- LIKE wildcards a part number could contain are escaped, so a term holding '%', '_' or '[' matches those
-- characters rather than being read as a pattern.
-- ========================================

SET NOCOUNT ON;

-- Wide enough that neither the term nor its escaped pattern is silently truncated: PART.ID holds at most
-- PartPictureLayout.MaxPartNumberLength (190) characters, and escaping can triple a wildcard character.
DECLARE @TermNormalized nvarchar(190) = LTRIM(RTRIM(@Term));

DECLARE @ContainsPattern nvarchar(580) =
    '%' + REPLACE(REPLACE(REPLACE(@TermNormalized, '[', '[[]'), '%', '[%]'), '_', '[_]') + '%';

SELECT TOP (200)
    part.ID AS PartNumber,
    LTRIM(RTRIM(part.DESCRIPTION)) AS Description,
    LTRIM(RTRIM(ISNULL(part.PRODUCT_CODE, ''))) AS ProductCode,
    LTRIM(RTRIM(ISNULL(part.COMMODITY_CODE, ''))) AS CommodityCode,
    CAST(COALESCE(stock.WarehouseQuantity, 0) AS decimal(18, 4)) AS WarehouseQuantity
FROM PART AS part
OUTER APPLY
(
    SELECT SUM(pl.QTY) AS WarehouseQuantity
    FROM PART_LOCATION AS pl
    WHERE pl.PART_ID = part.ID
) AS stock
WHERE
    part.ID IS NOT NULL
    AND part.ID <> ''
    AND (
        part.ID = @TermNormalized
        OR part.ID LIKE @ContainsPattern
    )
ORDER BY
    CASE WHEN part.ID = @TermNormalized THEN 0 ELSE 1 END,
    part.ID;
