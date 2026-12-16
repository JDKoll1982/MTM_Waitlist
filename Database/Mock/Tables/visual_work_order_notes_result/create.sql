-- ============================================================
-- Object:      visual_work_order_notes_result
-- Database:    mtm_mock
-- Engine:      MySQL 5.7
-- Kind:        Table / create (mirror, shape 13 of 13)
-- Created:     2026-12-13
-- Feature:     001-module-mock-visual-fallback (read shape 13, playbook step 2)
-- Shape key:   work_order_notes
-- Source read: Database/InforVisual/Queues/Module_Setup/Queries/GetWorkOrderNotes.sql
-- Caller:      SetupWorkOrderNotesService.ScanAsync
-- ============================================================
--
-- Stores the decoded work-order-level and selected-operation notes of the open work orders Setup can
-- select, so the dunnage notes scan keeps answering while Infor Visual is unreachable.
--
-- A work-order-level note is stored with the empty sequence key and the get procedure returns it for
-- every requested sequence; an operation note is stored under its own SEQUENCE_NO.
--
-- No baseline seed rows ship for this shape; an empty mirror before the service's first refresh answers
-- "no notes", which the notes scan reports as no matches rather than as a failure.
-- ============================================================

USE mtm_mock;

SET NAMES utf8mb4;

CREATE TABLE IF NOT EXISTS visual_work_order_notes_result (
    id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT,
    normalized_work_order VARCHAR(64) NOT NULL,
    sequence_number VARCHAR(20) NOT NULL DEFAULT '',
    note_source VARCHAR(20) NOT NULL,
    note_text TEXT NULL,
    refreshed_utc DATETIME NOT NULL,
    is_seed_content TINYINT(1) NOT NULL DEFAULT 0,
    PRIMARY KEY (id),
    KEY idx_visual_work_order_notes_lookup (normalized_work_order, sequence_number)
) ENGINE = InnoDB DEFAULT CHARSET = utf8mb4 COLLATE = utf8mb4_unicode_ci;
