-- ========================================
-- Module: Setup
-- Queue Script: Get Subordinate Parts
-- Purpose: Resolve subordinate parts for the selected work order, part, and sequence
-- Target: Infor Visual SQL Server (VISUAL / MTMFG)
-- Parameters:
--   @NormalizedWorkOrder - the `WO-######` key, matched verbatim against WORK_ORDER.BASE_ID
--   @PartNumber
--   @SequenceNumber
--
-- Output note (specs/012-waitlist-card-layout, FR-088): for an `MMC` subordinate row -- the coil -- this
-- READ's `Description` IS the coil's description, so the waitlist job snapshot resolves the coil's
-- `Coil description` cell from here instead of a second read. The coil's `Average coil weight` is
-- deliberately NOT projected here: VISUAL's `PART.WEIGHT` is a single figure the plant keeps against the
-- part, while the card must show the average the receiving store has actually weighed, pooled over that
-- part's receiving history. That value comes from `sp_receiving_history_average_coil_weight` in
-- `mtm_receiving_application` (FR-030, FR-041, FR-054). The cached copy of this shape carries the same
-- columns: Database/InforVisual/Queues/Module_Mock/Populations/subordinate_parts_population.sql stays
-- identical to this projection, and the mirror table and the shape catalog move with it.
--
-- Two additions (email rules, 2026-12-16):
--   * User10 (PART.USER_10) joins the projection so the scrap-type scan can read the material description
--     of a subordinate part, which is where the scrap name lives when USER_8 is not a `Scrap = ...` value.
--   * A WIP row (Category 'WIP') is returned for the work order's own part whenever the selected operation
--     has a previous production operation (the next lower sequence, never sequence 5 -- Die Maintenance).
--     The requirements of a sequence are bound to that sequence, but the part itself flows op to op.
-- ========================================

SET NOCOUNT ON;

-- Matches the BASE_ID verbatim: the application sends only the canonical `WO-######` key (it accepts
-- lenient operator input and autoformats it first; operator decision 2026-09-12, task T144) and passes
-- that same string to both this live read and the cached
-- copy. The former stripped-base-id fallback resolved bare `M`-family orders the application can no
-- longer ask for and could return a DIFFERENT order than the cache served (T144 collisions).
DECLARE @NormalizedWorkOrderTrimmed nvarchar(30) = LTRIM(RTRIM(@NormalizedWorkOrder));

DECLARE @SequenceNumberNormalized nvarchar(20) = LTRIM(RTRIM(@SequenceNumber));
DECLARE @SequenceNumberInt smallint =
    CASE
        WHEN LEN(@SequenceNumberNormalized) > 0
            AND @SequenceNumberNormalized NOT LIKE '%[^0-9]%'
            THEN CONVERT(smallint, @SequenceNumberNormalized)
        ELSE -32768
    END;

SELECT DISTINCT
    CASE
        WHEN req.PART_ID LIKE 'MMC%' THEN 'Coil'
        WHEN req.PART_ID LIKE 'FGT%' THEN 'Die'
        WHEN req.PART_ID LIKE 'MMF%' THEN 'Flatstock'
        ELSE 'Component'
    END AS Category,
    req.PART_ID AS PartNumber,
    CASE
        WHEN req.PART_ID LIKE 'FGT%'
            AND COALESCE(part.DESCRIPTION, '') = 'Die still needs location'
            THEN 'No Die'
        ELSE COALESCE(part.DESCRIPTION, '')
    END AS Description,
    CASE
        WHEN req.PART_ID LIKE 'MMC%' THEN COALESCE(NULLIF(req.LOCATION_ID, ''), NULLIF(pl.LOCATION_ID, ''), NULLIF(wh.DESCRIPTION, ''), '')
        -- A die is not inventoried: PART_SITE.QTY_ON_HAND is 0 and every PART_LOCATION row for it carries
        -- QTY 0, so ranking those rows by quantity is meaningless and picked an arbitrary location
        -- (alphabetically first among several zero-quantity rows). A die's real home location is the part's
        -- PRIMARY location. Verified against MTMFG: FGT0602-01 has PRIMARY_LOC_ID 'U-B0-01', while its six
        -- zero-quantity PART_LOCATION rows would otherwise have yielded 'S-D0-12'.
        WHEN req.PART_ID LIKE 'FGT%' THEN COALESCE(NULLIF(site.PRIMARY_LOC_ID, ''), NULLIF(req.LOCATION_ID, ''), '')
        WHEN req.PART_ID LIKE 'MMF%' THEN COALESCE(NULLIF(req.LOCATION_ID, ''), NULLIF(pl.LOCATION_ID, ''), NULLIF(wh.DESCRIPTION, ''), '')
        ELSE ''
    END AS Location,
    COALESCE(NULLIF(part.USER_8, ''), '') AS User8,
    COALESCE(NULLIF(part.USER_10, ''), '') AS User10,
    CAST(COALESCE(pl.QTY, part.QTY_ON_HAND, 0) AS decimal(20, 8)) AS OnHandQuantity
FROM WORK_ORDER AS wo
INNER JOIN REQUIREMENT AS req
    ON req.WORKORDER_TYPE = wo.TYPE
    AND req.WORKORDER_BASE_ID = wo.BASE_ID
    AND req.WORKORDER_LOT_ID = wo.LOT_ID
    AND req.WORKORDER_SPLIT_ID = wo.SPLIT_ID
    AND req.WORKORDER_SUB_ID = wo.SUB_ID
LEFT JOIN PART AS part
    ON part.ID = req.PART_ID
