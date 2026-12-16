-- ========================================
-- Module: Setup
-- Queue Script: Get Work Order Notes
-- Purpose: Return the decoded work-order-level note and the selected operation's note for a work order,
--          so the Setup dunnage card can scan the notes for dunnage stated by the customer or planner.
-- Target: Infor Visual SQL Server (VISUAL / MTMFG)
-- Parameters:
--   @NormalizedWorkOrder - the `WO-######` key, matched verbatim against WORK_ORDER.BASE_ID
--   @SequenceNumber - the selected operation sequence (for example 20); work-order-level notes are returned too
--
-- Infor Visual stores these notes as binary `image` columns whose bytes are UTF-16LE text. Converting
-- BITS to varbinary(max), then to nvarchar(max), decodes the exact text the note editor wrote.
-- WORKORDER_BINARY holds the order-level note (TYPE 'D'); OPERATION_BINARY holds each operation's note
-- (TYPE 'D', keyed by SEQUENCE_NO). Only populated notes are returned.
-- ========================================

SET NOCOUNT ON;

DECLARE @NormalizedWorkOrderTrimmed nvarchar(30) = LTRIM(RTRIM(@NormalizedWorkOrder));
DECLARE @SequenceNumberNormalized nvarchar(20) = LTRIM(RTRIM(@SequenceNumber));
DECLARE @SequenceNumberInt smallint =
    CASE
        WHEN LEN(@SequenceNumberNormalized) > 0
            AND @SequenceNumberNormalized NOT LIKE '%[^0-9]%'
            THEN CONVERT(smallint, @SequenceNumberNormalized)
        ELSE -32768
    END;

SELECT
    'WorkOrder' AS NoteSource,
    LTRIM(RTRIM(CONVERT(nvarchar(max), CONVERT(varbinary(max), wb.BITS)))) AS NoteText
FROM WORK_ORDER AS wo
INNER JOIN WORKORDER_BINARY AS wb
    ON wb.WORKORDER_TYPE = wo.TYPE
    AND wb.WORKORDER_BASE_ID = wo.BASE_ID
    AND wb.WORKORDER_LOT_ID = wo.LOT_ID
    AND wb.WORKORDER_SPLIT_ID = wo.SPLIT_ID
    AND wb.WORKORDER_SUB_ID = wo.SUB_ID
WHERE
    wo.BASE_ID = @NormalizedWorkOrderTrimmed
    AND wb.TYPE = 'D'
    AND wb.BITS IS NOT NULL
    AND DATALENGTH(wb.BITS) > 0

UNION ALL

SELECT
    'Operation' AS NoteSource,
    LTRIM(RTRIM(CONVERT(nvarchar(max), CONVERT(varbinary(max), ob.BITS)))) AS NoteText
FROM WORK_ORDER AS wo
INNER JOIN OPERATION_BINARY AS ob
    ON ob.WORKORDER_TYPE = wo.TYPE
    AND ob.WORKORDER_BASE_ID = wo.BASE_ID
    AND ob.WORKORDER_LOT_ID = wo.LOT_ID
    AND ob.WORKORDER_SPLIT_ID = wo.SPLIT_ID
    AND ob.WORKORDER_SUB_ID = wo.SUB_ID
WHERE
    wo.BASE_ID = @NormalizedWorkOrderTrimmed
    AND ob.SEQUENCE_NO = @SequenceNumberInt
    AND ob.TYPE = 'D'
    AND ob.BITS IS NOT NULL
    AND DATALENGTH(ob.BITS) > 0;
