-- Rollback Stored Procedure: sp_waitlist_request_active_match_get
-- Feature: 026-dependency-modernization-apply (DB-001, FR-006)
-- Drops the read added by create.sql. It owns no data and no table, so it cannot lose a row.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_request_active_match_get;
