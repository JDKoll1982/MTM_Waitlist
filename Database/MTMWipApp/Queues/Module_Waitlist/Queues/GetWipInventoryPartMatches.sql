-- ========================================
-- Module: Waitlist (generic work center request, stated part)
-- MySQL Queue Script: Get WIP Inventory Part Matches
-- Purpose: Return the part-and-operation pairs the WIP floor holds that a typed term matches, so the
--          generic part step completes a number the floor knows even when Infor Visual does not
--          (spec 017 FR-001, scenario 3 of user story 1).
-- Target: MTM WIP Application MySQL (mtm_wip_application_winforms)
-- Tables: inv_inventory (PartID, Operation, ItemType)
-- Parameters:
--   @PartNumber - the term to match. The exact number is returned first, then numbers containing it
--
-- LIVE ONLY, and no mirror: the floor is an operational store and is read live (constitution II).
--
-- ONE ROW PER (part, operation). The floor holds a part at several operations at once, and a sequence and
-- an operation are the same thing in this flow, so each place the part stands is its own choice: the
-- requester takes the part AND the operation it is standing at in one click.
--
-- QuantityOnHand is the floor's own stock for that pair, summed over every location it is held at, so the
-- card states it beside the number (owner direction, 2026-12-07). It is the same figure
-- GetWipOperationQuantity.sql answers for one operation, computed here for all of the term's matches in the
-- same read: the caller would otherwise ask the floor once per card, on every keystroke. A zero is a real
-- answer — the row exists because the floor holds the part somewhere, and a location holding none is still
-- a fact the card states rather than a gap.
--
-- The operation is normalized to the plant's sequence form: a numeric operation is returned without its
-- leading zeros ('020' -> '20', matching Visual's sequence numbering), and any other value — blank, NULL,
-- or the literal 'N/A' the floor also carries — is returned as an empty string so those rows collapse to
-- one card for the part with no operation named. The description for a pair comes from Infor Visual and is
-- not read here: the floor holds no operation descriptions.
--
-- LOCATE is used rather than LIKE so the term is matched literally. A part number holding '%' or '_'
-- must match those characters rather than being read as a pattern, and LOCATE takes no wildcards.
--
-- Dunnage rows (ItemType='Dunnage') are excluded for the same reason every other floor script excludes
-- them: they are packaging stock, not product.
-- ========================================

-- The grouped sums are placed in a derived table and ordered from outside it. Ordering by the select
-- aliases directly does not work here: `Operation` is also a real column of inv_inventory, so an ORDER BY
-- expression naming it binds to the ungrouped column and MySQL rejects the query under ONLY_FULL_GROUP_BY
-- (ERROR 1055). Outside the derived table it is a column of the derived table, so there is nothing to bind
-- to but the grouped value.
SELECT
    matches.PartNumber,
    matches.Operation,
    matches.QuantityOnHand
FROM (
    SELECT
        LTRIM(RTRIM(inv.PartID)) AS PartNumber,
        CASE
            WHEN LTRIM(RTRIM(inv.Operation)) REGEXP '^[0-9]+$'
                THEN CAST(CAST(LTRIM(RTRIM(inv.Operation)) AS UNSIGNED) AS CHAR)
            ELSE ''
        END AS Operation,
        CAST(COALESCE(SUM(inv.Quantity), 0) AS DECIMAL(18, 4)) AS QuantityOnHand
    FROM inv_inventory AS inv
    WHERE inv.PartID IS NOT NULL
      AND LTRIM(RTRIM(inv.PartID)) <> ''
      AND inv.ItemType <> 'Dunnage'
      AND (
          LTRIM(RTRIM(inv.PartID)) = LTRIM(RTRIM(@PartNumber))
          OR LOCATE(LTRIM(RTRIM(@PartNumber)), LTRIM(RTRIM(inv.PartID))) > 0
      )
    GROUP BY
        LTRIM(RTRIM(inv.PartID)),
        CASE
            WHEN LTRIM(RTRIM(inv.Operation)) REGEXP '^[0-9]+$'
                THEN CAST(CAST(LTRIM(RTRIM(inv.Operation)) AS UNSIGNED) AS CHAR)
            ELSE ''
        END
) AS matches
ORDER BY
    CASE WHEN matches.PartNumber = LTRIM(RTRIM(@PartNumber)) THEN 0 ELSE 1 END,
    matches.PartNumber,

    -- A part's real operations first, lowest sequence first, so the pair list reads in routing order.
    CASE WHEN matches.Operation = '' THEN 1 ELSE 0 END,
    CAST(matches.Operation AS UNSIGNED),
    matches.Operation
LIMIT 500;
