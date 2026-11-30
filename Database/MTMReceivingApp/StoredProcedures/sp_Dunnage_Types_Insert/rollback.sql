-- ========================================
-- Rollback: sp_Dunnage_Types_Insert
-- Target database: mtm_receiving_application
-- Feature: 026 (DB-003, task T006)
-- ========================================
--
-- This rollback restores the schema by changing nothing, and that is deliberate.
--
-- `create.sql` beside it creates no object: it documents a procedure that MTM_Receiving_Application owns and
-- deploys. Dropping `sp_Dunnage_Types_Insert` here would remove a definition another application depends on and
-- would break its Quick Add path, so the rollback must not issue a DROP. The schema this repository's artifact
-- changed is already the schema in place, so the rollback returns it to its prior state by leaving it alone.
--
-- If a future change makes this repository the owner of the procedure, this file becomes a real
-- `DROP PROCEDURE IF EXISTS sp_Dunnage_Types_Insert;` in the same commit that authors the CREATE.

USE mtm_receiving_application;

-- Intentionally no statement: see the note above.
