-- ========================================
-- Module: Mock cache (Module_Mock)
-- Population Script: Work order notes (shape 13 of 13: work_order_notes)
-- Purpose: Produce the COMPLETE mirror snapshot for shape 13 in one set-based read.
-- Target: Infor Visual SQL Server (VISUAL / MTMFG)
-- Parameters: none (the driver population is enumerated here, not supplied by the caller)
--
-- Scope: every ADDRESSABLE open work order (STATUS in 'R','U','F'; the same guard as the other Setup
--        populations), its work-order-level note under the empty sequence key (returned for every selected
--        operation), and each operation's note keyed by its SEQUENCE_NO.
--
-- Projection contract (must match VisualReadShapeCatalog + sp_visual_work_order_notes_refresh):
--   NormalizedWorkOrder, SequenceNumber (input keys), NoteSource, NoteText (outputs).
-- GetWorkOrderNotes.sql is the per-key live read this projection is copied from.
-- ========================================

SET NOCOUNT ON;

SELECT
    LTRIM(RTRIM(wo.BASE_ID)) AS NormalizedWorkOrder,
    '' AS SequenceNumber,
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
    wo.STATUS IN ('R', 'U', 'F')
    AND wo.BASE_ID IS NOT NULL
    AND LEN(LTRIM(RTRIM(wo.BASE_ID))) = 9
    AND LTRIM(RTRIM(wo.BASE_ID)) LIKE 'WO-%'
    AND SUBSTRING(LTRIM(RTRIM(wo.BASE_ID)), 4, 6) NOT LIKE '%[^0-9]%'
    AND wb.TYPE = 'D'
    AND wb.BITS IS NOT NULL
    AND DATALENGTH(wb.BITS) > 0

UNION ALL

SELECT
    LTRIM(RTRIM(wo.BASE_ID)) AS NormalizedWorkOrder,
    CONVERT(nvarchar(20), ob.SEQUENCE_NO) AS SequenceNumber,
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
    wo.STATUS IN ('R', 'U', 'F')
    AND wo.BASE_ID IS NOT NULL
    AND LEN(LTRIM(RTRIM(wo.BASE_ID))) = 9
    AND LTRIM(RTRIM(wo.BASE_ID)) LIKE 'WO-%'
    AND SUBSTRING(LTRIM(RTRIM(wo.BASE_ID)), 4, 6) NOT LIKE '%[^0-9]%'
    AND ob.TYPE = 'D'
    AND ob.SEQUENCE_NO IS NOT NULL
    AND ob.BITS IS NOT NULL
    AND DATALENGTH(ob.BITS) > 0;