-- PART_LOCATION carries one row per STORAGE LOCATION, so a part stocked in several locations within
-- one warehouse appears many times (one part has 26 rows in warehouse 002, 25 of them empty). Joining
-- it directly multiplied the result, and because the copies differed in Location/OnHandQuantity the
-- outermost SELECT DISTINCT could not collapse them — the Setup screen would list that subordinate
-- part once per location. Collapse to ONE row per part+warehouse, deterministically the location
-- holding the most stock and ties broken by location id, preserving single-location semantics.
LEFT JOIN (
    SELECT
        PART_ID,
        WAREHOUSE_ID,
        LOCATION_ID,
        QTY,
        ROW_NUMBER() OVER (
            PARTITION BY PART_ID, WAREHOUSE_ID
            ORDER BY QTY DESC, LOCATION_ID ASC) AS stock_rank
    FROM PART_LOCATION
) AS pl
    ON pl.PART_ID = req.PART_ID
    AND pl.WAREHOUSE_ID = req.WAREHOUSE_ID
    AND pl.stock_rank = 1
LEFT JOIN WAREHOUSE AS wh
    ON wh.ID = COALESCE(req.WAREHOUSE_ID, pl.WAREHOUSE_ID)
-- A die's home location is its PRIMARY location, which lives on PART_SITE, not on a stock row.
-- OUTER APPLY with TOP 1 keeps this to a single row per requirement: a part can carry a PART_SITE row per
-- site, so joining the table directly would multiply the results exactly the way the PART_LOCATION join
-- used to (the extra rows share this read's dedupe key and SELECT DISTINCT cannot collapse them).
OUTER APPLY (
    SELECT TOP 1 ps.PRIMARY_LOC_ID
    FROM PART_SITE AS ps
    WHERE ps.PART_ID = req.PART_ID
        AND NULLIF(ps.PRIMARY_LOC_ID, '') IS NOT NULL
    ORDER BY ps.SITE_ID
) AS site
WHERE
    wo.BASE_ID = @NormalizedWorkOrderTrimmed
    AND wo.PART_ID = @PartNumber
    AND req.OPERATION_SEQ_NO = @SequenceNumberInt
    AND req.PART_ID IS NOT NULL

UNION ALL

-- WIP row (email rule, 2026-12-16): the REQUIREMENT table links a component to one sequence, but the part
-- itself flows op to op. So an operation also consumes the WIP produced by the NEXT LOWER operation --
-- the previous production sequence -- which is the work order's own part. Sequence 5 is Die Maintenance
-- (the die shop code 500-GRP), not a production step, so it is never shown as that previous operation
-- and the die-shop step itself is not given a WIP row. The first production operation therefore gets
-- none. The on-hand figure is the same formula the requirement rows use (the top location's quantity,
-- falling back to PART.QTY_ON_HAND).
SELECT DISTINCT
    'WIP' AS Category,
    wo.PART_ID AS PartNumber,
    COALESCE(ownPart.DESCRIPTION, '') AS Description,
    COALESCE(NULLIF(ownSite.PRIMARY_LOC_ID, ''), '') AS Location,
    COALESCE(NULLIF(ownPart.USER_8, ''), '') AS User8,
    COALESCE(NULLIF(ownPart.USER_10, ''), '') AS User10,
    CAST(COALESCE(ownStock.QTY, ownPart.QTY_ON_HAND, 0) AS decimal(20, 8)) AS OnHandQuantity
FROM WORK_ORDER AS wo
LEFT JOIN PART AS ownPart
    ON ownPart.ID = wo.PART_ID
OUTER APPLY (
    SELECT TOP 1 ps.PRIMARY_LOC_ID
    FROM PART_SITE AS ps
    WHERE ps.PART_ID = wo.PART_ID
        AND NULLIF(ps.PRIMARY_LOC_ID, '') IS NOT NULL
    ORDER BY ps.SITE_ID
) AS ownSite
OUTER APPLY (
    SELECT TOP 1 pl2.QTY
    FROM PART_LOCATION AS pl2
    WHERE pl2.PART_ID = wo.PART_ID
    ORDER BY pl2.QTY DESC, pl2.LOCATION_ID ASC
) AS ownStock
WHERE
    wo.BASE_ID = @NormalizedWorkOrderTrimmed
    AND wo.PART_ID = @PartNumber
    AND @SequenceNumberInt <> 5
    AND NOT EXISTS (
        SELECT 1
        FROM REQUIREMENT AS dup
        WHERE dup.WORKORDER_TYPE = wo.TYPE
            AND dup.WORKORDER_BASE_ID = wo.BASE_ID
            AND dup.WORKORDER_LOT_ID = wo.LOT_ID
            AND dup.WORKORDER_SPLIT_ID = wo.SPLIT_ID
            AND dup.WORKORDER_SUB_ID = wo.SUB_ID
            AND dup.OPERATION_SEQ_NO = @SequenceNumberInt
            AND dup.PART_ID = wo.PART_ID
    )
    AND EXISTS (
        SELECT 1
        FROM OPERATION AS prevOp
        WHERE prevOp.WORKORDER_TYPE = wo.TYPE
            AND prevOp.WORKORDER_BASE_ID = wo.BASE_ID
            AND prevOp.WORKORDER_LOT_ID = wo.LOT_ID
            AND prevOp.WORKORDER_SPLIT_ID = wo.SPLIT_ID
            AND prevOp.WORKORDER_SUB_ID = wo.SUB_ID
            AND prevOp.SEQUENCE_NO < @SequenceNumberInt
            AND prevOp.SEQUENCE_NO <> 5
    )
ORDER BY
    Category,
    PartNumber;