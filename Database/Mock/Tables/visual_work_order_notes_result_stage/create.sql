-- ============================================================
-- Object:      visual_work_order_notes_result_stage
-- Database:    mtm_mock
-- Engine:      MySQL 5.7
-- Kind:        Table / create (stage twin of shape 13)
-- Created:     2026-12-13
-- Feature:     001-module-mock-visual-fallback (read shape 13, playbook step 2)
-- ============================================================
--
-- Identical-structure staging twin. Written ONLY by sp_visual_work_order_notes_refresh and never read
-- by the application. The refresh procedure truncates it, loads the complete new result, then performs
-- an atomic multi-table RENAME TABLE swap with the live mirror.
-- ============================================================

USE mtm_mock;

SET NAMES utf8mb4;

CREATE TABLE IF NOT EXISTS visual_work_order_notes_result_stage (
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
