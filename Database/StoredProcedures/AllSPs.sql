-- Stored Procedure: sp_auth_roles_list
-- Engine: MySQL 5.7
-- Feature: 006-user-management-and-permissions (task T028)
--
-- Purpose: the one read behind the role picker, the ladder and the rank comparison.
--
-- Contract:
--   IN  none
--
--   OUT zero or more rows, ordered by rung descending then code ascending:
--     role_id, role_code, role_name, role_rank
--
-- This is the only read of the role catalogue in the application. Every rung the ladder compares comes from a row
-- this procedure returns, so the rank comparison and the roles-at-or-above list cannot disagree with each other
-- and there is no second place a rung is written down (FR-010).
--
-- The retired `admin` code is excluded. The catalogue row still exists until the rename seed removes it, and a
-- picker that offered it would offer a role nothing can be assigned by the time this feature ships. Filtering on
-- the code rather than on a rank keeps the read correct whether the retired row carries the column default or a
-- value: the exclusion is about the code, not about the number beside it.
--
-- Ordering is `role_rank DESC, role_code ASC`. The code breaks a tie so peers at one rung (the three worker
-- roles) come back in a stable order rather than in whatever order the engine chooses.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_auth_roles_list;

CREATE PROCEDURE sp_auth_roles_list()
SELECT r.id AS role_id,
       r.role_code,
       r.role_name,
       r.role_rank
FROM auth_roles_catalog r
WHERE r.role_code <> 'admin'
ORDER BY r.role_rank DESC, r.role_code ASC;

-- Stored Procedure: sp_auth_temporary_credential_attempt_record
-- Engine: MySQL 5.7
-- Feature: 006-user-management-and-permissions (task T009)
--
-- Purpose: record the outcome of one sign-in attempt made against a temporary credential, so the account's
--          wrong-attempt count goes up on a failure and back to zero on a success.
--
-- Contract:
--   IN  p_user_id          BIGINT   the account the attempt was made against
--   IN  p_was_successful   TINYINT  1 when the attempt succeeded, 0 when it failed
--   OUT the affected-row count, through the non-query seam
--
-- The count is held with the account, which is what makes it survive closing and reopening the application
-- (FR-037) and what makes it not expire with time (FR-038). Nothing here expires it and no other procedure
-- clears it except a fresh reset (sp_user_management_reset_password), so FR-039 has exactly two writers and
-- both are named.
--
-- Only the one column is written. The procedure deliberately does not touch `updated_utc`: this is a
-- credential-state counter, not a profile change, and moving the profile's updated timestamp would make the
-- account look edited when it was not.
--
-- A non-query on purpose, so a caller that cannot tell an unknown account from a recorded attempt can read
-- the affected-row count and decide. An unknown `p_user_id` affects no rows and is not an error.
--
-- FR-043: the count is a state, not a log. Nothing reads it back as a record of who tried.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_auth_temporary_credential_attempt_record;

-- DELIMITER is required here and in every other compound body in this feature. The mysql client splits a script
-- on `;` unless told otherwise, so a BEGIN … END body arrives as fragments and the CREATE fails with 1064. No
-- procedure in this repo needed it before, because every one of them is a single statement.
DELIMITER $$

CREATE PROCEDURE sp_auth_temporary_credential_attempt_record(
    IN p_user_id BIGINT,
    IN p_was_successful TINYINT
)
BEGIN
    IF p_was_successful = 1 THEN
        UPDATE core_users_profiles
        SET temporary_credential_failed_attempts = 0
        WHERE id = p_user_id;
    ELSE
        UPDATE core_users_profiles
        SET temporary_credential_failed_attempts = temporary_credential_failed_attempts + 1
        WHERE id = p_user_id;
    END IF;
END$$

DELIMITER ;

-- Stored Procedure: sp_auth_user_active_sessions_clear
-- Engine: MySQL 5.7
-- Feature: 010-startup-rebuild (task T045)
--
-- Purpose: end the session for a person on this machine before the application restarts.
--
-- Contract:
--   IN  p_user_id      BIGINT
--   IN  p_computer_id  BIGINT
--   OUT the affected-row count, through the non-query seam.
--
-- The row is cleared in place and never deleted: `revoked_utc` is stamped from the store clock and `is_active`
-- goes to 0, so the row survives as the record that the session existed and when it ended. That is also why
-- this procedure is safe to run twice — the second run matches nothing, because the row it would match is no
-- longer active, and reports 0.
--
-- The token digest is deliberately left in place. Blanking it would erase the evidence of which token was
-- cleared, and the row is already unusable: every reader requires `is_active = 1` and a null `revoked_utc`.
--
-- There is deliberately no "clear every session for a person" member. A password reset must not end an
-- existing session (S14), so no procedure here clears by person alone.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_auth_user_active_sessions_clear;

CREATE PROCEDURE sp_auth_user_active_sessions_clear(
    IN p_user_id BIGINT,
    IN p_computer_id BIGINT
)
UPDATE user_active_sessions
SET
    revoked_utc = fn_server_utc_now(),
    is_active = 0
WHERE
    user_id = p_user_id
    AND computer_id = p_computer_id
    AND is_active = 1;

-- Stored Procedure: sp_auth_user_active_sessions_get
-- Engine: MySQL 5.7
-- Feature: 010-startup-rebuild (task T045)
--
-- Purpose: validate a presented token against the one session stored for a person on a machine, and report it.
--
-- Contract:
--   IN  p_user_id      BIGINT
--   IN  p_computer_id  BIGINT
--   IN  p_token_hash   CHAR(64)  the caller's SHA-256 hex digest
--   OUT zero or one row: public_id, issued_utc, expires_utc, source_label, is_valid
--
-- No row means nothing has ever been stored for this pair and the answer is "not signed in". A row with
-- `is_valid = 0` means a session exists and must not be honoured: it has been cleared, or it has expired.
-- The two are distinct answers on purpose, because a caller that cannot tell them apart cannot report why the
-- person was asked to sign in again.
--
-- The comparison is made by the store: `fn_server_utc_now() < expires_utc` is evaluated here, against the
-- store's clock, exactly as the ruleset requires. Feeding the workstation's time into this decision is the one
-- thing the requirement names and forbids.
--
-- A digest that does not match returns no row rather than an invalid row, so a wrong token cannot be used to
-- learn that a session exists for the pair.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_auth_user_active_sessions_get;

CREATE PROCEDURE sp_auth_user_active_sessions_get(
    IN p_user_id BIGINT,
    IN p_computer_id BIGINT,
    IN p_token_hash CHAR(64)
)
SELECT
    s.public_id,
    s.issued_utc,
    s.expires_utc,
    s.source_label,
    CASE
        WHEN s.is_active = 1
            AND s.revoked_utc IS NULL
            AND fn_server_utc_now() < s.expires_utc THEN 1
        ELSE 0
    END AS is_valid
FROM
    user_active_sessions s
WHERE
    s.user_id = p_user_id
    AND s.computer_id = p_computer_id
    AND s.token_hash = LOWER(TRIM(p_token_hash))
LIMIT 1;

-- Stored Procedure: sp_auth_user_active_sessions_list
-- Engine: MySQL 5.7
-- Feature: 010-startup-rebuild (task T045)
--
-- Purpose: the support read. Every live session, newest first, optionally narrowed to one person or one machine.
--
-- Contract:
--   IN  p_user_id      BIGINT  NULL for every person
--   IN  p_computer_id  BIGINT  NULL for every machine
--   OUT one row per live session: public_id, user_id, display_name, computer_id, computer_name, issued_utc,
--       expires_utc, source_label
--
-- "Live" has one definition, and it is the same one the validating reader uses: active, not revoked, and not
-- yet expired by the store's clock. Writing the predicate out here rather than reusing a view keeps the two
-- readers comparable by reading, which matters when the question being answered is why somebody was or was not
-- asked to sign in.
--
-- The person's display name and the machine's name are joined in because the caller is a person reading a list,
-- and an identifier it cannot recognise is not an answer. Both joins are inner joins against NOT NULL foreign
-- keys, so a row can never be silently dropped by the read.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_auth_user_active_sessions_list;

CREATE PROCEDURE sp_auth_user_active_sessions_list(
    IN p_user_id BIGINT,
    IN p_computer_id BIGINT
)
SELECT
    s.public_id,
    s.user_id,
    u.display_name,
    s.computer_id,
    c.computer_name,
    s.issued_utc,
    s.expires_utc,
    s.source_label
FROM
    user_active_sessions s
    INNER JOIN core_users_profiles u ON u.id = s.user_id
    INNER JOIN core_computers_registry c ON c.id = s.computer_id
WHERE
    (p_user_id IS NULL OR s.user_id = p_user_id)
    AND (p_computer_id IS NULL OR s.computer_id = p_computer_id)
    AND s.is_active = 1
    AND s.revoked_utc IS NULL
    AND fn_server_utc_now() < s.expires_utc
ORDER BY
    s.issued_utc DESC,
    s.id DESC;

-- Stored Procedure: sp_auth_user_active_sessions_upsert
-- Engine: MySQL 5.7
-- Feature: 010-startup-rebuild (task T045)
--
-- Purpose: write or replace the one active session for a person on this machine (FR-010).
--
-- Contract:
--   IN  p_public_id               CHAR(36)     generated by the caller, which reads the row back by it
--   IN  p_user_id                 BIGINT
--   IN  p_computer_id             BIGINT
--   IN  p_token_hash              CHAR(64)     the caller's SHA-256 hex digest; the token itself never arrives
--   IN  p_token_salt              VARBINARY(32) the salt that digest was computed with
--   IN  p_session_length_minutes  INT          read from the session-length setting at sign-in time
--   IN  p_source_label            VARCHAR(32)  the caller's vocabulary for where the session came from
--   OUT the affected-row count, through the non-query seam. This is a write and returns no result set, so the
--       caller that needs `expires_utc` reads it back through sp_auth_user_active_sessions_get. MySQL reports
--       1 for an insert and 2 for a replace, so the caller treats "less than 1" as the failure, exactly as the
--       other writes in this repository do.
--
-- `expires_utc` is computed here rather than supplied, because "now" has to be the store's clock: the
-- workstation's clock is never consulted for session validity (ruleset, "Session and Security"). Both
-- `issued_utc` and `expires_utc` come from that one reading of `fn_server_utc_now()`, so a session can never be
-- issued after it expires.
--
-- The replace path is what makes "one active row per person per machine" true rather than merely intended: a
-- second sign-in on the same machine repoints the existing row at the new digest and clears the revocation in
-- the same statement, so there is no instant at which the machine holds two sessions for one person.
--
-- A session length that is missing or not positive is refused as `mtm_session_length_invalid` rather than
-- silently becoming "never expires", because a session with no lifetime is the one outcome the requirement
-- does not allow.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_auth_user_active_sessions_upsert;

-- DELIMITER because this body is compound; see the note in
-- sp_auth_temporary_credential_attempt_record/create.sql.
DELIMITER $$

CREATE PROCEDURE sp_auth_user_active_sessions_upsert(
    IN p_public_id CHAR(36),
    IN p_user_id BIGINT,
    IN p_computer_id BIGINT,
    IN p_token_hash CHAR(64),
    IN p_token_salt VARBINARY(32),
    IN p_session_length_minutes INT,
    IN p_source_label VARCHAR(32)
)
BEGIN
    DECLARE v_now_utc DATETIME;
    DECLARE v_expires_utc DATETIME;

    IF p_session_length_minutes IS NULL OR p_session_length_minutes <= 0 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'mtm_session_length_invalid';
    END IF;

    SET v_now_utc = fn_server_utc_now();
    SET v_expires_utc = DATE_ADD(v_now_utc, INTERVAL p_session_length_minutes MINUTE);

    INSERT INTO user_active_sessions (
        public_id,
        user_id,
        computer_id,
        token_hash,
        token_salt,
        issued_utc,
        expires_utc,
        revoked_utc,
        is_active,
        source_label,
        created_utc
    )
    VALUES (
        TRIM(p_public_id),
        p_user_id,
        p_computer_id,
        LOWER(TRIM(p_token_hash)),
        p_token_salt,
        v_now_utc,
        v_expires_utc,
        NULL,
        1,
        TRIM(p_source_label),
        v_now_utc
    )
    ON DUPLICATE KEY UPDATE
        public_id = VALUES(public_id),
        token_hash = VALUES(token_hash),
        token_salt = VALUES(token_salt),
        issued_utc = VALUES(issued_utc),
        expires_utc = VALUES(expires_utc),
        revoked_utc = NULL,
        is_active = 1,
        source_label = VALUES(source_label);
    -- `created_utc` is deliberately absent from the update list: it records when this person first signed in on
    -- this machine, and a later sign-in is not that moment.
END$$

DELIMITER ;

-- Stored Procedure: sp_auth_user_credential_get
-- Engine: MySQL 5.7
-- Feature: 010-startup-rebuild (task T110)
--
-- Purpose: return one account's identity and the material that confirms its credential, keyed on the
--          upper-normalised sign-in name, so a caller can check a credential without a second read of the
--          same row.
--
-- Contract:
--   IN  p_username  VARCHAR(128)  the sign-in name as the caller holds it, stored upper case
--
--   OUT zero or one row: id, role_code, display_name, employee_identifier, password_hash, password_salt,
--       require_password_change, temporary_credential_failed_attempts
--
-- Why this exists: `sp_auth_credentials_check` was retired with the rest of the startup-only procedures
-- (T020), and nothing that survives returns a credential column. `sp_auth_user_row_get` deliberately omits
-- them, so an identity read never pulls a hash into memory. Two callers need the credential material, and
-- they are asking the same question, so they share one read instead of each inventing one: the sign-in
-- path's credential check, and the machine-setup gate that authenticates the person who configures a
-- computer.
--
-- It mirrors `sp_auth_user_row_get` on purpose, with the same join, the same active-row filter and the same
-- `ORDER BY ra.assigned_utc DESC LIMIT 1`, so the two reads cannot disagree about which row is the person or
-- which role is in force. What it adds is the four columns that read leaves out.
--
-- Two credential-state columns travel with the identity because one attempt must cost one read.
-- `require_password_change` is what makes an account "still on a temporary credential" rather than "on an
-- ordinary one", and the five-attempt limit applies to the temporary state alone (FR-012).
-- `temporary_credential_failed_attempts` is the count that limit is judged against, held with the account so
-- it survives closing and reopening the application (FR-012, SC-007).
--
-- `role_code` is the identity a gate compares and `role_name` is presentation, so only the code is returned.
--
-- The read owns no data and writes nothing. It never returns the plaintext of anything: `password_hash` is a
-- PBKDF2 digest and `password_salt` is the salt it was computed with, which is all a comparison needs.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_auth_user_credential_get;

CREATE PROCEDURE sp_auth_user_credential_get(
    IN p_username VARCHAR(128)
)
SELECT u.id,
       COALESCE(r.role_code, '') AS role_code,
       COALESCE(u.display_name, '') AS display_name,
       COALESCE(u.employee_identifier, '') AS employee_identifier,
       COALESCE(u.password_hash, '') AS password_hash,
       u.password_salt,
       u.require_password_change,
       u.temporary_credential_failed_attempts
FROM core_users_profiles u
LEFT JOIN auth_roles_assignments ra ON ra.user_id = u.id
LEFT JOIN auth_roles_catalog r ON r.id = ra.role_id
WHERE u.username_normalized = p_username
  AND u.is_active = 1
ORDER BY ra.assigned_utc DESC
LIMIT 1;

-- Stored Procedure: sp_auth_user_password_set
-- Engine: MySQL 5.7
-- Feature: 010-startup-rebuild (task T116)
--
-- Purpose: replace one account's password with a new one it has just chosen, and leave the temporary state it
--          was in, in one act.
--
-- Contract:
--   IN  p_user_id       BIGINT
--   IN  p_password_hash VARCHAR(128)  the salted hash of the new password, computed by the caller
--   IN  p_password_salt VARBINARY(32) the salt that hash was computed with
--
--   OUT the affected-row count, through the non-query seam. 0 means no such account, which is reported rather
--       than treated as a silent success.
--
-- Why this exists: FR-013 requires a person still on a temporary credential to set a new password before
-- anything else, and `sp_auth_user_password_update` was retired with the rest of the startup-only procedures
-- (T020). Nothing that survives writes this column pair for the account itself: `sp_user_management_update`
-- deliberately leaves credentials alone, and `sp_user_management_reset_password` issues a fresh one-time PIN
-- for an administrator to hand over, which is a different act and would set `require_password_change` back to 1
-- rather than clearing it.
--
-- What it writes, and nothing else:
--   * `password_hash` and `password_salt`, which together are the whole of the credential;
--   * `require_password_change = 0`, because the person has just replaced the credential the flag stood for.
--     This is what takes the account out of the temporary state the five-attempt limit applies to (FR-012);
--   * `temporary_credential_failed_attempts = 0`, because the count is judged against a state the account has
--     just left, and carrying it forward would refuse a fresh password on a later sign-in.
--
-- It deliberately does not touch `is_active`, `display_name`, the role assignment or any session: a person
-- changing their own password does not change who they are, whether they may sign in, or where they are already
-- signed in. It writes no audit row, because the account has no actor to name and the store's audit table is the
-- user-management screen's record of what an administrator did to somebody else.
--
-- The plaintext never arrives. The caller computes the hash and the salt and passes those, so nothing
-- recoverable is ever sent to, held by, or logged by the store.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_auth_user_password_set;

CREATE PROCEDURE sp_auth_user_password_set(
    IN p_user_id BIGINT,
    IN p_password_hash VARCHAR(128),
    IN p_password_salt VARBINARY(32)
)
UPDATE core_users_profiles
SET
    password_hash = TRIM(p_password_hash),
    password_salt = p_password_salt,
    require_password_change = 0,
    temporary_credential_failed_attempts = 0
WHERE
    id = p_user_id
    AND is_active = 1;

-- Stored Procedure: sp_auth_user_previous_sign_ins_list
-- Engine: MySQL 5.7
-- Feature: 010-startup-rebuild (task T235)
--
-- Purpose: the sign-in stage's offer. The last six people who signed in on one computer, most recent first, so
--          the stage can show them as choices that fill in a user name.
--
-- Contract:
--   IN  p_computer_id  BIGINT  the machine whose sign-in history is being offered
--   OUT up to six rows: username_normalized, display_name — the six most recent sign-ins first
--
-- This replaces the read remember-me carried (contracts/sql-contracts.md section 2). It is
-- the same question asked of rows the store already holds: `user_active_sessions` is keyed one row per person
-- per machine, and `sp_auth_user_active_sessions_upsert` refreshes `issued_utc` on every sign-in, so the six
-- largest `issued_utc` values for one machine are the six most recent people to sign in there.
--
-- It carries no credential of any kind, and that is the point rather than an omission. There is no token digest,
-- no salt, no payload and no key fingerprint in the projection, and no sign-in time either: the list offers a
-- name to type beside, and nothing in it can sign anybody in (FR-014, FR-048). `issued_utc` orders the result
-- without being returned, because nothing downstream acts on when the sign-in happened.
--
-- A row that has been signed out still counts. `sp_auth_user_active_sessions_clear` revokes the session in
-- place rather than deleting the row, and somebody who signed in and then signed out did sign in on this
-- computer — which is exactly what the list says. Session rows are therefore read regardless of their own
-- `is_active`. The person, however, must still be active: `sp_auth_user_credential_get` and
-- `sp_auth_user_row_get` both carry `u.is_active = 1`, and offering a deactivated account would invite a
-- sign-in the next stage refuses. `core_users_profiles.is_active` is the account's own state and is not the
-- session flag above.
--
-- Six is fixed here rather than passed in: FR-014 names six, nothing else asks this question, and a caller that
-- could widen it could turn a hint beside a form into a directory export.
--
-- This is a read and returns a result set. It owns no data, so its rollback drops nothing but the routine.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_auth_user_previous_sign_ins_list;

CREATE PROCEDURE sp_auth_user_previous_sign_ins_list(
    IN p_computer_id BIGINT
)
SELECT
    u.username_normalized,
    u.display_name
FROM
    user_active_sessions s
    INNER JOIN core_users_profiles u ON u.id = s.user_id
WHERE
    s.computer_id = p_computer_id
    AND u.is_active = 1
ORDER BY
    s.issued_utc DESC,
    s.id DESC
LIMIT 6;

-- Stored Procedure: sp_auth_user_roles_get
-- Engine: MySQL 5.7
-- Feature: 010-startup-rebuild (task T195)
--
-- Purpose: return every role a named person holds, one row per assignment, so the identity contract's
--          `HeldRoleCodes` is the person's whole set rather than the single role `sp_auth_user_row_get` puts in
--          force. Closes the held-roles gap disclosed in the concerns log.
--
-- Contract:
--   IN  p_username  VARCHAR(128)   the sign-in name as the caller holds it, upper-normalised in the store
--
--   OUT zero or more rows, ordered by the assignment moment descending then code ascending:
--     role_code, role_name, role_rank, assigned_utc
--
-- It is read-only: a read returns rows and takes no OUT parameter. It owns no data, so a reversal cannot lose a
-- row. An inner join on the assignments is deliberate: a person with no assignment holds no role, so the honest
-- answer to that is zero rows rather than a row with a blank code. The retired `admin` code is deliberately not
-- filtered, because `HeldRoleCodes` is defined as "every assignment for the person".

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_auth_user_roles_get;

CREATE PROCEDURE sp_auth_user_roles_get(
    IN p_username VARCHAR(128)
)
SELECT COALESCE(r.role_code, '') AS role_code,
       COALESCE(r.role_name, '') AS role_name,
       COALESCE(r.role_rank, 0) AS role_rank,
       ra.assigned_utc AS assigned_utc
FROM core_users_profiles u
JOIN auth_roles_assignments ra ON ra.user_id = u.id
JOIN auth_roles_catalog r ON r.id = ra.role_id
WHERE u.username_normalized = p_username
  AND u.is_active = 1
ORDER BY ra.assigned_utc DESC, r.role_code ASC;

-- Stored Procedure: sp_auth_user_row_get
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T093); extended by
--          006-user-management-and-permissions (task T008)
--
-- Purpose: resolve one active user's identity and role at logon. Replaces the inline SELECT in
--          `StartupSessionRepository.ReadUserRowAsync` (FR-015).
--
-- Contract:
--   IN  p_username  VARCHAR(128)   the username as the caller holds it
--
--   OUT zero or one row: id, role_code, role_name, display_name, employee_identifier
--
-- Identical to `sp_auth_credentials_check` minus the credential columns: this read is used for identity and
-- role only, so it never pulls a password hash into memory for a logon that is not checking a password.
--
-- `role_code` is the identity a gate compares; `role_name` is presentation and is never compared for access
-- (FR-054, FR-105). Both callers of this read need the code.
--
-- Sign-in-name contract (corrected by T008): a sign-in name is stored and compared in UPPER case (FR-002). The
-- asymmetry noted here before — that `sp_auth_credentials_check`'s caller normalised and this one's did not —
-- is still pre-existing caller behaviour, but the direction of that normalisation is now upper case.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_auth_user_row_get;

CREATE PROCEDURE sp_auth_user_row_get(
    IN p_username VARCHAR(128)
)
SELECT u.id,
       COALESCE(r.role_code, '') AS role_code,
       COALESCE(r.role_name, '') AS role_name,
       COALESCE(u.display_name, '') AS display_name,
       COALESCE(u.employee_identifier, '') AS employee_identifier
FROM core_users_profiles u
LEFT JOIN auth_roles_assignments ra ON ra.user_id = u.id
LEFT JOIN auth_roles_catalog r ON r.id = ra.role_id
WHERE u.username_normalized = p_username
  AND u.is_active = 1
ORDER BY ra.assigned_utc DESC
LIMIT 1;

-- Stored Procedure: sp_config_dunnage_types_visibility_delete_all
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T095)
--
-- Purpose: clear the whole visibility map before it is rewritten. Replaces the inline
--          `DELETE FROM config_dunnage_types_visibility;` in
--          `DunnageTypeVisibilityCatalogService.SaveVisibleDunnageTypesAsync` (FR-015).
--
-- Contract:
--   OUT no result set. The affected-row count reaches the caller from the client if it wants it; the caller
--       only cares that the table is empty afterwards.
--
-- This is a whole-table delete because the map is a *set*, not a collection of records: the caller rewrites it
-- from the receiving store's current type list, so a type that no longer exists in the receiving store must not
-- survive as a stale visibility row. That is also why no `WHERE` clause is offered here — a filtered delete
-- would have to know which rows the caller is about to write.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_dunnage_types_visibility_delete_all;

CREATE PROCEDURE sp_config_dunnage_types_visibility_delete_all()
DELETE FROM config_dunnage_types_visibility;

-- Stored Procedure: sp_config_dunnage_types_visibility_get
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T095)
--
-- Purpose: the persisted dunnage-type visibility map, so the catalog can split types into visible and hidden.
--          Replaces the inline SELECT in `DunnageTypeVisibilityCatalogService.GetVisibilityMapAsync` (FR-015).
--
-- Contract:
--   OUT one row per stored type: dunnage_type_id, is_visible.
--
-- No filter and no ordering, exactly like the statement this replaces: the caller folds the rows into a
-- dictionary, and a type with no row is visible by default (the service treats a missing entry as visible).
-- Adding an `is_visible = 1` filter here would silently change that default for every stored-hidden type.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_dunnage_types_visibility_get;

CREATE PROCEDURE sp_config_dunnage_types_visibility_get()
SELECT dunnage_type_id, is_visible
FROM config_dunnage_types_visibility;

-- Stored Procedure: sp_config_dunnage_types_visibility_insert_row
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T095)
--
-- Purpose: write one dunnage type's visibility row as part of the map rewrite. Replaces one row of the inline
--          multi-row INSERT in `DunnageTypeVisibilityCatalogService.SaveVisibleDunnageTypesAsync` (FR-015).
--
-- Contract:
--   IN  p_dunnage_type_id    BIGINT          the receiving store's dunnage_types.id
--   IN  p_dunnage_type_name  VARCHAR(128)    denormalized name, kept so the map is readable without the other store
--   IN  p_is_visible         TINYINT(1)      1 visible, 0 hidden
--
-- NAMING NOTE — why this is `insert_row` and not the `insert_many` this task named
-- -----------------------------------------------------------------------------------
-- The caller writes one row per type in the receiving store's list (23 live). A single set-based statement needs
-- the whole set inside the routine, and MySQL 5.7 cannot iterate a collection without either a helper numbers
-- table or a delimited string. The delimited-string form is unsafe here because one of the three values per row
-- (`dunnage_type_name`) is free text that may contain the delimiter, and the alternative — having an
-- `mtm_waitlist` routine read `mtm_receiving_application.dunnage_types` directly — was rejected because this repo
-- keeps the four stores separately configurable, so a cross-store read inside one store's procedure would break
-- the moment they are not co-located. The caller therefore calls this once per row; the sequence of calls is the
-- same delete-then-write shape it had before, so no atomicity was lost relative to the statement it replaces.
--
-- `public_id`, `created_utc` and `updated_utc` are generated here rather than passed in, because the caller
-- never chose them: it let the database default them, and passing NULL from C# for a NOT NULL column would fail.
-- The two `*_by_user_id` columns stay NULL, exactly as the statement this replaces wrote them.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_dunnage_types_visibility_insert_row;

CREATE PROCEDURE sp_config_dunnage_types_visibility_insert_row(
    IN p_dunnage_type_id BIGINT,
    IN p_dunnage_type_name VARCHAR(128),
    IN p_is_visible TINYINT
)
INSERT INTO config_dunnage_types_visibility (
    public_id,
    dunnage_type_id,
    dunnage_type_name,
    is_visible,
    created_by_user_id,
    updated_by_user_id,
    created_utc,
    updated_utc
)
VALUES (
    UUID(),
    p_dunnage_type_id,
    p_dunnage_type_name,
    p_is_visible,
    NULL,
    NULL,
    UTC_TIMESTAMP(),
    UTC_TIMESTAMP()
);

-- Stored Procedure: sp_config_hot_workcenters_delete_for_computer
-- Engine: MySQL 5.7

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_hot_workcenters_delete_for_computer;

CREATE PROCEDURE sp_config_hot_workcenters_delete_for_computer(
    IN p_computer_id BIGINT
)
DELETE FROM config_computer_hot_work_centers
WHERE computer_id = p_computer_id;

-- Stored Procedure: sp_config_hot_workcenters_get_for_computer
-- Engine: MySQL 5.7

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_hot_workcenters_get_for_computer;

CREATE PROCEDURE sp_config_hot_workcenters_get_for_computer(
    IN p_computer_name VARCHAR(128)
)
SELECT
    swc.work_center_name AS work_center_name,
    cwhc.sort_rank
FROM config_computer_hot_work_centers cwhc
INNER JOIN core_computers_registry cwr ON cwr.id = cwhc.computer_id
INNER JOIN setup_work_centers_catalog swc ON swc.id = cwhc.work_center_id
WHERE cwhc.is_active = 1
  AND swc.is_active = 1
  AND (
        cwr.computer_name = TRIM(p_computer_name)
        OR cwr.hostname_normalized = TRIM(p_computer_name)
      )
ORDER BY cwhc.sort_rank ASC, swc.work_center_name ASC;

-- Stored Procedure: sp_config_hot_workcenters_upsert
-- Engine: MySQL 5.7

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_hot_workcenters_upsert;

CREATE PROCEDURE sp_config_hot_workcenters_upsert(
    IN p_computer_id BIGINT,
    IN p_work_center_id BIGINT,
    IN p_sort_rank INT,
    IN p_modified_by_user_id BIGINT
)
INSERT INTO config_computer_hot_work_centers (
    computer_id,
    work_center_id,
    public_id,
    sort_rank,
    is_active,
    created_by_user_id,
    updated_by_user_id,
    created_utc,
    updated_utc
)
VALUES (
    p_computer_id,
    p_work_center_id,
    UUID(),
    p_sort_rank,
    1,
    p_modified_by_user_id,
    p_modified_by_user_id,
    UTC_TIMESTAMP(),
    UTC_TIMESTAMP()
)
ON DUPLICATE KEY UPDATE
    sort_rank = VALUES(sort_rank),
    is_active = 1,
    updated_by_user_id = VALUES(updated_by_user_id),
    updated_utc = UTC_TIMESTAMP();

-- Stored Procedure: sp_config_images_locations_count_active_get
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T094)
--
-- Purpose: how many active image overrides exist in total. Replaces the inline `SELECT COUNT(*)` in
--          `ImageOverrideReadService.CountAllActiveOverridesAsync` (FR-015).
--
-- Contract:
--   OUT one row / one column: `count`. The caller reads it by column name, so the alias is part of the contract.
--
-- Unfiltered apart from `is_active = 1`, exactly like the statement it replaces: the count drives the Settings
-- summary line ("N images overridden"), which counts live overrides only.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_images_locations_count_active_get;

CREATE PROCEDURE sp_config_images_locations_count_active_get()
SELECT COUNT(*) as count
FROM config_images_locations
WHERE is_active = 1;

-- Stored Procedure: sp_config_images_locations_count_by_scope_get
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T094)
--
-- Purpose: how many active overrides one scope holds. Replaces the inline `SELECT COUNT(*)` in
--          `ImageOverrideReadService.CountActiveOverridesByScopeAsync` (FR-015).
--
-- Contract:
--   IN  p_scope  VARCHAR(16)
--   OUT one row / one column: `count` — the alias the caller reads by name.
--
-- Same predicate as the statement it replaces (`scope` + `is_active = 1`), so the per-scope counters in the
-- Settings UI keep the values they had.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_images_locations_count_by_scope_get;

CREATE PROCEDURE sp_config_images_locations_count_by_scope_get(
    IN p_scope VARCHAR(16)
)
SELECT COUNT(*) as count
FROM config_images_locations
WHERE scope = p_scope
  AND is_active = 1;

-- Stored Procedure: sp_config_images_locations_deactivate_for_scope
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T094)
--
-- Purpose: withdraw every live override in one scope at once. Replaces the inline UPDATE in
--          `ImageOverrideWriteService.DeactivateAllForScopeAsync` (FR-015).
--
-- Contract:
--   IN  p_scope    VARCHAR(16)
--   IN  p_user_id  BIGINT     NULL when the caller has no user
--   OUT affected row count — the number of overrides deactivated, which the caller returns to the UI.
--
-- **The return value is why this site had to change.** The caller previously ran this UPDATE through the
-- row-returning query helper and returned `rows.Count`; an UPDATE returns no rows, so the count was always 0 and
-- the UI reported "0 deactivated" however many overrides were withdrawn. The non-query path carries the real
-- count. Because the WHERE clause matches only `is_active = 1` rows and changes every matched row, the count is
-- the same as the matched-row count — no `UseAffectedRows` subtlety to worry about here.
--
-- Soft delete, like the single-row withdraw: this is a bulk version of `sp_config_images_locations_delete`, not a
-- delete, which is why it does not share `sp_config_images_locations_purge_inactive`'s hard-delete behaviour.
-- `AND is_active = 1` is kept from the statement this replaces, so an already-withdrawn override is not counted.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_images_locations_deactivate_for_scope;

CREATE PROCEDURE sp_config_images_locations_deactivate_for_scope(
    IN p_scope VARCHAR(16),
    IN p_user_id BIGINT
)
UPDATE config_images_locations
SET is_active = 0,
    updated_by_user_id = p_user_id,
    updated_utc = UTC_TIMESTAMP()
WHERE scope = p_scope
  AND is_active = 1;

-- Stored Procedure: sp_config_images_locations_delete
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T094)
--
-- Purpose: withdraw the override for one (scope, scope_item_id) pair. Replaces the inline UPDATE in
--          `ImageOverrideWriteService.DeleteOverrideAsync` (FR-015). This is a soft delete: the row survives
--          because `uq_config_images_locations_scope_item` spans the pair regardless of `is_active`, so a hard
--          delete would let the next create re-use the pair while an audit trail of the old image is lost.
--
-- Contract:
--   IN  p_scope          VARCHAR(16)
--   IN  p_scope_item_id  VARCHAR(190)
--   IN  p_user_id        BIGINT        NULL when the caller has no user
--   OUT affected row count; 0 is the caller's NOT_FOUND answer, exactly as before.
--
-- `AND is_active = 1` is kept from the statement this replaces: withdrawing an already-withdrawn override is not
-- a state change, so it must not report success. That also means the returned count is a genuine "did something
-- change" signal rather than "did a row match".
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_images_locations_delete;

CREATE PROCEDURE sp_config_images_locations_delete(
    IN p_scope VARCHAR(16),
    IN p_scope_item_id VARCHAR(190),
    IN p_user_id BIGINT
)
UPDATE config_images_locations
SET is_active = 0,
    updated_by_user_id = p_user_id,
    updated_utc = UTC_TIMESTAMP()
WHERE scope = p_scope
  AND scope_item_id = p_scope_item_id
  AND is_active = 1;

-- Stored Procedure: sp_config_images_locations_delete_by_public_id
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T094)
--
-- Purpose: withdraw one override addressed by its public identifier. Replaces the inline UPDATE in
--          `ImageOverrideWriteService.DeleteByPublicIdAsync` (FR-015). Soft delete, for the same reason as
--          `sp_config_images_locations_delete`.
--
-- Contract:
--   IN  p_public_id  CHAR(36)
--   IN  p_user_id    BIGINT     NULL when the caller has no user
--   OUT affected row count; 0 is the caller's NOT_FOUND answer.
--
-- **The return value is the whole reason this site had to change.** The caller previously ran this UPDATE through
-- the row-returning query helper and decided success from `rows.Count > 0`. An UPDATE returns no rows, so that
-- count was always 0 and the method reported NOT_FOUND for every call — including the ones where the row really
-- was withdrawn. Routing through the non-query helper is what makes the affected-row count available; the
-- predicate itself (`public_id` + `is_active = 1`) is unchanged.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_images_locations_delete_by_public_id;

CREATE PROCEDURE sp_config_images_locations_delete_by_public_id(
    IN p_public_id CHAR(36),
    IN p_user_id BIGINT
)
UPDATE config_images_locations
SET is_active = 0,
    updated_by_user_id = p_user_id,
    updated_utc = UTC_TIMESTAMP()
WHERE public_id = p_public_id
  AND is_active = 1;

-- Stored Procedure: sp_config_images_locations_get
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T094)
--
-- Purpose: the active image override for one exact (scope, scope_item_id) pair. Replaces the inline SELECT in
--          `ImageOverrideReadService.GetOverrideAsync` (FR-015).
--
-- Contract:
--   IN  p_scope          VARCHAR(16)    column width from config_images_locations
--   IN  p_scope_item_id  VARCHAR(190)
--   OUT zero or one row, the ten columns the caller maps (id, public_id, scope, scope_item_id, image_path,
--       is_active, created_by_user_id, updated_by_user_id, created_utc, updated_utc)
--
-- `is_active = 1` is part of the identity, not a filter the caller could add later: the override table is
-- soft-deleted, so a row whose `is_active` is 0 is a withdrawn override and must never be returned here. No row
-- is the caller's normal "no override" answer, which is why the procedure returns nothing rather than a null row.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_images_locations_get;

CREATE PROCEDURE sp_config_images_locations_get(
    IN p_scope VARCHAR(16),
    IN p_scope_item_id VARCHAR(190)
)
SELECT
    id,
    public_id,
    scope,
    scope_item_id,
    image_path,
    is_active,
    created_by_user_id,
    updated_by_user_id,
    created_utc,
    updated_utc
FROM config_images_locations
WHERE scope = p_scope
  AND scope_item_id = p_scope_item_id
  AND is_active = 1
LIMIT 1;

-- Stored Procedure: sp_config_images_locations_get_all
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T094)
--
-- Purpose: every active override, whatever its scope. Replaces the inline SELECT in
--          `ImageOverrideReadService.DetectOrphanedOverridesAsync` (FR-015).
--
-- Contract:
--   OUT one row per active override (the same ten columns). No ordering, deliberately: the caller checks each row
--       against its scope's own source table and collects the orphans, so the order it receives is irrelevant and
--       adding one here would only be a difference to explain later.
--
-- The caller is the orphan detector, which is why the active filter is the same `is_active = 1` the statement used
-- and why nothing else is narrowed: an orphan is exactly an active override whose scope item no longer exists.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_images_locations_get_all;

CREATE PROCEDURE sp_config_images_locations_get_all()
SELECT
    id,
    public_id,
    scope,
    scope_item_id,
    image_path,
    is_active,
    created_by_user_id,
    updated_by_user_id,
    created_utc,
    updated_utc
FROM config_images_locations
WHERE is_active = 1;

-- Stored Procedure: sp_config_images_locations_get_by_public_id
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T094)
--
-- Purpose: one active override, addressed by its public identifier. Replaces the inline SELECT in
--          `ImageOverrideReadService.GetOverrideByPublicIdAsync` (FR-015).
--
-- Contract:
--   IN  p_public_id  CHAR(36)     column width from config_images_locations.public_id
--   OUT zero or one row (the same ten columns); no row is the caller's "not found" answer.
--
-- `is_active = 1` matches the statement this replaces: a withdrawn override is not addressable by its public id,
-- and the Settings deep-link that uses this read must not resurrect one.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_images_locations_get_by_public_id;

CREATE PROCEDURE sp_config_images_locations_get_by_public_id(
    IN p_public_id CHAR(36)
)
SELECT
    id,
    public_id,
    scope,
    scope_item_id,
    image_path,
    is_active,
    created_by_user_id,
    updated_by_user_id,
    created_utc,
    updated_utc
FROM config_images_locations
WHERE public_id = p_public_id
  AND is_active = 1
LIMIT 1;

-- Stored Procedure: sp_config_images_locations_get_by_scope
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T094)
--
-- Purpose: every active override in one scope, newest first. Replaces the inline SELECT in
--          `ImageOverrideReadService.GetOverridesByScopeAsync` (FR-015).
--
-- Contract:
--   IN  p_scope  VARCHAR(16)
--   OUT one row per active override (same ten columns), ordered `updated_utc DESC` — the order the statement this
--       replaces used, which the Settings list depends on for "most recently changed first".
--
-- Same `is_active = 1` reasoning as `sp_config_images_locations_get`: withdrawn overrides are not part of the
-- scope's live set.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_images_locations_get_by_scope;

CREATE PROCEDURE sp_config_images_locations_get_by_scope(
    IN p_scope VARCHAR(16)
)
SELECT
    id,
    public_id,
    scope,
    scope_item_id,
    image_path,
    is_active,
    created_by_user_id,
    updated_by_user_id,
    created_utc,
    updated_utc
FROM config_images_locations
WHERE scope = p_scope
  AND is_active = 1
ORDER BY updated_utc DESC;

-- Stored Procedure: sp_config_images_locations_history_get
-- Engine: MySQL 5.7
-- Feature: 008-part-pictures (task T012)
--
-- Purpose: read one picture's change record, newest first, with the actor's display name (FR-027).
--
-- Contract:
--   IN  p_scope          VARCHAR(16)   the system the picture belongs to
--   IN  p_scope_item_id  VARCHAR(190)  the item code, category code, work centre id or part number
--   OUT a result set of previous_image_path, new_image_path, changed_by_user_id, changed_by_display_name,
--       changed_utc — one row per set or replace, newest first. It is a read and returns a result set, so it goes
--       through the query seam rather than the non-query one.
--
-- `changed_by_display_name` is joined rather than stored: the name a person is shown must be the name the person
-- has today, and a row that is NULL because the actor's profile was retired answers with an empty name rather
-- than losing the record. The actor's id and the moment are copied into the history row itself, so the record
-- survives its actor.
--
-- The ORDER is newest first and `id DESC` breaks a tie: two changes can share a second, and a record that showed
-- them in an arbitrary order would be a record that reported the wrong final picture.
--
-- The index idx_config_images_locations_history_scope_item (scope, scope_item_id, changed_utc) matches this
-- filter and this ordering left to right, which is why it is shaped that way rather than on the actor.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_images_locations_history_get;

CREATE PROCEDURE sp_config_images_locations_history_get(
    IN p_scope VARCHAR(16),
    IN p_scope_item_id VARCHAR(190)
)
SELECT
    h.previous_image_path,
    h.new_image_path,
    h.changed_by_user_id,
    COALESCE(u.display_name, '') AS changed_by_display_name,
    h.changed_utc
FROM
    config_images_locations_history h
    LEFT JOIN core_users_profiles u ON u.id = h.changed_by_user_id
WHERE
    h.scope = p_scope
    AND h.scope_item_id = p_scope_item_id
ORDER BY
    h.changed_utc DESC,
    h.id DESC;

-- Stored Procedure: sp_config_images_locations_insert
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T094), history row added by 008-part-pictures (task T014)
--
-- Purpose: create one image override. Replaces the inline INSERT in
--          `ImageOverrideWriteService.CreateOverrideAsync` (FR-015).
--
-- Contract:
--   IN  p_public_id      CHAR(36)      generated by the caller, which reads the row back by this value
--   IN  p_scope          VARCHAR(16)
--   IN  p_scope_item_id  VARCHAR(190)
--   IN  p_image_path     VARCHAR(500)
--   IN  p_user_id        BIGINT        NULL when the caller has no user
--   OUT affected row count (0 or 1); the caller treats anything but 1 as a database error, and MySQL's duplicate
--       key error for `uq_config_images_locations_scope_item` still surfaces as exception number 1062.
--
-- Field values the caller does not choose are generated here, matching the statement this replaces:
-- `is_active` is 1 because this is the create path, and both timestamps are `UTC_TIMESTAMP()` so the pair cannot
-- disagree. Both `*_by_user_id` columns take the same parameter — create and update are the same actor.
--
-- Parameter widths are the live column widths, so an over-long value fails here rather than being silently
-- truncated by the server.
--
-- ============================================================
-- 008-part-pictures: the picture change record (FR-027, task T014)
-- ============================================================
-- A first picture writes one row into `config_images_locations_history` with a NULL predecessor. That row is
-- written by the `AFTER INSERT` trigger below rather than by this procedure, and the reason is the contract above:
-- this procedure's answer to its caller IS its affected-row count, and MySQL reports, for a CALL, "the value that
-- it would return for the last statement executed within the procedure" (C API, mysql_affected_rows). A body that
-- wrapped the insert in BEGIN / START TRANSACTION / COMMIT would therefore report the count of its own COMMIT —
-- 0 — and every picture write in the application would be read as a database error. A trigger leaves this
-- statement exactly as it was, so the count the caller checks is still this insert's, while the history row is
-- written inside the same statement and therefore inside the same transaction: a change is never recorded without
-- happening, and never happens without being recorded.
--
-- Suppressing the record during a migration: the trigger records a first picture, which is what an application
-- write is. The recorded-path move (sp_config_images_locations_paths_move, T021) also updates image_path, but it is
-- a layout migration and not a picture change, so it sets the session flag `@mtm_picture_layout_move` and the
-- update trigger stays silent while it runs.
-- ============================================================

USE mtm_waitlist;

DROP TRIGGER IF EXISTS trg_config_images_locations_history_on_insert;

DROP PROCEDURE IF EXISTS sp_config_images_locations_insert;

CREATE PROCEDURE sp_config_images_locations_insert(
    IN p_public_id CHAR(36),
    IN p_scope VARCHAR(16),
    IN p_scope_item_id VARCHAR(190),
    IN p_image_path VARCHAR(500),
    IN p_user_id BIGINT
)
INSERT INTO config_images_locations (
    public_id,
    scope,
    scope_item_id,
    image_path,
    is_active,
    created_by_user_id,
    updated_by_user_id,
    created_utc,
    updated_utc
)
VALUES (
    p_public_id,
    p_scope,
    p_scope_item_id,
    p_image_path,
    1,
    p_user_id,
    p_user_id,
    UTC_TIMESTAMP(),
    UTC_TIMESTAMP()
);

-- DELIMITER because a trigger body is compound; see the note in
-- sp_auth_temporary_credential_attempt_record/create.sql.
DELIMITER $$

CREATE TRIGGER trg_config_images_locations_history_on_insert
AFTER INSERT ON config_images_locations
FOR EACH ROW
BEGIN
    INSERT INTO config_images_locations_history (
        public_id,
        image_location_id,
        scope,
        scope_item_id,
        previous_image_path,
        new_image_path,
        changed_by_user_id,
        changed_utc
    )
    VALUES (
        UUID(),
        NEW.id,
        NEW.scope,
        NEW.scope_item_id,
        NULL,
        NEW.image_path,
        NEW.created_by_user_id,
        NEW.created_utc
    );
END$$

DELIMITER ;

-- Stored Procedure: sp_config_images_locations_paths_move
-- Engine: MySQL 5.7
-- Feature: 008-part-pictures (task T021)
--
-- Purpose: rewrite the recorded picture paths from one layout to another, as the reviewed run-once step FR-036
--          calls for. One prefix in, one prefix out, and the rows it rewrote reported by the affected-row count.
--
-- Contract:
--   IN  p_old_prefix  VARCHAR(64)  the token every value to rewrite begins with, e.g. 'request_item'
--   IN  p_new_prefix  VARCHAR(64)  the token to put in its place, e.g. 'Waitlist/request_item'
--   OUT affected row count, through the non-query seam. The statement is a single UPDATE and is the procedure's
--       last statement, so MySQL reports this UPDATE's count for the CALL and a caller can say how many rows it
--       rewrote rather than guessing.
--
-- Why the prefix carries no separator: a recorded value is written with either separator depending on how it was
-- produced, and the move must not care. Rewriting only the leading token leaves whatever separator followed it
-- exactly where it was, so `request_item\pickup-coil.png` and `request_item/pickup-coil.png` both become
-- `Waitlist/request_item\pickup-coil.png` and `Waitlist/request_item/pickup-coil.png`.
--
-- Running it twice is safe. After the first run no value begins with the old prefix any more — a moved value
-- begins with the collection folder — so the second run matches nothing and reports zero rows. The two guards in
-- the WHERE clause are the same promise stated for the degenerate inputs: an empty prefix would match every row
-- and a prefix equal to its replacement would rewrite every row to itself, so neither is allowed to do anything.
--
-- Never run from application startup. Schema and data changes are hand-maintained, reviewed and promoted
-- (constitution III, database-schema-rules), and this one rewrites every picture the application has stored.
--
-- The picture change record: the image_path update triggers the AFTER UPDATE history trigger, and a layout move is
-- not a picture change. The caller sets the session flag `@mtm_picture_layout_move = 1` on the same connection
-- before calling this and clears it afterwards, which the trigger checks before recording. The paired seed does
-- exactly that; a hand-run move must too.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_images_locations_paths_move;

CREATE PROCEDURE sp_config_images_locations_paths_move(
    IN p_old_prefix VARCHAR(64),
    IN p_new_prefix VARCHAR(64)
)
UPDATE config_images_locations
SET image_path = CONCAT(
        p_new_prefix,
        SUBSTRING(image_path, CHAR_LENGTH(p_old_prefix) + 1)
    )
WHERE is_active = 1
  AND p_old_prefix <> ''
  AND p_old_prefix <> p_new_prefix
  AND image_path LIKE CONCAT(p_old_prefix, '%');

-- Stored Procedure: sp_config_images_locations_purge_inactive
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T094)
--
-- Purpose: permanently remove every withdrawn override. Replaces the inline `DELETE FROM … WHERE is_active = 0`
--          in `ImageOverrideWriteService.PurgeInactiveOverridesAsync` (FR-015). This is the only hard delete on
--          the table, and it is the deliberate escape hatch for the soft-delete design
--          (`sp_config_images_locations_delete` keeps the row; this is how an operator ultimately reclaims it).
--
-- Contract:
--   OUT affected row count — the number of rows actually purged. The caller returns this count to the UI, which
--       reports it, so a wrong number is a user-visible lie.
--
-- **The return value is why this site had to change.** The caller previously ran this DELETE through the
-- row-returning query helper and returned `rows.Count`. A DELETE returns no rows, so the count was always 0 —
-- the purge worked, but every caller was told nothing had been purged. The non-query path is what carries the
-- real affected-row count.
--
-- Unconditional apart from `is_active = 0`: no scope parameter, because purging is a whole-table maintenance
-- operation, and that matches the statement this replaces.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_images_locations_purge_inactive;

CREATE PROCEDURE sp_config_images_locations_purge_inactive()
DELETE FROM config_images_locations
WHERE is_active = 0;

-- Stored Procedure: sp_config_images_locations_reactivate
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T094)
--
-- Purpose: bring a soft-deleted override back to life with a new image path. Replaces the inline UPDATE in
--          `ImageOverrideWriteService.ReactivateOverrideAsync` (FR-015).
--
-- Contract:
--   IN  p_scope          VARCHAR(16)
--   IN  p_scope_item_id  VARCHAR(190)
--   IN  p_image_path     VARCHAR(500)
--   IN  p_user_id        BIGINT        NULL when the caller has no user
--   OUT affected row count; the caller treats less than 1 as a failure, which is also what it did before.
--
-- **No `is_active` predicate in the WHERE, matching the statement this replaces.** It reads as an omission but it
-- is not: the caller only reaches this path after `sp_config_images_locations_status_get` reported an existing
-- row whose `is_active` is 0, and the unique key guarantees that pair has exactly one row, so the update is
-- already aimed at that one row. Adding `AND is_active = 0` would be a tighter guard, but it would make the
-- procedure fail if the row had been flipped to active between the probe and this call, turning a harmless race
-- into a reported error; the current form is idempotent in that case, which is why it was written this way.
--
-- `created_utc`/`created_by_user_id` are left alone — this is the same logical row, so its creation record stays.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_images_locations_reactivate;

CREATE PROCEDURE sp_config_images_locations_reactivate(
    IN p_scope VARCHAR(16),
    IN p_scope_item_id VARCHAR(190),
    IN p_image_path VARCHAR(500),
    IN p_user_id BIGINT
)
UPDATE config_images_locations
SET image_path = p_image_path,
    is_active = 1,
    updated_by_user_id = p_user_id,
    updated_utc = UTC_TIMESTAMP()
WHERE scope = p_scope
  AND scope_item_id = p_scope_item_id;

-- Stored Procedure: sp_config_images_locations_recent_get
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T094)
--
-- Purpose: the most recently updated overrides, capped by the caller. Replaces the inline SELECT in
--          `ImageOverrideReadService.GetRecentlyUpdatedOverridesAsync` (FR-015).
--
-- Contract:
--   IN  p_max_rows  INT     how many rows to return
--   OUT up to `p_max_rows` rows (the same ten columns), ordered `updated_utc DESC`.
--
-- **This is the site whose `LIMIT` used to be interpolated straight into the statement text**
-- (`LIMIT {maxRecordCount}`), so it is the one read that genuinely needed a parameter. MySQL accepts an
-- integer-valued routine parameter directly in `LIMIT`, so the cap binds as `p_max_rows`.
--
-- Verified live on 5.7.24, because the accepted forms are narrower than they look: a routine parameter in `LIMIT`
-- works, and any expression does not — `LIMIT GREATEST(p,1)` is rejected with `ERROR 1327 Undeclared variable:
-- GREATEST`. A `BEGIN … END` body would be needed to clamp into a local variable first, and no other artifact in
-- this repo uses one (the client splits a routine body on `;` without a `DELIMITER` directive), so the clamp is
-- not applied here. `LIMIT 0` is legal and returns no rows; only `LIMIT NULL` errors, which the caller's
-- `maxRecordCount < 1` guard (`ArgumentException`) already prevents.
--
-- No `is_active` filter, deliberately, matching the statement this replaces: "recently updated" is an audit view
-- over the table and must be able to show a withdrawn override — that is how an operator sees what was
-- deactivated. Adding the filter here would silently hide those rows.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_images_locations_recent_get;

CREATE PROCEDURE sp_config_images_locations_recent_get(
    IN p_max_rows INT
)
SELECT
    id,
    public_id,
    scope,
    scope_item_id,
    image_path,
    is_active,
    created_by_user_id,
    updated_by_user_id,
    created_utc,
    updated_utc
FROM config_images_locations
ORDER BY updated_utc DESC
LIMIT p_max_rows;

-- Stored Procedure: sp_config_images_locations_scope_paths_get
-- Engine: MySQL 5.7
-- Feature: 008-part-pictures (task T013)
--
-- Purpose: every active picture path of one scope, as `scope_item_id` and `image_path` pairs. Two callers, and
-- both need the whole scope rather than one row.
--
--   1. The file-name collision check before a save (FR-007). A new picture's file name has to be compared against
--      the names the same scope and the same family folder already hold, case-insensitively, so that two part
--      numbers differing only by letter case are refused rather than silently becoming one file.
--   2. The subtraction that produces the missing-picture list (FR-026): the parts the application can name, minus
--      the rows this returns.
--
-- Reading the whole scope is deliberate. Both callers need to compare against every row, so a per-item procedure
-- would mean one round trip per part on a screen that lists hundreds. A scope holds the pictures for one system,
-- which is the unit both callers work in.
--
-- Only active rows are returned: an inactive row is not a picture, and a withdrawn picture must not hold a file
-- name against a part that wants it.
--
-- Contract:
--   IN  p_scope  VARCHAR(16)
--   OUT a result set of scope_item_id, image_path, ordered by scope_item_id so a caller that diffs two reads
--       gets a stable order.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_images_locations_scope_paths_get;

CREATE PROCEDURE sp_config_images_locations_scope_paths_get(
    IN p_scope VARCHAR(16)
)
SELECT
    i.scope_item_id,
    i.image_path
FROM
    config_images_locations i
WHERE
    i.scope = p_scope
    AND i.is_active = 1
ORDER BY
    i.scope_item_id;

-- Stored Procedure: sp_config_images_locations_status_get
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T094)
--
-- Purpose: the `is_active` state of one (scope, scope_item_id) pair, whether or not the override is live.
--          Replaces the inline `SELECT is_active … LIMIT 1` in `ImageOverrideWriteService.CreateOverrideAsync`
--          (FR-015).
--
-- Contract:
--   IN  p_scope          VARCHAR(16)
--   IN  p_scope_item_id  VARCHAR(190)
--   OUT zero or one row / one column: `is_active`. No row means the pair has never existed.
--
-- **There is deliberately no `is_active` filter here, and that is the whole point of the procedure.** The caller
-- has three distinct cases to tell apart before it can write — (a) no row, so INSERT; (b) an active row, so
-- report DUPLICATE_KEY; (c) an inactive row, which must be reactivated rather than re-inserted because the
-- unique key `uq_config_images_locations_scope_item` spans (scope, scope_item_id) regardless of `is_active`.
-- A filter here would collapse (b) and (c) into the same "no row" answer and turn case (c) into a duplicate-key
-- error at INSERT time. Every other read of this table filters to active rows; this one must not.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_images_locations_status_get;

CREATE PROCEDURE sp_config_images_locations_status_get(
    IN p_scope VARCHAR(16),
    IN p_scope_item_id VARCHAR(190)
)
SELECT is_active
FROM config_images_locations
WHERE scope = p_scope
  AND scope_item_id = p_scope_item_id
LIMIT 1;

-- Stored Procedure: sp_config_images_locations_update
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T094), history row added by 008-part-pictures (task T015)
--
-- Purpose: repoint one live override at a different image. Replaces the inline UPDATE in
--          `ImageOverrideWriteService.UpdateOverrideAsync` (FR-015).
--
-- Contract:
--   IN  p_scope          VARCHAR(16)
--   IN  p_scope_item_id  VARCHAR(190)
--   IN  p_image_path     VARCHAR(500)
--   IN  p_user_id        BIGINT        NULL when the caller has no user
--   OUT affected row count.
--
-- `AND is_active = 1` is kept from the statement this replaces: an update is only meaningful for a live override,
-- and the caller has already reported NOT_FOUND when it could not read one. `created_*` columns are untouched —
-- repointing an image is not a new row.
--
-- ============================================================
-- 008-part-pictures: the picture change record (FR-027, task T015)
-- ============================================================
-- A replacement writes one row into `config_images_locations_history` carrying the path it replaced. That row is
-- written by the `AFTER UPDATE` trigger below rather than by this procedure, for the same reason T014 records: this
-- procedure's answer to its caller is its affected-row count, and a CALL reports the count of the last statement
-- it executed, so a body ending in COMMIT would report 0 and every picture write would be read as a database
-- error. A trigger leaves this statement — and therefore its signature and its answer — exactly as they were,
-- while the history row is written inside the same statement and so inside the same transaction.
--
-- Two guards on the trigger, and both matter:
--   * `NOT (OLD.image_path <=> NEW.image_path)` — only a path that actually changed is a picture change. Clearing
--     `is_active` to withdraw a picture updates the row without changing its path, and the change record has
--     nothing to say about it.
--   * `@mtm_picture_layout_move IS NULL` — the recorded-path move (sp_config_images_locations_paths_move, T021)
--     rewrites every image_path in the store as a layout migration. Without this guard that one reviewed step
--     would write a change row per stored picture, each naming an actor who never touched it.
-- ============================================================

USE mtm_waitlist;

DROP TRIGGER IF EXISTS trg_config_images_locations_history_on_update;

DROP PROCEDURE IF EXISTS sp_config_images_locations_update;

CREATE PROCEDURE sp_config_images_locations_update(
    IN p_scope VARCHAR(16),
    IN p_scope_item_id VARCHAR(190),
    IN p_image_path VARCHAR(500),
    IN p_user_id BIGINT
)
UPDATE config_images_locations
SET image_path = p_image_path,
    updated_by_user_id = p_user_id,
    updated_utc = UTC_TIMESTAMP()
WHERE scope = p_scope
  AND scope_item_id = p_scope_item_id
  AND is_active = 1;

-- DELIMITER because a trigger body is compound; see the note in
-- sp_auth_temporary_credential_attempt_record/create.sql.
DELIMITER $$

CREATE TRIGGER trg_config_images_locations_history_on_update
AFTER UPDATE ON config_images_locations
FOR EACH ROW
BEGIN
    IF NOT (OLD.image_path <=> NEW.image_path) AND @mtm_picture_layout_move IS NULL THEN
        INSERT INTO config_images_locations_history (
            public_id,
            image_location_id,
            scope,
            scope_item_id,
            previous_image_path,
            new_image_path,
            changed_by_user_id,
            changed_utc
        )
        VALUES (
            UUID(),
            NEW.id,
            NEW.scope,
            NEW.scope_item_id,
            OLD.image_path,
            NEW.image_path,
            NEW.updated_by_user_id,
            NEW.updated_utc
        );
    END IF;
END$$

DELIMITER ;

-- Stored Procedure: sp_config_permissions_feature_baseline_get
-- Engine: MySQL 5.7
-- Feature: 006-user-management-and-permissions (task T060)
--
-- Purpose: the roles whose baseline gives one feature, read from the seeded baselines (FR-075).
--
-- Contract:
--   IN  p_setting_key VARCHAR(190)  a key in the permission namespace
--
--   OUT zero or more rows: role_code, role_name, setting_value_bool
--
-- WHY THIS READ EXISTS RATHER THAN A SECOND COPY BESIDE THE VIEW. The answer to "which roles' baselines give this"
-- is the seeded data, and the declaration's two-direction check ties the declaration to that same data (FR-046,
-- FR-047, FR-048). Restating the answer beside the view would be a third copy, and a third copy is what drifts.
-- The view therefore asks the store what the baselines say.
--
-- Only `role`-scoped rows are returned. A person's own row is not a baseline, and it is the OTHER query on this
-- page — the one that names the people who differ — that answers about people.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_permissions_feature_baseline_get;

CREATE PROCEDURE sp_config_permissions_feature_baseline_get(
    IN p_setting_key VARCHAR(190)
)
SELECT r.role_code,
       r.role_name,
       v.setting_value_bool
FROM config_settings_values v
INNER JOIN auth_roles_catalog r
        ON v.scope_key = CONCAT('role:', r.role_code)
WHERE v.setting_key = p_setting_key
  AND v.scope_type = 'role'
  AND v.value_type = 'bool'
  AND v.setting_value_bool = 1
ORDER BY r.role_rank DESC, r.role_code ASC;

-- Stored Procedure: sp_config_permissions_feature_holders_get
-- Engine: MySQL 5.7
-- Feature: 006-user-management-and-permissions (task T054)
--
-- Purpose: answer "who holds this feature", reading only the people who DIFFER from their role's baseline, so the
--          second view on the permissions page reads the few people who were chosen for rather than every person
--          in the store (FR-076).
--
-- Contract:
--   IN  p_setting_key VARCHAR(190)  a key in the permission namespace
--
--   OUT zero or more rows: user_id, display_name, employee_identifier, role_code, is_active, setting_value_bool
--
-- Read-only: nothing here writes, and there is no counterpart write. The view it serves changes nothing, and
-- every change still happens on the person's own page (FR-077).
--
-- What it does NOT return is as important as what it does: the roles whose BASELINE gives the key are deliberately
-- absent. Those are read from the seeded baselines, which the declaration's two-direction check ties to the
-- declaration (FR-046, FR-047, FR-048), and restating them here would be a second copy of the answers that could
-- drift from the first. This procedure answers about people; the baselines answer about roles.
--
-- A person is listed when their own stored value differs from their role's baseline in EITHER direction, so a
-- person whose access was taken away is named exactly as one who was given more (FR-076). A person holding the
-- value but switched off is listed and carries `is_active` so the view can mark them (FR-079).
--
-- The person is matched on `scope_key` rather than on the `user_id` column. That is the keying the data model
-- pins for a person-scoped row, and the same choice sp_config_permissions_user_get documents: a row written with
-- the right `scope_key` and no `user_id` is invisible to a `user_id`-keyed join. That was a real failure seen by
-- running it.
--
-- A person whose role holds NO baseline row for the key is listed when they hold a stored value, because they
-- differ from what their role supplies. Their role supplies the shipped fallback in that case, which lives in the
-- declaration rather than in the store, so this read cannot compare against it; the shipped baselines cover every
-- role the catalogue holds, which is what makes that case theoretical rather than ordinary.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_permissions_feature_holders_get;

CREATE PROCEDURE sp_config_permissions_feature_holders_get(
    IN p_setting_key VARCHAR(190)
)
SELECT u.id AS user_id,
       COALESCE(u.display_name, '') AS display_name,
       COALESCE(u.employee_identifier, '') AS employee_identifier,
       COALESCE(hr.role_code, '') AS role_code,
       u.is_active,
       ov.setting_value_bool
FROM config_settings_values ov
INNER JOIN core_users_profiles u
        ON u.id = CAST(SUBSTRING(ov.scope_key, LENGTH('user:') + 1) AS UNSIGNED)
LEFT JOIN (
    SELECT ra.user_id,
           r.role_code,
           r.role_rank
    FROM auth_roles_assignments ra
    INNER JOIN auth_roles_catalog r ON r.id = ra.role_id
) hr ON hr.user_id = u.id
     AND hr.role_rank = (
         SELECT MAX(r2.role_rank)
         FROM auth_roles_assignments ra2
         INNER JOIN auth_roles_catalog r2 ON r2.id = ra2.role_id
         WHERE ra2.user_id = u.id
     )
LEFT JOIN config_settings_values rv
       ON rv.setting_key = ov.setting_key
      AND rv.scope_type = 'role'
      AND rv.scope_key = CONCAT('role:', COALESCE(hr.role_code, ''))
      AND rv.value_type = 'bool'
WHERE ov.setting_key = p_setting_key
  AND ov.scope_type = 'user'
  AND ov.scope_key LIKE 'user:%'
  AND ov.value_type = 'bool'
  AND (rv.setting_value_bool IS NULL OR IFNULL(ov.setting_value_bool, -1) <> IFNULL(rv.setting_value_bool, -1))
ORDER BY u.is_active DESC, u.display_name ASC;

-- Stored Procedure: sp_config_permissions_reversal_get
-- Engine: MySQL 5.7
-- Feature: 006-user-management-and-permissions (task T055)
--
-- Purpose: the recorded history of the most recent permission save for one person, so that save can be reversed
--          as a whole (FR-069, FR-071). This is a read of config_settings_history, which already exists; the
--          reversal adds no store of its own.
--
-- Contract:
--   IN  p_user_id BIGINT  the person whose last save is being reversed
--
--   OUT zero or more rows: setting_key, previous_setting_value_bool, changed_setting_value_bool,
--       baseline_setting_value_bool, changed_utc
--
-- The rows of one save are found by their exact `changed_utc`, which works because
-- sp_config_permissions_user_set reads the clock ONCE per call and stamps every row it writes with that one
-- value. Nothing about this read guesses a window: it takes the newest timestamp recorded against this person's
-- own scope, and returns every row carrying it.
--
-- The scope is `user:<id>` and nothing else. A settings change made through the ordinary settings path for the
-- same person is not a permission change, and reversing one must not reverse the other.
--
-- WHY THE BASELINE IS RETURNED. `previous_setting_value_bool` is NULL for a permission the person had no stored
-- choice about before the save, and the value then in force was their role's baseline. The reversal cannot restore
-- "no row" by deleting one, because this history table names the value row it changed and that row would be gone:
-- the foreign key from config_settings_history.config_setting_id to config_settings_values.id refused it when it
-- was tried. So the reversal writes the value that was in force instead, and it needs the baseline here to know
-- what that value was. What is restored is therefore the value, and the row that carries it is the person's own
-- rather than the role's: the page marks it as a choice for the person rather than as inherited, which is the one
-- observable difference and is recorded rather than hidden.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_permissions_reversal_get;

CREATE PROCEDURE sp_config_permissions_reversal_get(
    IN p_user_id BIGINT
)
SELECT h.setting_key,
       h.previous_setting_value_bool,
       h.changed_setting_value_bool,
       (
           SELECT rv.setting_value_bool
           FROM config_settings_values rv
           WHERE rv.setting_key = h.setting_key
             AND rv.scope_type = 'role'
             AND rv.scope_key = CONCAT(
                     'role:',
                     COALESCE((
                         SELECT r.role_code
                         FROM auth_roles_assignments ra
                         INNER JOIN auth_roles_catalog r ON r.id = ra.role_id
                         WHERE ra.user_id = p_user_id
                         ORDER BY r.role_rank DESC, r.role_code ASC
                         LIMIT 1
                     ), '')
                 )
             AND rv.value_type = 'bool'
           LIMIT 1
       ) AS baseline_setting_value_bool,
       h.changed_utc
FROM config_settings_history h
WHERE h.scope_key = CONCAT('user:', p_user_id)
  AND h.setting_key LIKE 'permission.%'
  AND h.changed_utc = (
        SELECT MAX(h2.changed_utc)
        FROM config_settings_history h2
        WHERE h2.scope_key = CONCAT('user:', p_user_id)
          AND h2.setting_key LIKE 'permission.%'
      )
ORDER BY h.id ASC;

-- Stored Procedure: sp_config_permissions_user_get
-- Engine: MySQL 5.7
-- Feature: 006-user-management-and-permissions (task T014)
--
-- Purpose: the permission rows that are stored for one person and for their role, so the page can show which
--          of them were chosen for the person and which are inherited from the role.
--
-- Contract:
--   IN  p_user_id   BIGINT   the person
--
--   OUT zero or more rows: setting_key, scope_type, scope_key, setting_value_bool, updated_utc
--
-- What it returns is what is STORED, not what is in force. The caller composes the answer: a key with a
-- `user` row takes it, a key with only a `role` row inherits it, and a key with neither falls back to the
-- shipped fallback. That composition is FR-049's order, and keeping it out of the store is what lets the same
-- declaration serve the page, the gate and the who-holds-this view.
--
-- The role is resolved INSIDE this procedure from the person's own assignment, highest rung first, so no caller
-- can ask about a role that is not the person's (FR-049, FR-017).
--
-- Only keys in the `permission.` namespace are returned. A person's rows in this table also carry preferences
-- that are not permissions — the saved roster filter, for one — and those are not part of this answer. Filtering
-- here rather than in the caller keeps the namespace rule in one place, the same rule
-- sp_config_permissions_user_set refuses to break on the way in.
--
-- Both branches match on `scope_key` — `user:<id>` and `role:<role_code>` — rather than on the `user_id` column.
-- `scope_key` is the keying the data model pins ("the person permission value is a `user`-scoped row in the same
-- table, `scope_key` `user:<id>`"), so this read does not depend on a second column being populated by whoever
-- writes the row. That was a real failure seen by running it: a row written with the right `scope_key` and no
-- `user_id` was invisible to the `user_id`-keyed form.
--
-- Users, not roles: this read never answers "who holds this", which is
-- sp_config_permissions_feature_holders_get's job.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_permissions_user_get;

-- DELIMITER because this body is compound; see the note in
-- sp_auth_temporary_credential_attempt_record/create.sql.
DELIMITER $$

CREATE PROCEDURE sp_config_permissions_user_get(
    IN p_user_id BIGINT
)
BEGIN
    DECLARE v_role_code VARCHAR(64) DEFAULT '';

    SELECT COALESCE(r.role_code, '')
    INTO v_role_code
    FROM auth_roles_assignments ra
    INNER JOIN auth_roles_catalog r ON r.id = ra.role_id
    WHERE ra.user_id = p_user_id
    ORDER BY r.role_rank DESC, r.role_code ASC
    LIMIT 1;

    SELECT v.setting_key,
           v.scope_type,
           v.scope_key,
           v.setting_value_bool,
           v.updated_utc
    FROM config_settings_values v
    WHERE v.setting_key LIKE 'permission.%'
      AND (
            (v.scope_type = 'user' AND v.scope_key = CONCAT('user:', p_user_id))
            OR (v.scope_type = 'role' AND v.scope_key = CONCAT('role:', v_role_code))
      )
    ORDER BY v.setting_key ASC, v.scope_type ASC;
END$$

DELIMITER ;

-- Stored Procedure: sp_config_permissions_user_set
-- Engine: MySQL 5.7
-- Feature: 006-user-management-and-permissions (task T054; amended by T055)
--
-- Purpose: take a whole change set as ONE call and apply it as one act, so a save of several permissions and the
--          reversal of that save are the same call with the same atomicity (FR-071, FR-072).
--
-- Contract:
--   IN  p_user_id       BIGINT        the person the permissions are being set for
--   IN  p_actor_user_id BIGINT        the person performing the change
--   IN  p_changes_json  JSON          [ { "key": ..., "from": ..., "to": ... }, ... ]
--
--   OUT the affected-row count, through the non-query seam. This is a write and returns no result set.
--
-- `from` is the value the caller last saw, and it is what makes a value that has moved impossible to overwrite
-- silently (FR-070). JSON null means "there was no stored value for this person", and it is refused if there now
-- is one.
--
-- `to` is the value to write. It is a value and not an absence: the reversal restores the value that was in force
-- before a save rather than deleting the person's row, because this history table names the value row it changed
-- and the foreign key refuses a row naming one that is gone. That is recorded in
-- sp_config_permissions_reversal_get's header, which is where the reversal is built, and it is the one observable
-- difference a reversal leaves: the restored value is carried by the person's own row rather than inherited.
--
-- THIS IS THE FIRST PLACE A PER-PERSON PERMISSION ROW IS EVER WRITTEN, and it must not run before the settings
-- scope precedence has been re-ranked, so that a person's own value wins over an inherited one (FR-053, decision
-- 29). The re-rank ships in the same feature's foundational phase and the order is a gate, not advice: a row
-- written under the old order would be silently overridden, and nothing would report it.
--
-- The actor's own rung, and the target's, are read here from auth_roles_assignments joined to
-- auth_roles_catalog. Neither is taken from the caller (FR-025).
--
-- Refusals, reported as a stable token so the caller can answer in the reader's words. The token is followed by
-- the key it is about where there is one, so "which key moved" is reported rather than only that something did:
--   mtm_target_outranks_actor        the target's rung is above the actor's
--   mtm_permission_gate_fixed        the set names the permission that opens this page
--   mtm_permission_key_invalid       the set names a key outside the permission namespace
--   mtm_permission_value_moved:<key> the stored value is not the `from` the caller last saw
--
-- `mtm_permission_key_invalid` is NOT in the refusal list contracts/database-contract.md pins. That list carries
-- no token for the namespace rule, and reusing one of the tokens it does carry would report a different refusal
-- than the one that happened, so the token is added and the contract is updated in the same change rather than
-- the rule being silently dropped.
--
-- A REVERSAL IS THE SAME CALL, which is why it obeys the same rule as the change it reverses (FR-069): the caller
-- sends the values back the other way round, and every check below applies to it exactly as it applied to the
-- save. There is deliberately no separate reversal path, because a second path would be a second rule.
--
-- ONE CLOCK FOR THE WHOLE CALL. `v_now` is read once and used by every row this call writes, so the rows of one
-- save share an exact `changed_utc` and the reversal can find them as a group. `UTC_TIMESTAMP()` per statement
-- would not do that: it returns the time the statement began, so a save of several keys straddling a second
-- boundary would write two timestamps and the reversal would reverse half of it. That is a real hazard and this
-- is the fix, not a precaution.
--
-- An EMPTY SET, and an entry that changes nothing, write NOTHING AT ALL (FR-068): the procedure returns before
-- the transaction opens when the set is empty, and skips the history row for an entry whose value already matches
-- what is stored. That is also why the page can treat "nothing has changed" as unavailable rather than as a write
-- that happens to have no effect.
--
-- One history row per changed key carries the actor, the key, the scope, both values and the time (FR-072). A
-- removal records the value it removed as `previous_setting_value_bool` and writes NULL as the changed value,
-- which is what "this person no longer has a choice here" looks like in a value column.
--
-- THE VALUE ROW'S ID IS READ, NEVER TAKEN FROM LAST_INSERT_ID(). The upsert takes the UPDATE branch whenever the
-- person already has a row of their own, and an upsert that updated generates no id: LAST_INSERT_ID() then answers
-- with whatever the last insert on the connection generated, which on a pooled connection is another table's id
-- entirely. That is not a precaution — it named a config_settings_history row as a value row and the foreign key
-- refused the reversal, which is how it was found by running a save and its reversal against the live store.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_permissions_user_set;

-- DELIMITER because this body is compound; see the note in
-- sp_auth_temporary_credential_attempt_record/create.sql.
DELIMITER $$

CREATE PROCEDURE sp_config_permissions_user_set(
    IN p_user_id BIGINT,
    IN p_actor_user_id BIGINT,
    IN p_changes_json JSON
)
BEGIN
    DECLARE v_count INT DEFAULT 0;
    DECLARE v_index INT DEFAULT 0;
    DECLARE v_key VARCHAR(190) DEFAULT '';
    DECLARE v_from_raw JSON DEFAULT NULL;
    DECLARE v_from_text VARCHAR(32) DEFAULT NULL;
    DECLARE v_from_bool TINYINT(1) DEFAULT NULL;
    DECLARE v_to_text VARCHAR(32) DEFAULT NULL;
    DECLARE v_to_bool TINYINT(1) DEFAULT 0;
    DECLARE v_target_rank INT DEFAULT 0;
    DECLARE v_actor_rank INT DEFAULT 0;
    DECLARE v_scope_key VARCHAR(255) DEFAULT '';
    DECLARE v_existing_count INT DEFAULT 0;
    DECLARE v_existing_bool TINYINT(1) DEFAULT NULL;
    DECLARE v_setting_id BIGINT DEFAULT NULL;
    DECLARE v_previous_bool TINYINT(1) DEFAULT NULL;
    DECLARE v_skip TINYINT(1) DEFAULT 0;
    DECLARE v_now DATETIME;
    DECLARE v_signal_text VARCHAR(255) DEFAULT '';

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    SET v_count = IFNULL(JSON_LENGTH(p_changes_json), 0);

    -- Nothing to write. No transaction opens, so no row and no history record is written (FR-068).
    IF v_count > 0 THEN
        SET v_scope_key = CONCAT('user:', p_user_id);
        SET v_now = UTC_TIMESTAMP();

        START TRANSACTION;

        SELECT COALESCE(MAX(r.role_rank), 0)
        INTO v_target_rank
        FROM auth_roles_assignments ra
        INNER JOIN auth_roles_catalog r ON r.id = ra.role_id
        WHERE ra.user_id = p_user_id;

        SELECT COALESCE(MAX(r.role_rank), 0)
        INTO v_actor_rank
        FROM auth_roles_assignments ra
        INNER JOIN auth_roles_catalog r ON r.id = ra.role_id
        WHERE ra.user_id = p_actor_user_id;

        IF v_target_rank > v_actor_rank THEN
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'mtm_target_outranks_actor';
        END IF;

        WHILE v_index < v_count DO
            SET v_skip = 0;

            SET v_key = COALESCE(JSON_UNQUOTE(JSON_EXTRACT(p_changes_json, CONCAT('$[', v_index, '].key'))), '');
            SET v_from_raw = JSON_EXTRACT(p_changes_json, CONCAT('$[', v_index, '].from'));
            SET v_to_text = LOWER(COALESCE(JSON_UNQUOTE(JSON_EXTRACT(p_changes_json, CONCAT('$[', v_index, '].to'))), 'false'));

            SET v_from_text = CASE
                WHEN v_from_raw IS NULL OR JSON_TYPE(v_from_raw) = 'NULL' THEN NULL
                ELSE LOWER(JSON_UNQUOTE(v_from_raw))
            END;

            SET v_from_bool = CASE
                WHEN v_from_text IS NULL THEN NULL
                WHEN v_from_text IN ('true', '1') THEN 1
                ELSE 0
            END;

            SET v_to_bool = IF(v_to_text IN ('true', '1'), 1, 0);

            IF v_key = '' THEN
                SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'mtm_permission_key_invalid:';
            END IF;
            -- The one fixed row: reading the declaration to decide whether the declaration may be edited would
            -- be circular, so this is refused here rather than on the page alone (FR-059).
            IF v_key = 'permission.admin.permissions' THEN
                SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'mtm_permission_gate_fixed:permission.admin.permissions';
            END IF;

            -- Outside the namespace this procedure owns. A preference is not a permission, and this call must
            -- not become a general settings writer through the back door.
            --
            -- MySQL 5.7's SIGNAL takes a literal or a variable in its SET clause and nothing else, so the two
            -- refusals that name the key build the text in a local variable first. A function call in the SET
            -- clause is a syntax error, which is how this was found by running it.
            IF v_key NOT LIKE 'permission.%' THEN
                SET v_signal_text = CONCAT('mtm_permission_key_invalid:', v_key);
                SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = v_signal_text;
            END IF;

            SELECT COUNT(*), MAX(v.setting_value_bool)
            INTO v_existing_count, v_existing_bool
            FROM config_settings_values v
            WHERE v.setting_key = v_key
              AND v.scope_key = v_scope_key;

            -- The value must still be the one the caller last saw, or it is overwritten blindly and a change
            -- somebody else made is lost without anybody being told (FR-070).
            IF v_from_bool IS NULL THEN
                IF v_existing_count > 0 THEN
                    SET v_signal_text = CONCAT('mtm_permission_value_moved:', v_key);
                    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = v_signal_text;
                END IF;
            ELSE
                IF v_existing_count = 0 OR IFNULL(v_existing_bool, -1) <> v_from_bool THEN
                    SET v_signal_text = CONCAT('mtm_permission_value_moved:', v_key);
                    SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = v_signal_text;
                END IF;
            END IF;

            SET v_previous_bool = v_existing_bool;
            SET v_setting_id = NULL;

            IF v_existing_count = 0 OR IFNULL(v_existing_bool, -1) <> v_to_bool THEN
                INSERT INTO config_settings_values (
                    public_id,
                    setting_key,
                    scope_type,
                    scope_key,
                    user_id,
                    setting_value_bool,
                    value_type,
                    updated_by_user_id,
                    updated_utc
                )
                VALUES (
                    UUID(),
                    v_key,
                    'user',
                    v_scope_key,
                    p_user_id,
                    v_to_bool,
                    'bool',
                    p_actor_user_id,
                    v_now
                )
                ON DUPLICATE KEY UPDATE
                    setting_value_bool = VALUES(setting_value_bool),
                    value_type = VALUES(value_type),
                    user_id = VALUES(user_id),
                    updated_by_user_id = VALUES(updated_by_user_id),
                    updated_utc = VALUES(updated_utc);

                -- The row's id is READ rather than taken from LAST_INSERT_ID(). An upsert that took the UPDATE
                -- branch generates no id at all, and LAST_INSERT_ID() then answers with whatever the last insert
                -- on this connection generated — on a pooled connection that is some other table's id entirely.
                -- It named a config_settings_history row as a value row and the foreign key refused the history
                -- write, which is how this was found by running it. The read is unconditional, because a
                -- non-zero answer is exactly as possible as a zero one and the guard below could not tell them
                -- apart.
                SET v_setting_id = NULL;

                SELECT v.id
                INTO v_setting_id
                FROM config_settings_values v
                WHERE v.setting_key = v_key
                  AND v.scope_key = v_scope_key
                LIMIT 1;
            ELSE
                -- The value is already what was asked for, so nothing changed and no history row is written.
                SET v_skip = 1;
            END IF;

            IF v_skip = 0 THEN
                INSERT INTO config_settings_history (
                    public_id,
                    config_setting_id,
                    setting_key,
                    scope_type,
                    scope_key,
                    user_id,
                    previous_setting_value_bool,
                    changed_setting_value_bool,
                    value_type,
                    changed_by_user_id,
                    changed_utc
                )
                VALUES (
                    UUID(),
                    v_setting_id,
                    v_key,
                    'user',
                    v_scope_key,
                    p_user_id,
                    v_previous_bool,
                    v_to_bool,
                    'bool',
                    p_actor_user_id,
                    v_now
                );
            END IF;

            SET v_index = v_index + 1;
        END WHILE;

        COMMIT;
    END IF;
END$$

DELIMITER ;

-- Create procedure: sp_config_settings_get_effective
-- Engine: MySQL 5.7

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_settings_get_effective;

CREATE PROCEDURE sp_config_settings_get_effective(
    IN p_setting_key VARCHAR(190),
    IN p_computer_id BIGINT,
    IN p_user_id BIGINT
)
SELECT
    setting_key,
    scope_type,
    scope_key,
    computer_id,
    user_id,
    setting_value,
    setting_value_int,
    setting_value_bool,
    setting_value_decimal,
    setting_value_datetime_utc,
    value_type,
    updated_by_user_id,
    updated_utc,
    fn_config_settings_scope_rank(scope_type) AS scope_rank
FROM config_settings_values
WHERE setting_key = p_setting_key
  AND (
        (scope_type = 'computer' AND computer_id = p_computer_id)
        OR scope_type = 'all_users'
        OR (scope_type = 'user' AND user_id = p_user_id)
        OR scope_type IN ('admin', 'developer')
      )
ORDER BY fn_config_settings_scope_rank(scope_type) DESC, updated_utc DESC
LIMIT 1;

-- Create procedure: sp_config_settings_upsert
-- Engine: MySQL 5.7
--
-- This is NOT the permission write path, deliberately (006-user-management-and-permissions, task T009).
-- A permission value is written only by `sp_config_permissions_user_set`, which enforces the rank rule, the
-- moved-value check and the one fixed row in one transaction and writes the history row itself. Routing a
-- permission through here would bypass all four.
--
-- The `ELSE 'developer'` branch below therefore stays as it is. It is a known trap, and it is left in place
-- rather than fixed: its job is to give an unrecognised scope a deterministic `scope_key` instead of a NULL,
-- and the `role` scope is never written through this procedure. Seeded role baselines are plain SQL inserts in
-- Database/Seeds/seed_permission_role_baselines, and a person's own rows go through the change-set procedure
-- named above. Adding a `WHEN 'role'` branch here would create a second way to write a role baseline, which is
-- exactly what FR-048 keeps as data and FR-046 keeps in one place.
--
-- The equivalent trap on the read side is worth knowing too: `fn_config_settings_scope_rank` ranks `role` 3 and
-- `user` 6, so a row written with the wrong scope_key is not merely mislabelled, it resolves at the wrong rung.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_settings_upsert;

CREATE PROCEDURE sp_config_settings_upsert(
    IN p_setting_key VARCHAR(190),
    IN p_scope_type VARCHAR(16),
    IN p_computer_id BIGINT,
    IN p_user_id BIGINT,
    IN p_setting_value TEXT,
    IN p_setting_value_int BIGINT,
    IN p_setting_value_bool TINYINT,
    IN p_setting_value_decimal DECIMAL(18, 6),
    IN p_setting_value_datetime_utc DATETIME,
    IN p_value_type VARCHAR(32),
    IN p_updated_by_user_id BIGINT
)
INSERT INTO config_settings_values (
    public_id,
    setting_key,
    scope_type,
    scope_key,
    computer_id,
    user_id,
    setting_value,
    setting_value_int,
    setting_value_bool,
    setting_value_decimal,
    setting_value_datetime_utc,
    value_type,
    updated_by_user_id,
    updated_utc
)
SELECT
    UUID(),
    TRIM(p_setting_key),
    LOWER(TRIM(p_scope_type)),
    CASE LOWER(TRIM(p_scope_type))
        WHEN 'computer' THEN CONCAT('computer:', p_computer_id)
        WHEN 'user' THEN CONCAT('user:', p_user_id)
        WHEN 'all_users' THEN 'all_users'
        WHEN 'admin' THEN 'admin'
        ELSE 'developer'
    END,
    p_computer_id,
    p_user_id,
    p_setting_value,
    p_setting_value_int,
    p_setting_value_bool,
    p_setting_value_decimal,
    p_setting_value_datetime_utc,
    p_value_type,
    p_updated_by_user_id,
    UTC_TIMESTAMP()
FROM dual
ON DUPLICATE KEY UPDATE
    setting_value = VALUES(setting_value),
    setting_value_int = VALUES(setting_value_int),
    setting_value_bool = VALUES(setting_value_bool),
    setting_value_decimal = VALUES(setting_value_decimal),
    setting_value_datetime_utc = VALUES(setting_value_datetime_utc),
    value_type = VALUES(value_type),
    updated_by_user_id = VALUES(updated_by_user_id),
    updated_utc = UTC_TIMESTAMP();

-- Stored Procedure: sp_config_settings_values_delete
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T096)
--
-- Purpose
-- -------
-- Delete the configuration override stored for one exact (setting_key, scope_key) pair, for
-- `MTM_Waitlist.Settings/Services/ConfigSettingsValueService.DeleteSettingValueAsync`.
--
-- It replaces the caller's inline `DELETE FROM config_settings_values WHERE setting_key = … AND scope_key = …`
-- (FR-015, constitution III). The predicate is identical; only the location of the statement changed.
--
-- Contract
-- --------
--   IN  p_setting_key  VARCHAR(190)   exact setting key (column width: varchar(190))
--   IN  p_scope_key    VARCHAR(255)   exact scope key (column width: varchar(255))
--
--   OUT  no result set. The affected-row count reaches the caller from the client (MySqlConnector's
--        non-query return value); a delete that matches no row is a successful no-op with a count of 0,
--        exactly as the caller's own inline statement behaved.
--
-- Deliberately a hard delete of an override row, not of a primary entity: the override is a disposable
-- wrapper around a value that always has an appsettings.json fallback, which is why removing it is safe and
-- why the caller documents "a missing override must never break configuration resolution". Nothing else in
-- the schema references this row (no foreign key points at config_settings_values).
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_settings_values_delete;

CREATE PROCEDURE sp_config_settings_values_delete(
    IN p_setting_key VARCHAR(190),
    IN p_scope_key VARCHAR(255)
)
DELETE FROM config_settings_values
WHERE setting_key = p_setting_key
  AND scope_key = p_scope_key;

-- Stored Procedure: sp_config_settings_values_get
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T091)
--
-- Purpose
-- -------
-- Return the configuration override stored for one exact (setting_key, scope_key) pair, for
-- `MTM_Waitlist.Settings/Services/ConfigSettingsValueService.GetSettingValueAsync`.
--
-- Why this is not sp_config_settings_get_effective (recorded: T091 asked for that one)
-- ---------------------------------------------------------------------------------
-- That procedure answers a different question. It resolves the *effective* value across a precedence
-- chain — `WHERE setting_key = p_setting_key AND (computer match OR all_users OR user match OR admin OR
-- developer)` ordered by `fn_config_settings_scope_rank(scope_type) DESC, updated_utc DESC LIMIT 1` — and
-- it takes `(p_setting_key, p_computer_id, p_user_id)`, not a scope key. It also returns a different column
-- set: no `id`, no `public_id`, no `scope_key`, no `scope_type`.
--
-- The caller needs the *exact* override row for the scope it was asked about, and it parses `id`,
-- `public_id`, `scope_key` and `scope_type` off the result. Routing it to the precedence resolver would
-- have silently changed which row is read (a broader-scope fallback would be returned where the caller
-- expects `null`) and would have dropped four mapped columns. Verified against the live definition before
-- switching, which is exactly what this task asked for.
--
-- Contract
-- --------
--   IN  p_setting_key  VARCHAR(190)   exact setting key (column width: varchar(190))
--   IN  p_scope_key    VARCHAR(255)   exact scope key (column width: varchar(255))
--
--   OUT  zero or one row — the same fifteen columns and the same `LIMIT 1` the inline statement returned.
--
-- Column widths match `config_settings_values` as deployed (setting_key varchar(190), scope_key
-- varchar(255)); a wider parameter would only invite truncation-free mismatches that can never match a row.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_config_settings_values_get;

CREATE PROCEDURE sp_config_settings_values_get(
    IN p_setting_key VARCHAR(190),
    IN p_scope_key VARCHAR(255)
)
SELECT
    id,
    public_id,
    setting_key,
    scope_type,
    scope_key,
    computer_id,
    user_id,
    setting_value,
    setting_value_int,
    setting_value_bool,
    setting_value_decimal,
    setting_value_datetime_utc,
    value_type,
    updated_by_user_id,
    updated_utc
FROM config_settings_values
WHERE setting_key = p_setting_key
  AND scope_key = p_scope_key
LIMIT 1;

-- Stored Procedure: sp_core_account_setup_create
-- Engine: MySQL 5.7
-- Feature: 011-identifier-first-signin (task T011)
--
-- Purpose: create one person's profile, their credential and their rank assignment in one act, for the
--          self set-up path. The person chooses their own PIN, so the account is written with
--          `require_password_change = 0`: it is never on a temporary credential, never sees the
--          five-attempt limit and never passes through the new-PIN step (FR-009, FR-045).
--
-- Contract:
--   IN  p_username              VARCHAR(128)  the sign-in name; stored upper case
--   IN  p_first_name            VARCHAR(128)
--   IN  p_last_name             VARCHAR(128)
--   IN  p_employee_identifier   VARCHAR(128)  the employee number the plant system confirmed
--   IN  p_password_hash         VARCHAR(128)  the salted hash of the PIN the person chose
--   IN  p_password_salt         VARBINARY(32)
--
--   OUT exactly one row describing the account that was created:
--       user_id, username_normalized, display_name, employee_identifier, role_code
--
-- The rank is read HERE, inside the procedure, as the lowest rung in `auth_roles_catalog`
-- (`ORDER BY role_rank ASC, role_code ASC LIMIT 1`). No caller may pass a rank in: a caller that could
-- name its own rank could grant itself anything, and "roles come from the store only" is an invariant
-- (FR-010, FR-039).
--
-- The caller hashes the PIN. The PIN itself never reaches the store and never appears in a readable row.
--
-- A duplicate sign-in name is deliberately NOT translated: MySQL's own duplicate-key error (1062) passes
-- through, so the one source of "already taken" stays MySQL's answer.
--
-- No audit row is written. The audit trail exists for changes an administrator makes to somebody else;
-- this act has no actor, and attributing it to the person it creates would invent one. That is a
-- deliberate departure from sp_user_management_create, recorded in analysis.md A2.
--
-- One transaction: a failure anywhere leaves no profile, no credential and no rank.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_core_account_setup_create;

DELIMITER $$

CREATE PROCEDURE sp_core_account_setup_create(
    IN p_username VARCHAR(128),
    IN p_first_name VARCHAR(128),
    IN p_last_name VARCHAR(128),
    IN p_employee_identifier VARCHAR(128),
    IN p_password_hash VARCHAR(128),
    IN p_password_salt VARBINARY(32)
)
BEGIN
    DECLARE v_username VARCHAR(128);
    DECLARE v_first_name VARCHAR(128);
    DECLARE v_last_name VARCHAR(128);
    DECLARE v_employee_identifier VARCHAR(128);
    DECLARE v_display_name VARCHAR(256);
    DECLARE v_role_id BIGINT DEFAULT NULL;
    DECLARE v_role_code VARCHAR(64) DEFAULT '';
    DECLARE v_new_user_id BIGINT DEFAULT NULL;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    SET v_username = UPPER(TRIM(p_username));
    SET v_first_name = TRIM(p_first_name);
    SET v_last_name = TRIM(p_last_name);
    SET v_employee_identifier = NULLIF(TRIM(p_employee_identifier), '');
    SET v_display_name = CONCAT(v_first_name, ' ', v_last_name);

    IF v_username = '' OR v_first_name = '' OR v_last_name = '' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'mtm_setup_incomplete';
    END IF;

    START TRANSACTION;

    -- The lowest rung, chosen by the store's own ordering. There is no default rank name in this file.
    SELECT r.id, r.role_code
    INTO v_role_id, v_role_code
    FROM auth_roles_catalog r
    ORDER BY r.role_rank ASC, r.role_code ASC
    LIMIT 1;

    IF v_role_id IS NULL THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'mtm_role_catalog_empty';
    END IF;

    INSERT INTO core_users_profiles (
        public_id,
        username_normalized,
        first_name,
        last_name,
        password_hash,
        password_salt,
        require_password_change,
        temporary_credential_failed_attempts,
        display_name,
        employee_identifier,
        is_active,
        created_utc,
        updated_utc
    )
    VALUES (
        UUID(),
        v_username,
        v_first_name,
        v_last_name,
        p_password_hash,
        p_password_salt,
        0,
        0,
        v_display_name,
        v_employee_identifier,
        1,
        UTC_TIMESTAMP(),
        UTC_TIMESTAMP()
    );

    SET v_new_user_id = LAST_INSERT_ID();

    INSERT INTO auth_roles_assignments (
        public_id,
        user_id,
        role_id,
        assigned_utc,
        assigned_by_user_id
    )
    VALUES (
        UUID(),
        v_new_user_id,
        v_role_id,
        UTC_TIMESTAMP(),
        NULL
    );

    COMMIT;

    SELECT
        v_new_user_id AS user_id,
        v_username AS username_normalized,
        v_display_name AS display_name,
        COALESCE(v_employee_identifier, '') AS employee_identifier,
        v_role_code AS role_code;
END $$

DELIMITER ;

-- Stored Procedure: sp_core_computers_registry_delete
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T092)
--
-- Purpose: remove one registry row by primary key. Replaces the inline DELETE in
--          ComputerRegistryService.DeleteComputerAsync (FR-015).
--
-- Contract:
--   IN  p_id BIGINT
--   OUT no result set. The affected-row count reaches the caller from the client (MySqlConnector's non-query
--       return value), and the caller turns it into the boolean it returns: deleting an already-absent row is
--       a successful no-op that reports 0, which is what the inline statement did.
--
-- A hard delete is the documented policy for a primary entity in this schema, and no foreign key references
-- this table, so nothing is orphaned by removing a row.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_core_computers_registry_delete;

CREATE PROCEDURE sp_core_computers_registry_delete(
    IN p_id BIGINT
)
DELETE FROM core_computers_registry
WHERE id = p_id;

-- Stored Procedure: sp_core_computers_registry_display_name_get
-- Engine: MySQL 5.7
-- Feature: 010-startup-rebuild (task T075)
--
-- Purpose: answer which machine already holds a display name, so a save can ask for a different one instead of
--          colliding on the store's unique key, and a reset can refuse before it writes anything.
--
-- Contract:
--   IN  p_display_name  VARCHAR(128)   the name being claimed (column width from core_computers_registry)
--   OUT zero or one row: id, computer_name, display_name, is_registered
--
-- At most one row can be returned, and that is a fact about the schema rather than about this read:
-- `uq_core_computers_registry_display_name` makes the column unique, so the `LIMIT 1` is there to keep the answer
-- unambiguous rather than to break a tie.
--
-- The read is deliberately keyed on the name and not on the machine. A caller asking "is this name free" knows
-- the name it wants but may not yet have a row at all — a first save creates one — and comparing against the
-- machine it thinks it is would answer the wrong question: the interesting case is precisely the name belonging
-- to a *different* machine, which is what a machine-scoped comparison would miss.
--
-- `id` is returned so the caller can tell "the name is mine already" (rewriting the same name onto the same
-- machine, which is not a collision) from "the name is somebody else's" (a refusal).
--
-- This is a read and returns a result set. It owns no data, so its rollback drops nothing but the routine.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_core_computers_registry_display_name_get;

CREATE PROCEDURE sp_core_computers_registry_display_name_get(
    IN p_display_name VARCHAR(128)
)
SELECT
    id,
    computer_name,
    display_name,
    is_registered
FROM core_computers_registry
WHERE display_name = p_display_name
LIMIT 1;

-- Stored Procedure: sp_core_computers_registry_get_all
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T092)
--
-- Purpose: the whole registry, in display order. Replaces the inline SELECT in
--          ComputerRegistryService.GetAllComputersAsync (FR-015).
--
-- Contract:
--   OUT one row per registered machine: id, computer_name, display_name, location,
--       mac_address_normalized, is_registered — ordered by display_name then computer_name, exactly as the
--       statement this replaces ordered them, so the settings list keeps its current sequence.
--
-- No parameters: the caller filters nothing server-side.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_core_computers_registry_get_all;

CREATE PROCEDURE sp_core_computers_registry_get_all()
SELECT
    id,
    computer_name,
    display_name,
    location,
    mac_address_normalized,
    is_registered
FROM core_computers_registry
ORDER BY display_name ASC, computer_name ASC;

-- Stored Procedure: sp_core_computers_registry_lookup_by_name_get
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T092; found while routing WorkCenterCatalogService)
--
-- Purpose: resolve one registry row from a machine name *or* its normalized hostname, preferring the exact
--          name match. Replaces two identical inline SELECTs in `WorkCenterCatalogService` —
--          `SaveHotWorkCentersAsync`'s workstation resolve and `ResolveCurrentComputerNameAsync` (FR-015).
--
-- Why this is an extra artifact: task T092 listed a lookup by (name + MAC) and a lookup by MAC, but the shared
-- service has no MAC at hand when it resolves a workstation — it has only the name it was given or the local
-- machine name. Both of its statements therefore matched on either column, with an exact-match tie-break. That
-- shape had no procedure, so this pair was added rather than widening one of the two that exist (a name+MAC
-- procedure cannot answer a name-only question, and a MAC-only one cannot either).
--
-- Contract:
--   IN  p_name  VARCHAR(255)   a computer_name or a hostname_normalized value
--   OUT zero or one row: id, computer_name, hostname_normalized, display_name, location,
--       mac_address_normalized, is_registered
--
--   The row is chosen by `ORDER BY CASE WHEN computer_name = p_name THEN 0 ELSE 1 END ... LIMIT 1`, so a name
--   that matches one machine's computer_name and another's hostname resolves to the computer_name match. That
--   is exactly the ordering the two statements this replaces used; dropping it would make the result depend on
--   insertion order.
--
-- Parameter width is 255 because it must accept a `hostname_normalized` (varchar(255)), which is wider than
-- `computer_name` (varchar(128)).
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_core_computers_registry_lookup_by_name_get;

CREATE PROCEDURE sp_core_computers_registry_lookup_by_name_get(
    IN p_name VARCHAR(255)
)
SELECT
    id,
    computer_name,
    hostname_normalized,
    display_name,
    location,
    mac_address_normalized,
    is_registered
FROM core_computers_registry
WHERE computer_name = p_name
   OR hostname_normalized = p_name
ORDER BY CASE WHEN computer_name = p_name THEN 0 ELSE 1 END
LIMIT 1;

-- Stored Procedure: sp_core_computers_registry_registered_get
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T092; found while routing WorkCenterCatalogService)
--
-- Purpose: the registered machines, in display order — the computer picker's source. Replaces the inline
--          SELECT in `WorkCenterCatalogService.GetAvailableComputersAsync` (FR-015).
--
-- Why this is an extra artifact, and why it is not `sp_core_computers_registry_get_all`: the two reads differ
-- by exactly one predicate. `get_all` returns every row (it serves the registry editor, which must be able to
-- show a machine an operator has retired); this one returns only `is_registered = 1` (it serves a picker, which
-- must not offer a retired machine). Routing the picker to `get_all` would have quietly added unregistered
-- machines to it the first time an operator retired one, so the filter is kept in the database as its own
-- procedure instead of being dropped or duplicated into C#.
--
-- Contract:
--   OUT one row per registered machine: computer_name, display_name — ordered by display_name then
--       computer_name, the same order the statement this replaces used.
--
-- No parameters: "registered" is the procedure's whole job.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_core_computers_registry_registered_get;

CREATE PROCEDURE sp_core_computers_registry_registered_get()
SELECT
    computer_name,
    display_name
FROM core_computers_registry
WHERE is_registered = 1
ORDER BY display_name ASC, computer_name ASC;

-- Stored Procedure: sp_core_computers_registry_update
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T092)
--
-- Purpose: edit one registry row by primary key, including its registration flag. Replaces the inline UPDATE in
--          ComputerRegistryService.UpdateComputerAsync (FR-015).
--
-- Contract:
--   IN  p_id                       BIGINT
--   IN  p_computer_name            VARCHAR(128)
--   IN  p_hostname_normalized      VARCHAR(255)
--   IN  p_mac_address_normalized   VARCHAR(64)
--   IN  p_display_name             VARCHAR(128)
--   IN  p_location                 VARCHAR(255)   NULL when the caller has no location
--   IN  p_is_registered            TINYINT(1)     0 or 1 — an operator may retire a machine without deleting it
--
-- This is the one path where the MAC *is* rewritten (an operator correcting a mistyped address), which is why
-- it is keyed on `id` rather than on the MAC the way update-by-mac is. `public_id` and `created_utc` stay put.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_core_computers_registry_update;

CREATE PROCEDURE sp_core_computers_registry_update(
    IN p_id BIGINT,
    IN p_computer_name VARCHAR(128),
    IN p_hostname_normalized VARCHAR(255),
    IN p_mac_address_normalized VARCHAR(64),
    IN p_display_name VARCHAR(128),
    IN p_location VARCHAR(255),
    IN p_is_registered TINYINT
)
UPDATE core_computers_registry
SET computer_name = p_computer_name,
    hostname_normalized = p_hostname_normalized,
    mac_address_normalized = p_mac_address_normalized,
    display_name = p_display_name,
    location = p_location,
    is_registered = p_is_registered,
    updated_utc = UTC_TIMESTAMP()
WHERE id = p_id;

-- Stored Procedure: sp_core_computers_registry_upsert
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T092)
--
-- Purpose: register a computer, or refresh the row it already has. Replaces the inline
--          INSERT ... ON DUPLICATE KEY UPDATE in ComputerRegistryService.UpsertComputerAsync (FR-015).
--
-- Contract:
--   IN  p_computer_name            VARCHAR(128)
--   IN  p_hostname_normalized      VARCHAR(255)
--   IN  p_mac_address_normalized   VARCHAR(64)
--   IN  p_display_name             VARCHAR(128)
--   IN  p_location                 VARCHAR(255)   NULL when the caller has no location
--
-- Semantics preserved from the statement this replaces:
--   * `public_id` is generated on insert and never rewritten on update (UUID() is only in the VALUES list).
--   * `created_utc` is set on insert and left alone on update.
--   * The duplicate key is whichever unique key collides (display_name is UNIQUE, and the
--     (computer_name, mac_address_normalized) pair is indexed): the update arms are the same ones the inline
--     statement carried — computer_name, display_name, location, is_registered = 1, updated_utc.
--   * `is_registered` is always set back to 1: seeing the machine at logon is what registration means.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_core_computers_registry_upsert;

CREATE PROCEDURE sp_core_computers_registry_upsert(
    IN p_computer_name VARCHAR(128),
    IN p_hostname_normalized VARCHAR(255),
    IN p_mac_address_normalized VARCHAR(64),
    IN p_display_name VARCHAR(128),
    IN p_location VARCHAR(255)
)
INSERT INTO core_computers_registry (
    public_id,
    computer_name,
    hostname_normalized,
    mac_address_normalized,
    display_name,
    location,
    is_registered,
    created_utc,
    updated_utc
)
VALUES (
    UUID(),
    p_computer_name,
    p_hostname_normalized,
    p_mac_address_normalized,
    p_display_name,
    p_location,
    1,
    UTC_TIMESTAMP(),
    UTC_TIMESTAMP()
)
ON DUPLICATE KEY UPDATE
    computer_name = VALUES(computer_name),
    display_name = VALUES(display_name),
    location = VALUES(location),
    is_registered = 1,
    updated_utc = UTC_TIMESTAMP();

-- Stored Procedure: sp_core_employee_by_identifier_get
-- Engine: MySQL 5.7
-- Feature: 004-unified-card-item-picker (task T143)
--
-- Purpose: resolve ONE account by the employee identifier the signed-in session carries, so a request can be
--          attributed to the person who actually raised it (FR-046). It replaces a hard-coded identity in the
--          New Request wizard's Work Center step, which named `6229` "John Koll" for every signed-in person and
--          therefore attributed every request in the store to one man.
--
-- Contract:
--   IN  p_employee_identifier  VARCHAR(128)  the identifier the caller holds
--
--   OUT zero or one row: employee_identifier, display_name, is_active, username_normalized
--
-- `username_normalized` was added by feature 011 so an employee number resolves to the account's own sign-in
-- name; the three original columns keep their names and order (see the artifact's create.sql).
--
-- The comparison is on the STORED IDENTIFIER, never on a name: a name is not the key an account is found by, and
-- two people may hold similar names. An identifier no account carries returns no row at all, which is what lets
-- the caller refuse it instead of inventing a name for it.
--
-- Identifiers are not unique by themselves — `johnk` and `jkoll` deliberately share `6229`, both being John Koll
-- — so the read is ordered to answer with the active account first when more than one carries the identifier.
--
-- The row is returned even when the account is inactive, so the caller can say "that employee is not active"
-- rather than the weaker "no such employee".
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_core_employee_by_identifier_get;

CREATE PROCEDURE sp_core_employee_by_identifier_get(
    IN p_employee_identifier VARCHAR(128)
)
SELECT u.employee_identifier,
       COALESCE(u.display_name, '') AS display_name,
       u.is_active,
       COALESCE(u.username_normalized, '') AS username_normalized
FROM core_users_profiles u
WHERE u.employee_identifier IS NOT NULL
  AND u.employee_identifier = p_employee_identifier
ORDER BY u.is_active DESC, u.id ASC
LIMIT 1;

-- Stored Procedure: sp_machine_configuration_reset
-- Engine: MySQL 5.7
-- Feature: 010-startup-rebuild (task T075)
--
-- Purpose: restore this machine's configuration to its defaults, and only the parts it is told are broken
--          (FR-018, FR-019; contracts/machine-configuration-contract.md section 4).
--
-- Contract:
--   IN  p_computer_id             BIGINT        the machine, from `core_computers_registry.id`
--   IN  p_actor_user_id           BIGINT        the person driving the reset; NULL when there is none
--   IN  p_default_display_name    VARCHAR(128)  the name a reset display name is restored to
--   IN  p_reset_display_name      TINYINT       1 to restore the display name, 0 to leave it
--   IN  p_reset_location       TINYINT       1 to clear the location, 0 to leave it
--   IN  p_reset_picture_sources   TINYINT       1 to withdraw this machine's picture sources, 0 to leave them
--   IN  p_reset_scoped_preferences TINYINT      1 to remove this machine's scoped preference rows, 0 to leave them
--   OUT the affected-row count, through the non-query seam. A reset that matched nothing is a successful no-op,
--       exactly like the other writes in this repository.
--
-- One procedure rather than three, and why
-- ----------------------------------------
-- A reset spans three tables — `core_computers_registry` for the identity half, `config_images_locations` for the
-- picture sources, and `config_settings_values` for the machine's scoped preferences — and a reset that stopped
-- half way would leave a machine in a state none of the three can express on its own: a name with no folders, or
-- folders with no name, which the readiness check would have to call "removed" when nobody removed anything. So
-- the three writes are one transaction behind one call, and this procedure is the single writer of a machine's
-- configuration reset. Its name is descriptive rather than table-prefixed for that reason: there is no one table
-- it belongs to. (The repository's procedure names are lower snake_case and within the 64-character limit; no
-- banned term appears in this one.)
--
-- What it may never touch, enforced by the WHERE clauses and not by convention
-- -------------------------------------------------------------------------
-- Every statement below is filtered to `p_computer_id`:
--   * `core_computers_registry` by `id`, so no other machine's name or location can be reached;
--   * `config_images_locations` by `computer_id` (and `scope = 'computer'`, so a future scope carrying a machine
--     id cannot be caught), so no other machine's folders are withdrawn;
--   * `config_settings_values` by `computer_id`, so no other machine's preference — and no person-scoped or
--     role-scoped row, which carry a NULL `computer_id` — is removed.
-- Nothing here reads or writes a person, a role, a permission, a session or a log entry. In particular it does
-- not delete the registry row itself: that row is also referenced by `user_active_sessions` through a foreign
-- key that would refuse the delete, and clearing a session is
-- explicitly outside what a reset may do (section 4, "must never touch … any session").
--
-- Why the display name is restored rather than emptied
-- ---------------------------------------------------
-- `core_computers_registry.display_name` is NOT NULL and carries `uq_core_computers_registry_display_name`, so it
-- cannot be emptied: a second machine restored the same way would collide on that key and the reset would fail.
-- The default this procedure restores is therefore the machine's own name, which is what it is known by before
-- anybody gives it a friendlier one and what machine setup pre-fills. The caller checks the default is free
-- before calling here (sp_core_computers_registry_display_name_get), so a taken default is a clean refusal in the
-- application rather than a duplicate-key error raised out of a write.
--
-- Why picture sources are withdrawn rather than deleted
-- ----------------------------------------------------
-- `is_active = 0` is this table's own word for a withdrawn override, and it is what keeps the three rows from
-- being re-inserted as duplicates: `uq_config_images_locations_scope_item` spans (scope, item id) regardless of
-- `is_active`, so a machine that is set up again has its three rows replaced in place and reactivated by
-- sp_config_images_locations_computer_sources_set. The withdrawn rows are also what make the readiness check
-- answer "configuration removed" rather than "never configured" for this machine (FR-009), which is the honest
-- report of what a reset just did.
--
-- Why the scoped-preference delete is safe
-- ----------------------------------------
-- `config_settings_history.config_setting_id` references `config_settings_values.id`, and the foreign key has no
-- ON DELETE rule, so a value row named by a history row cannot be removed. The only writer of that history table
-- is sp_config_permissions_user_set, and it writes `scope_type = 'user'` rows with a NULL `computer_id`. A row
-- scoped to a machine therefore cannot be named by a history row, and this delete cannot silently destroy an
-- audit record. If that ever changed, the foreign key would refuse the delete loudly here rather than the record
-- being lost — which is the safe direction for that to fail in.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_machine_configuration_reset;

-- DELIMITER because this body is compound; see the note in
-- sp_auth_temporary_credential_attempt_record/create.sql.
DELIMITER $$

CREATE PROCEDURE sp_machine_configuration_reset(
    IN p_computer_id BIGINT,
    IN p_actor_user_id BIGINT,
    IN p_default_display_name VARCHAR(128),
    IN p_reset_display_name TINYINT,
    IN p_reset_location TINYINT,
    IN p_reset_picture_sources TINYINT,
    IN p_reset_scoped_preferences TINYINT
)
BEGIN
    DECLARE v_now_utc DATETIME;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    SET v_now_utc = fn_server_utc_now();

    START TRANSACTION;

    IF p_reset_picture_sources = 1 THEN
        UPDATE config_images_locations
        SET is_active = 0,
            updated_by_user_id = p_actor_user_id,
            updated_utc = v_now_utc
        WHERE scope = 'computer'
          AND computer_id = p_computer_id
          AND is_active = 1;
    END IF;

    IF p_reset_display_name = 1 OR p_reset_location = 1 THEN
        UPDATE core_computers_registry
        SET display_name = CASE
                WHEN p_reset_display_name = 1 THEN p_default_display_name
                ELSE display_name
            END,
            location = CASE
                WHEN p_reset_location = 1 THEN NULL
                ELSE location
            END,
            updated_utc = v_now_utc
        WHERE id = p_computer_id;
    END IF;

    IF p_reset_scoped_preferences = 1 THEN
        DELETE FROM config_settings_values
        WHERE computer_id = p_computer_id;
    END IF;

    COMMIT;
END$$

DELIMITER ;

-- Stored Procedure: sp_ops_startup_logs_filter
-- Engine: MySQL 5.7
-- Feature: 010-startup-rebuild (task T049)
--
-- Purpose: the developer panel's reader. One page of entries, newest first, narrowed by whichever filters the
--          reader set.
--
-- Contract:
--   IN  p_level             VARCHAR(16)   NULL for any severity
--   IN  p_host_id           VARCHAR(128)  NULL for any machine
--   IN  p_actor_id          VARCHAR(128)  NULL for any person
--   IN  p_module            VARCHAR(128)  NULL for any module
--   IN  p_error_type        VARCHAR(128)  NULL for any fault type
--   IN  p_error_fingerprint CHAR(64)      NULL for any fingerprint
--   IN  p_from_utc          DATETIME      NULL for the start of the default window
--   IN  p_to_utc            DATETIME      NULL for now
--   IN  p_page_size         INT           NULL or not positive for the default page
--   IN  p_offset            INT           NULL or negative for the first page
--   OUT one row per entry, newest first: id, public_id, correlation_id, created_utc, level, event_action,
--       outcome, actor_kind, actor_id, host_id, mac_address, module, error_type, message, exception_detail,
--       error_fingerprint, previous_hash, entry_hash, payload_json
--
-- Both bounds are always in force. A reader that supplies neither window bound is not asking for "everything" —
-- an unbounded read of a store that only grows is the freeze this procedure exists to prevent — it is asking
-- for the default window, which is the last 30 days ending now. A page size is likewise clamped: at most 1000
-- rows, because the panel draws a table and not a report.
--
-- Filters are equality on the six panel controls and nothing else, which is why each of the six has an index
-- leading with its own column (task T047). No filter is guessed from the others: a filter the reader did not set
-- is `NULL`, and NULL means "any", distinctly from a value that happens to be the empty string.
--
-- The chain link is returned with each row. The panel shows it and a support reader can verify it, which is the
-- only way the chain is ever checked — nothing enforces it at write time beyond this procedure's own discipline.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_ops_startup_logs_filter;

DELIMITER $$

CREATE PROCEDURE sp_ops_startup_logs_filter(
    IN p_level VARCHAR(16),
    IN p_host_id VARCHAR(128),
    IN p_actor_id VARCHAR(128),
    IN p_module VARCHAR(128),
    IN p_error_type VARCHAR(128),
    IN p_error_fingerprint CHAR(64),
    IN p_from_utc DATETIME,
    IN p_to_utc DATETIME,
    IN p_page_size INT,
    IN p_offset INT
)
BEGIN
    DECLARE v_page_size INT DEFAULT 200;
    DECLARE v_offset INT DEFAULT 0;
    DECLARE v_to_utc DATETIME;
    DECLARE v_from_utc DATETIME;

    SET v_page_size = CASE
        WHEN p_page_size IS NULL OR p_page_size <= 0 THEN 200
        WHEN p_page_size > 1000 THEN 1000
        ELSE p_page_size
    END;

    SET v_offset = CASE
        WHEN p_offset IS NULL OR p_offset < 0 THEN 0
        ELSE p_offset
    END;

    SET v_to_utc = COALESCE(p_to_utc, fn_server_utc_now());
    SET v_from_utc = COALESCE(p_from_utc, DATE_SUB(v_to_utc, INTERVAL 30 DAY));

    SELECT
        l.id,
        l.public_id,
        l.correlation_id,
        l.created_utc,
        l.level,
        l.event_action,
        l.outcome,
        l.actor_kind,
        l.actor_id,
        l.host_id,
        l.mac_address,
        l.module,
        l.error_type,
        l.message,
        l.exception_detail,
        l.error_fingerprint,
        l.previous_hash,
        l.entry_hash,
        l.payload_json
    FROM
        ops_startup_logs l
    WHERE
        l.created_utc >= v_from_utc
        AND l.created_utc <= v_to_utc
        AND (p_level IS NULL OR l.level = LOWER(TRIM(p_level)))
        AND (p_host_id IS NULL OR l.host_id = TRIM(p_host_id))
        AND (p_actor_id IS NULL OR l.actor_id = TRIM(p_actor_id))
        AND (p_module IS NULL OR l.module = TRIM(p_module))
        AND (p_error_type IS NULL OR l.error_type = TRIM(p_error_type))
        AND (p_error_fingerprint IS NULL OR l.error_fingerprint = LOWER(TRIM(p_error_fingerprint)))
    ORDER BY
        l.created_utc DESC,
        l.id DESC
    LIMIT v_page_size OFFSET v_offset;
END$$

DELIMITER ;

-- Stored Procedure: sp_ops_startup_logs_fingerprint_groups_get
-- Engine: MySQL 5.7
-- Feature: 010-startup-rebuild (task T049)
--
-- Purpose: the panel's grouped view. One row per distinct fault, most frequent first, so a reader sees which
--          fault is actually happening rather than a page of its occurrences.
--
-- Contract:
--   IN  p_level       VARCHAR(16)   NULL for any severity
--   IN  p_host_id     VARCHAR(128)  NULL for any machine
--   IN  p_actor_id    VARCHAR(128)  NULL for any person
--   IN  p_module      VARCHAR(128)  NULL for any module
--   IN  p_error_type  VARCHAR(128)  NULL for any fault type
--   IN  p_from_utc    DATETIME      NULL for the start of the default window
--   IN  p_to_utc      DATETIME      NULL for now
--   IN  p_max_groups  INT           NULL or not positive for the default group limit
--   OUT one row per distinct fingerprint: error_fingerprint, occurrences, first_seen_utc, last_seen_utc,
--       error_type, module, sample_message
--
-- Grouping is by `error_fingerprint` alone, and that is the whole point of the column: the same fault raised on
-- two machines, in two runs, with two different part numbers in its message, hashes the same (FR-033, SC-014),
-- so this view counts one fault and not two. An entry with no fingerprint is an entry with no exception, so it
-- is excluded rather than gathered into a NULL group — a group labelled "no fault" would sit at the top of the
-- list on any busy store and say nothing.
--
-- `error_type`, `module` and the sample message are values from the group rather than keys. They are read with
-- ANY_VALUE because a group is defined by its fingerprint and any member is as representative as another; the
-- window and the filters are the same ones the flat reader takes, so a reader can move between the two views
-- without the numbers changing under them.
--
-- The group limit is clamped like the page size is in the flat reader, for the same reason: the panel draws a
-- list, and a grouped read of a long-running store is still a read of a long-running store.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_ops_startup_logs_fingerprint_groups_get;

DELIMITER $$

CREATE PROCEDURE sp_ops_startup_logs_fingerprint_groups_get(
    IN p_level VARCHAR(16),
    IN p_host_id VARCHAR(128),
    IN p_actor_id VARCHAR(128),
    IN p_module VARCHAR(128),
    IN p_error_type VARCHAR(128),
    IN p_from_utc DATETIME,
    IN p_to_utc DATETIME,
    IN p_max_groups INT
)
BEGIN
    DECLARE v_max_groups INT DEFAULT 100;
    DECLARE v_to_utc DATETIME;
    DECLARE v_from_utc DATETIME;

    SET v_max_groups = CASE
        WHEN p_max_groups IS NULL OR p_max_groups <= 0 THEN 100
        WHEN p_max_groups > 500 THEN 500
        ELSE p_max_groups
    END;

    SET v_to_utc = COALESCE(p_to_utc, fn_server_utc_now());
    SET v_from_utc = COALESCE(p_from_utc, DATE_SUB(v_to_utc, INTERVAL 30 DAY));

    SELECT
        l.error_fingerprint,
        COUNT(*) AS occurrences,
        MIN(l.created_utc) AS first_seen_utc,
        MAX(l.created_utc) AS last_seen_utc,
        ANY_VALUE(l.error_type) AS error_type,
        ANY_VALUE(l.module) AS module,
        ANY_VALUE(l.message) AS sample_message
    FROM
        ops_startup_logs l
    WHERE
        l.error_fingerprint IS NOT NULL
        AND l.created_utc >= v_from_utc
        AND l.created_utc <= v_to_utc
        AND (p_level IS NULL OR l.level = LOWER(TRIM(p_level)))
        AND (p_host_id IS NULL OR l.host_id = TRIM(p_host_id))
        AND (p_actor_id IS NULL OR l.actor_id = TRIM(p_actor_id))
        AND (p_module IS NULL OR l.module = TRIM(p_module))
        AND (p_error_type IS NULL OR l.error_type = TRIM(p_error_type))
    GROUP BY
        l.error_fingerprint
    ORDER BY
        occurrences DESC,
        last_seen_utc DESC
    LIMIT v_max_groups;
END$$

DELIMITER ;

-- Stored Procedure: sp_ops_startup_logs_insert
-- Engine: MySQL 5.7
-- Feature: 010-startup-rebuild (task T048, plan D26)
--
-- Purpose: the single writer for the log store. Every entry, from every caller, arrives here.
--
-- Contract:
--   IN  p_public_id          CHAR(36)
--   IN  p_correlation_id     CHAR(36)
--   IN  p_level              VARCHAR(16)   Debug, Info, Warning, Error or Critical
--   IN  p_event_action       VARCHAR(128)  the operation under way; NOT NULL in the table, so the caller names one
--   IN  p_outcome            VARCHAR(32)   Success, Failure, Blocked or Retried
--   IN  p_actor_kind         VARCHAR(32)   NULL when nobody was acting
--   IN  p_actor_id           VARCHAR(128)  NULL when nobody was acting
--   IN  p_host_id            VARCHAR(128)  NULL when the machine could not be named
--   IN  p_mac_address        VARCHAR(64)
--   IN  p_module             VARCHAR(128)
--   IN  p_error_type         VARCHAR(128)
--   IN  p_message            TEXT
--   IN  p_exception_detail   MEDIUMTEXT   the serialized exception chain; NULL when there was no exception
--   IN  p_error_fingerprint  CHAR(64)     NULL for an entry raised without an exception
--   IN  p_payload_json       TEXT
--   OUT the affected-row count, through the non-query seam. This is a write and returns no result set.
--
-- The chain is written here and nowhere else. The application never computes a hash and never supplies one
-- (contracts/logging-contract.md section 3), so there is exactly one implementation of the link and it cannot
-- disagree with itself.
--
-- ============================================================
-- How the chain survives concurrent writers
-- ============================================================
-- Two things have to hold at once: the entry hash has to be computed over the previous entry's hash, and two
-- writers must never read the same "previous" and both insert against it. The body does both:
--
--   1. It takes a named lock before it reads anything, so a second writer waits rather than reading a
--      predecessor that is about to change. A row lock cannot do this job on its own: on an empty table there
--      is no row to lock, and two writers each reading "no predecessor" would each write genesis and fork the
--      chain from the first entry onwards.
--   2. It does the read, the hash and the insert inside one transaction, so the row it linked to cannot change
--      under it, and the entry and its link commit together or not at all.
--
-- The lock is a mutex, not a correctness crutch: it exists because the read and the write must be one act. A
-- writer that cannot take it within the timeout is refused with `mtm_log_chain_busy` rather than being allowed
-- to guess a predecessor — the seam absorbs that refusal and drops the entry (FR-037), so a store under
-- contention loses an entry instead of corrupting the chain.
--
-- The hash covers the entry's own fields and the link to its predecessor, joined with a unit separator so that
-- two different field layouts cannot produce the same input. A NULL predecessor is the first entry's link and is
-- hashed as an empty string, which is why a stored NULL and an empty predecessor hash identically — the row is
-- still self-describing, and the first entry is the only one that can have no predecessor.
--
-- `created_utc` is read from the store clock once and used both in the hash and in the row, so the hash a
-- reader recomputes from the row always matches the one stored.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_ops_startup_logs_insert;

-- DELIMITER because this body is compound; see the note in
-- sp_auth_temporary_credential_attempt_record/create.sql.
DELIMITER $$

CREATE PROCEDURE sp_ops_startup_logs_insert(
    IN p_public_id CHAR(36),
    IN p_correlation_id CHAR(36),
    IN p_level VARCHAR(16),
    IN p_event_action VARCHAR(128),
    IN p_outcome VARCHAR(32),
    IN p_actor_kind VARCHAR(32),
    IN p_actor_id VARCHAR(128),
    IN p_host_id VARCHAR(128),
    IN p_mac_address VARCHAR(64),
    IN p_module VARCHAR(128),
    IN p_error_type VARCHAR(128),
    IN p_message TEXT,
    IN p_exception_detail MEDIUMTEXT,
    IN p_error_fingerprint CHAR(64),
    IN p_payload_json MEDIUMTEXT
)
BEGIN
    DECLARE v_previous_hash CHAR(64) DEFAULT NULL;
    DECLARE v_entry_hash CHAR(64) DEFAULT NULL;
    DECLARE v_created_utc DATETIME;
    DECLARE v_lock_acquired TINYINT DEFAULT 0;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        IF v_lock_acquired = 1 THEN
            DO RELEASE_LOCK('mtm_waitlist.ops_startup_logs.chain');
        END IF;
        RESIGNAL;
    END;

    SET v_lock_acquired = GET_LOCK('mtm_waitlist.ops_startup_logs.chain', 10);

    IF v_lock_acquired <> 1 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'mtm_log_chain_busy';
    END IF;

    START TRANSACTION;

    SET v_created_utc = fn_server_utc_now();

    SELECT
        l.entry_hash
    INTO v_previous_hash
    FROM
        ops_startup_logs l
    ORDER BY
        l.id DESC
    LIMIT 1;

    SET v_entry_hash = SHA2(
        CONCAT_WS(
            CHAR(31),
            COALESCE(v_previous_hash, ''),
            TRIM(p_public_id),
            LOWER(TRIM(p_correlation_id)),
            v_created_utc,
            LOWER(TRIM(p_level)),
            TRIM(p_event_action),
            TRIM(p_outcome),
            COALESCE(TRIM(p_actor_kind), ''),
            COALESCE(TRIM(p_actor_id), ''),
            COALESCE(TRIM(p_host_id), ''),
            COALESCE(LOWER(TRIM(p_mac_address)), ''),
            COALESCE(TRIM(p_module), ''),
            COALESCE(TRIM(p_error_type), ''),
            TRIM(p_message),
            COALESCE(p_exception_detail, ''),
            COALESCE(LOWER(TRIM(p_error_fingerprint)), ''),
            COALESCE(p_payload_json, '')
        ),
        256
    );

    INSERT INTO ops_startup_logs (
        public_id,
        correlation_id,
        created_utc,
        level,
        event_action,
        outcome,
        actor_kind,
        actor_id,
        host_id,
        mac_address,
        module,
        error_type,
        exception_detail,
        error_fingerprint,
        message,
        payload_json,
        previous_hash,
        entry_hash
    )
    VALUES (
        TRIM(p_public_id),
        LOWER(TRIM(p_correlation_id)),
        v_created_utc,
        LOWER(TRIM(p_level)),
        TRIM(p_event_action),
        TRIM(p_outcome),
        NULLIF(TRIM(p_actor_kind), ''),
        NULLIF(TRIM(p_actor_id), ''),
        NULLIF(TRIM(p_host_id), ''),
        NULLIF(LOWER(TRIM(p_mac_address)), ''),
        NULLIF(TRIM(p_module), ''),
        NULLIF(TRIM(p_error_type), ''),
        NULLIF(p_exception_detail, ''),
        NULLIF(LOWER(TRIM(p_error_fingerprint)), ''),
        TRIM(p_message),
        NULLIF(p_payload_json, ''),
        v_previous_hash,
        v_entry_hash
    );

    COMMIT;

    IF v_lock_acquired = 1 THEN
        DO RELEASE_LOCK('mtm_waitlist.ops_startup_logs.chain');
    END IF;
END$$

DELIMITER ;

-- Stored Procedure: sp_ops_startup_logs_purge
-- Engine: MySQL 5.7
-- Feature: 010-startup-rebuild (task T049, SC-014)
--
-- Purpose: keep the log store to its retention, bounded by age and by size, removing the oldest entries first.
--
-- Contract:
--   IN  p_max_age_days  INT  NULL for no age bound; otherwise entries older than this many days go
--   IN  p_max_rows      INT  NULL for no size bound; otherwise only the newest this many entries stay
--   OUT the affected-row count, through the non-query seam — every entry this call removed, both bounds
--       together, because a caller that has to add two numbers to know what happened will not.
--
-- Two bounds, one statement. They are combined with OR into a single DELETE on purpose: MySQL reports the
-- affected-row count of the last statement the procedure executed, so a body that deleted by age, then by size,
-- and then returned would report only the second count — and a body ending in COMMIT reports zero, which is why
-- nothing here is wrapped in a transaction. One statement is also the honest description of the rule: an entry
-- goes if it is too old, or if it is beyond the size bound counting back from the newest.
--
-- "Oldest first" is a property of the bounds rather than an ORDER BY, and it holds for both:
--   * the age bound removes a prefix of the store, because `created_utc` moves forward with `id`;
--   * the size bound keeps the newest `p_max_rows` by `id` and removes everything below them.
-- So the store is trimmed from its far end in both cases, and the entries that survive are always the most
-- recent ones.
--
-- A bound of NULL means "no bound on this axis", and a size of 0 means "keep nothing". Both are deliberate and
-- different: a caller that omits the size has not asked for the store to be emptied.
--
-- The size bound is expressed as a derived table rather than a direct subquery on the same table, because
-- MySQL refuses a DELETE whose WHERE reads the table being deleted from. The derived table is materialised
-- first, so the set of rows to keep is decided before any row is removed and the delete cannot chase its own
-- tail.
--
-- Retention is bounded by age and by size rather than by a setting read here: the caller supplies the numbers,
-- so the same procedure serves the shipped default and an operator who has changed the setting (ruleset,
-- "Retention windows are dynamic settings values").
--
-- Removing the oldest entries truncates the hash chain at its start; it does not break any surviving link. A
-- reader verifying the chain from the oldest surviving entry onwards still finds every link intact, which is
-- the most a retention policy can preserve.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_ops_startup_logs_purge;

DELIMITER $$

CREATE PROCEDURE sp_ops_startup_logs_purge(
    IN p_max_age_days INT,
    IN p_max_rows INT
)
BEGIN
    DECLARE v_has_age_bound TINYINT DEFAULT 0;
    DECLARE v_has_size_bound TINYINT DEFAULT 0;
    DECLARE v_cutoff_utc DATETIME DEFAULT NULL;
    DECLARE v_keep_rows INT DEFAULT 0;

    IF p_max_age_days IS NOT NULL AND p_max_age_days > 0 THEN
        SET v_has_age_bound = 1;
        SET v_cutoff_utc = DATE_SUB(fn_server_utc_now(), INTERVAL p_max_age_days DAY);
    END IF;

    IF p_max_rows IS NOT NULL AND p_max_rows >= 0 THEN
        SET v_has_size_bound = 1;
        SET v_keep_rows = p_max_rows;
    END IF;

    DELETE FROM ops_startup_logs
    WHERE
        (v_has_age_bound = 1 AND created_utc < v_cutoff_utc)
        OR (
            v_has_size_bound = 1
            AND id NOT IN (
                SELECT keep_rows.id
                FROM (
                    SELECT l.id
                    FROM ops_startup_logs l
                    ORDER BY l.id DESC
                    LIMIT v_keep_rows
                ) AS keep_rows
            )
        );
END$$

DELIMITER ;

-- Stored Procedure: sp_setup_active_job_dunnage_assignments_get
-- Engine: MySQL 5.7
-- Purpose: Get saved dunnage assignments JSON for an exact part/sequence pair from custom setup data.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_setup_active_job_dunnage_assignments_get;

CREATE PROCEDURE sp_setup_active_job_dunnage_assignments_get(
    IN p_work_order VARCHAR(32),
    IN p_part_number VARCHAR(64),
    IN p_sequence_number VARCHAR(32)
)
SELECT selected_dunnage_parts_json
FROM setup_part_sequence_custom_data
WHERE part_number = TRIM(p_part_number)
  AND sequence_number = TRIM(p_sequence_number)
ORDER BY updated_utc DESC
LIMIT 1;

-- Stored Procedure: sp_setup_active_jobs_latest_by_work_center_get
-- Engine: MySQL 5.7
-- Purpose: Retrieve latest active setup row per work center.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_setup_active_jobs_latest_by_work_center_get;

CREATE PROCEDURE sp_setup_active_jobs_latest_by_work_center_get()
SELECT aj.work_center, aj.work_order, aj.part_number, aj.sequence_number,
       aj.subordinate_parts_json,
       aj.selected_dunnage_parts_json
FROM setup_active_jobs aj
INNER JOIN (
    SELECT work_center, MAX(id) AS max_id
    FROM setup_active_jobs
    WHERE is_active = 1
    GROUP BY work_center
) latest ON latest.max_id = aj.id;

-- Stored Procedure: sp_setup_job_history_insert_for_pair
-- Engine: MySQL 5.7
-- Purpose: Insert a history snapshot for an exact work order/part/sequence pair from setup_active_jobs.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_setup_job_history_insert_for_pair;

CREATE PROCEDURE sp_setup_job_history_insert_for_pair(
    IN p_event_action VARCHAR(32),
    IN p_changed_by_user_id BIGINT,
    IN p_work_order VARCHAR(32),
    IN p_part_number VARCHAR(64),
    IN p_sequence_number VARCHAR(32)
)
INSERT INTO setup_job_history (
    public_id,
    active_job_id,
    event_action,
    work_order,
    part_number,
    sequence_number,
    work_center,
    selected_dunnage_type_id,
    selected_dunnage_part_id,
    subordinate_parts_json,
    selected_dunnage_parts_json,
    changed_by_user_id,
    changed_utc
)
SELECT
    UUID(),
    aj.id,
    TRIM(p_event_action),
    aj.work_order,
    aj.part_number,
    aj.sequence_number,
    aj.work_center,
    aj.selected_dunnage_type_id,
    aj.selected_dunnage_part_id,
    aj.subordinate_parts_json,
    aj.selected_dunnage_parts_json,
    p_changed_by_user_id,
    UTC_TIMESTAMP()
FROM setup_active_jobs aj
WHERE aj.work_order = TRIM(p_work_order)
  AND aj.part_number = TRIM(p_part_number)
  AND aj.sequence_number = TRIM(p_sequence_number)
ORDER BY aj.updated_utc DESC
LIMIT 1;

-- Stored Procedure: sp_setup_job_history_scrap_type_get
-- Engine: MySQL 5.7
-- Purpose: Get saved scrap type for an exact part/sequence pair from custom setup data.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_setup_job_history_scrap_type_get;

CREATE PROCEDURE sp_setup_job_history_scrap_type_get(
    IN p_work_order VARCHAR(32),
    IN p_part_number VARCHAR(64),
    IN p_sequence_number VARCHAR(32)
)
SELECT selected_scrap_type
FROM setup_part_sequence_custom_data
WHERE part_number = TRIM(p_part_number)
  AND sequence_number = TRIM(p_sequence_number)
ORDER BY updated_utc DESC
LIMIT 1;

-- Stored Procedure: sp_setup_job_history_by_work_center_get
-- Engine: MySQL 5.7
-- Purpose: Get the most recent setup history events recorded for one work center, newest first.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_setup_job_history_by_work_center_get;

CREATE PROCEDURE sp_setup_job_history_by_work_center_get(
    IN p_work_center VARCHAR(64)
)
SELECT
    h.event_action,
    h.work_order,
    h.part_number,
    h.sequence_number,
    h.work_center,
    h.changed_utc
FROM setup_job_history h
WHERE h.work_center = TRIM(p_work_center)
ORDER BY h.changed_utc DESC, h.id DESC
LIMIT 200;

-- Stored Procedure: sp_setup_part_sequence_custom_data_upsert
-- Engine: MySQL 5.7
-- Purpose: Upsert custom setup data for an exact part/sequence pair.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_setup_part_sequence_custom_data_upsert;

CREATE PROCEDURE sp_setup_part_sequence_custom_data_upsert(
    IN p_part_number VARCHAR(64),
    IN p_sequence_number VARCHAR(32),
    IN p_selected_scrap_type VARCHAR(128),
    IN p_selected_dunnage_type_id VARCHAR(64),
    IN p_selected_dunnage_part_id VARCHAR(64),
    IN p_subordinate_parts_json JSON,
    IN p_selected_dunnage_parts_json JSON,
    IN p_updated_by_user_id BIGINT
)
INSERT INTO setup_part_sequence_custom_data (
    public_id,
    part_number,
    sequence_number,
    selected_scrap_type,
    selected_dunnage_type_id,
    selected_dunnage_part_id,
    subordinate_parts_json,
    selected_dunnage_parts_json,
    created_by_user_id,
    updated_by_user_id,
    created_utc,
    updated_utc
)
SELECT
    UUID(),
    TRIM(p_part_number),
    TRIM(p_sequence_number),
    NULLIF(TRIM(p_selected_scrap_type) COLLATE utf8mb4_unicode_ci, ''),
    NULLIF(TRIM(p_selected_dunnage_type_id) COLLATE utf8mb4_unicode_ci, ''),
    NULLIF(TRIM(p_selected_dunnage_part_id) COLLATE utf8mb4_unicode_ci, ''),
    p_subordinate_parts_json,
    p_selected_dunnage_parts_json,
    p_updated_by_user_id,
    p_updated_by_user_id,
    UTC_TIMESTAMP(),
    UTC_TIMESTAMP()
FROM dual
ON DUPLICATE KEY UPDATE
    selected_scrap_type = VALUES(selected_scrap_type),
    selected_dunnage_type_id = VALUES(selected_dunnage_type_id),
    selected_dunnage_part_id = VALUES(selected_dunnage_part_id),
    subordinate_parts_json = VALUES(subordinate_parts_json),
    selected_dunnage_parts_json = VALUES(selected_dunnage_parts_json),
    updated_by_user_id = VALUES(updated_by_user_id),
    updated_utc = UTC_TIMESTAMP();

-- Stored Procedure: sp_setup_save_setup
-- Engine: MySQL 5.7
-- Purpose: Persist work center setup state.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_setup_save_setup;

CREATE PROCEDURE sp_setup_save_setup(
	IN p_work_order VARCHAR(32),
	IN p_part_number VARCHAR(64),
	IN p_sequence_number VARCHAR(32),
	IN p_work_center VARCHAR(64),
	IN p_selected_dunnage_type_id VARCHAR(64),
	IN p_selected_dunnage_part_id VARCHAR(64),
	IN p_subordinate_parts_json JSON,
	IN p_selected_dunnage_parts_json JSON,
	IN p_saved_by_user_id BIGINT
)
INSERT INTO setup_active_jobs (
	public_id,
	work_order,
	part_number,
	sequence_number,
	work_center,
	selected_dunnage_type_id,
	selected_dunnage_part_id,
	subordinate_parts_json,
	selected_dunnage_parts_json,
	is_active,
	created_by_user_id,
	updated_by_user_id,
	created_utc,
	updated_utc
)
SELECT
	UUID(),
	TRIM(p_work_order),
	TRIM(p_part_number),
	TRIM(p_sequence_number),
	TRIM(p_work_center),
	NULLIF(TRIM(p_selected_dunnage_type_id) COLLATE utf8mb4_unicode_ci, ''),
	NULLIF(TRIM(p_selected_dunnage_part_id) COLLATE utf8mb4_unicode_ci, ''),
	p_subordinate_parts_json,
	p_selected_dunnage_parts_json,
	1,
	p_saved_by_user_id,
	p_saved_by_user_id,
	UTC_TIMESTAMP(),
	UTC_TIMESTAMP()
FROM dual
ON DUPLICATE KEY UPDATE
	work_order = VALUES(work_order),
	part_number = VALUES(part_number),
	sequence_number = VALUES(sequence_number),
	selected_dunnage_type_id = VALUES(selected_dunnage_type_id),
	selected_dunnage_part_id = VALUES(selected_dunnage_part_id),
	subordinate_parts_json = VALUES(subordinate_parts_json),
	selected_dunnage_parts_json = VALUES(selected_dunnage_parts_json),
	is_active = 1,
	updated_by_user_id = VALUES(updated_by_user_id),
	updated_utc = UTC_TIMESTAMP();

-- Stored Procedure: sp_setup_work_centers_catalog_get
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T090)
--
-- Purpose: the active work-center catalog with its display rank, in the order the Settings screen shows it.
--          Replaces the inline SELECT in `ImageLocationService.LoadWorkCenterDetailsAsync` (FR-015).
--
-- Why this exists instead of routing that call site to sp_setup_work_centers_get_all
-- -----------------------------------------------------------------------------------
-- T090 asked for exactly that routing and required the `IN (...)` filter semantics to be verified first. They do
-- not match, in three ways, so the switch was not made:
--
--   * that procedure does **not** select `sort_rank`, and this caller maps it into `WorkCenterItem.SortRank` —
--     every rank would have silently become 0;
--   * it orders by `sort_rank, work_center_name`, while this caller orders by `building, sort_rank,
--     work_center_name` — all 25 rows would have been reordered;
--   * it takes no parameters, so it cannot express `work_center_name IN (…)` at all.
--
-- Making it serve this caller would have meant changing a procedure that other call sites (the work-center
-- catalog and the image-override dialog) already depend on. A separate read is additive and leaves them alone.
--
-- The name filter is applied by the caller, not here: a variable-length name list has no parameter form in
-- MySQL 5.7 that is not a fragile delimited string, and the active catalog is small and bounded (25 rows live on
-- 2026-09-10), so narrowing it in C# costs nothing measurable and cannot break on a name containing a comma.
-- Everything else — the `is_active = 1` scope and the ordering — is preserved exactly.
--
-- Contract:
--   OUT one row per active work center: id, work_center_name, building, sort_rank, is_active
--       ordered by building ASC, sort_rank ASC, work_center_name ASC.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_setup_work_centers_catalog_get;

CREATE PROCEDURE sp_setup_work_centers_catalog_get()
SELECT
    id,
    work_center_name,
    building,
    sort_rank,
    is_active
FROM vw_setup_work_centers_active
ORDER BY building ASC, sort_rank ASC, work_center_name ASC;

-- Stored Procedure: sp_setup_work_centers_delete
-- Engine: MySQL 5.7

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_setup_work_centers_delete;

CREATE PROCEDURE sp_setup_work_centers_delete(
    IN p_work_center_id VARCHAR(32)
)
DELETE FROM setup_work_centers_catalog
WHERE id = CAST(TRIM(p_work_center_id) AS UNSIGNED);

-- Stored Procedure: sp_setup_work_centers_exists_get
-- Engine: MySQL 5.7
-- Feature: 001-module-mock-visual-fallback (task T094)
--
-- Purpose: does this work center exist, so the orphan detector can tell a live override from an orphaned one.
--          Replaces the inline `SELECT id FROM setup_work_centers_catalog WHERE id = @p_id LIMIT 1;` in
--          `ImageOverrideReadService.ValidateWorkCenterExistsAsync` (FR-015).
--
-- Contract:
--   IN  p_id  BIGINT
--   OUT zero or one row / one column: the id, when it exists. The caller only asks whether it got a row back.
--
-- Note the deliberate difference from `sp_setup_work_centers_get_all` and
-- `sp_setup_work_centers_catalog_get`: **no `is_active` filter.** This answers "does this work center exist",
-- which the orphan detector needs in order to distinguish "the work center was deleted from the catalog" from
-- "the work center is merely inactive right now" — filtering to active rows would report every override on a
-- temporarily inactive work center as an orphan and offer the operator a cleanup that should not happen.
-- That matches the statement this replaces, which also had no `is_active` predicate.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_setup_work_centers_exists_get;

CREATE PROCEDURE sp_setup_work_centers_exists_get(
    IN p_id BIGINT
)
SELECT id
FROM setup_work_centers_catalog
WHERE id = p_id
LIMIT 1;

-- Stored Procedure: sp_setup_work_centers_generic_set
-- Engine: MySQL 5.7
-- Feature: 016-generic-wc-request-foundation (FR-001, FR-002, FR-004)
--
-- Sets or clears one work center's generic designation. Separate from the upsert on purpose: the
-- designation is its own decision, taken from its own control under its own permission, and it must not be
-- able to change a name or a building as a side effect.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_setup_work_centers_generic_set;

CREATE PROCEDURE sp_setup_work_centers_generic_set(
    IN p_work_center_id VARCHAR(32),
    IN p_is_generic TINYINT(1),
    IN p_modified_by_user_id BIGINT
)
UPDATE setup_work_centers_catalog
SET
    is_generic = IF(p_is_generic = 0, 0, 1),
    updated_by_user_id = COALESCE(p_modified_by_user_id, updated_by_user_id),
    updated_utc = UTC_TIMESTAMP()
WHERE id = CAST(NULLIF(TRIM(p_work_center_id), '') AS UNSIGNED);

-- Stored Procedure: sp_setup_work_centers_get_all
-- Engine: MySQL 5.7

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_setup_work_centers_get_all;

CREATE PROCEDURE sp_setup_work_centers_get_all()
SELECT
    id,
    building,
    work_center_name,
    is_active,
    is_generic,
    updated_utc
FROM vw_setup_work_centers_active
ORDER BY sort_rank ASC, work_center_name ASC;

-- Stored Procedure: sp_setup_work_centers_touch
-- Engine: MySQL 5.7
-- Purpose: Refresh the work center catalog "Last Updated" timestamp after setup activity.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_setup_work_centers_touch;

CREATE PROCEDURE sp_setup_work_centers_touch(
    IN p_work_center VARCHAR(64),
    IN p_updated_by_user_id BIGINT
)
UPDATE setup_work_centers_catalog
SET
    updated_utc = UTC_TIMESTAMP(),
    updated_by_user_id = COALESCE(p_updated_by_user_id, updated_by_user_id)
WHERE work_center_name = TRIM(p_work_center);

-- Stored Procedure: sp_setup_work_centers_upsert
-- Engine: MySQL 5.7

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_setup_work_centers_upsert;

CREATE PROCEDURE sp_setup_work_centers_upsert(
    IN p_work_center_id VARCHAR(32),
    IN p_building VARCHAR(64),
    IN p_work_center_name VARCHAR(64),
    IN p_modified_by_user_id BIGINT
)
INSERT INTO setup_work_centers_catalog (
    id,
    public_id,
    building,
    work_center_name,
    is_active,
    sort_rank,
    created_by_user_id,
    updated_by_user_id,
    created_utc,
    updated_utc
)
VALUES (
    CAST(NULLIF(TRIM(p_work_center_id) COLLATE utf8mb4_unicode_ci, '') AS UNSIGNED),
    UUID(),
    NULLIF(TRIM(p_building) COLLATE utf8mb4_unicode_ci, ''),
    NULLIF(fn_setup_work_center_name_normalized(p_work_center_name) COLLATE utf8mb4_unicode_ci, ''),
    1,
    100,
    p_modified_by_user_id,
    p_modified_by_user_id,
    UTC_TIMESTAMP(),
    UTC_TIMESTAMP()
)
ON DUPLICATE KEY UPDATE
    building = VALUES(building),
    work_center_name = VALUES(work_center_name),
    updated_by_user_id = VALUES(updated_by_user_id),
    updated_utc = UTC_TIMESTAMP();

-- Stored Procedure: sp_user_management_create
-- Engine: MySQL 5.7
-- Feature: 006-user-management-and-permissions (task T011)
--
-- Purpose: create one person, as one act. The profile and the role assignment are written in the same
--          transaction, so a person cannot come into existence with no role (FR-006) and cannot come into
--          existence with two (FR-009).
--
-- Contract:
--   IN  p_username              VARCHAR(128)  the sign-in name as typed; stored upper case
--   IN  p_first_name            VARCHAR(128)
--   IN  p_last_name             VARCHAR(128)
--   IN  p_employee_identifier   VARCHAR(128)  exactly four digits, deliberately not unique (FR-004)
--   IN  p_role_code             VARCHAR(64)   the role to assign
--   IN  p_actor_user_id         BIGINT        the person performing the create
--   IN  p_password_hash         VARCHAR(128)  the salted hash of the freshly generated PIN
--   IN  p_password_salt         VARBINARY(32)
--   IN  p_change_group_id       CHAR(36)      shared by every audit row this act writes; generated if absent
--
--   OUT the affected-row count, through the non-query seam. This is a write and returns no result set, so a
--       caller that needs the new account's id reads it back through sp_user_management_list.
--
-- The actor's own rung is read here, from auth_roles_assignments joined to auth_roles_catalog. It is never
-- taken from the caller: a caller that could assert its own rank could grant itself anything (FR-025).
--
-- Refusals, reported as a stable token so the caller can answer in the reader's words:
--   mtm_role_unknown  the requested role is not in the catalogue
--   mtm_rank_denied   the requested role's rung is above the actor's own
--
-- A duplicate sign-in name is deliberately NOT translated. MySQL's own duplicate-key error passes through the
-- resignal, and the caller reads `1062` from the provider and returns the typed "already taken" result
-- (FR-008). That keeps the 1062 answer as one behaviour with one source, and it is why there is no blind retry
-- anywhere in this path.
--
-- The audit rows: one per written field, sharing `p_change_group_id`, so one act reads as one act (FR-108,
-- FR-110). Writing the account's initial credential gets a row too, with **both value columns null**, for the
-- same reason a reset does (FR-111): the PIN is never stored, so there is no before or after value to record.
--
-- Stored credential: only the salted hash of the PIN reaches this procedure. The PIN itself is never sent to
-- the store and never appears in any readable row (FR-030).
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_user_management_create;

-- DELIMITER because this body is compound; see the note in
-- sp_auth_temporary_credential_attempt_record/create.sql.
DELIMITER $$

CREATE PROCEDURE sp_user_management_create(
    IN p_username VARCHAR(128),
    IN p_first_name VARCHAR(128),
    IN p_last_name VARCHAR(128),
    IN p_employee_identifier VARCHAR(128),
    IN p_role_code VARCHAR(64),
    IN p_actor_user_id BIGINT,
    IN p_password_hash VARCHAR(128),
    IN p_password_salt VARBINARY(32),
    IN p_change_group_id CHAR(36)
)
BEGIN
    DECLARE v_actor_rank INT DEFAULT 0;
    DECLARE v_requested_rank INT DEFAULT NULL;
    DECLARE v_role_id BIGINT DEFAULT NULL;
    DECLARE v_new_user_id BIGINT DEFAULT NULL;
    DECLARE v_username VARCHAR(128);
    DECLARE v_first_name VARCHAR(128);
    DECLARE v_last_name VARCHAR(128);
    DECLARE v_employee_identifier VARCHAR(128);
    DECLARE v_display_name VARCHAR(256);
    DECLARE v_change_group_id CHAR(36);
    DECLARE v_actor_display_name VARCHAR(256) DEFAULT '';
    DECLARE v_actor_employee_identifier VARCHAR(128) DEFAULT '';
    DECLARE v_actor_role_code VARCHAR(64) DEFAULT '';

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    SET v_username = UPPER(TRIM(p_username));
    SET v_first_name = TRIM(p_first_name);
    SET v_last_name = TRIM(p_last_name);
    SET v_employee_identifier = NULLIF(TRIM(p_employee_identifier), '');
    SET v_display_name = CONCAT(v_first_name, ' ', v_last_name);
    SET v_change_group_id = COALESCE(NULLIF(TRIM(p_change_group_id), ''), UUID());

    START TRANSACTION;

    SET v_requested_rank = (
        SELECT r.role_rank
        FROM auth_roles_catalog r
        WHERE r.role_code = TRIM(p_role_code)
        LIMIT 1
    );

    IF v_requested_rank IS NULL THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'mtm_role_unknown';
    END IF;

    SET v_role_id = (
        SELECT r.id
        FROM auth_roles_catalog r
        WHERE r.role_code = TRIM(p_role_code)
        LIMIT 1
    );

    SELECT COALESCE(MAX(r.role_rank), 0)
    INTO v_actor_rank
    FROM auth_roles_assignments ra
    INNER JOIN auth_roles_catalog r ON r.id = ra.role_id
    WHERE ra.user_id = p_actor_user_id;

    IF v_requested_rank > v_actor_rank THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'mtm_rank_denied';
    END IF;

    SELECT COALESCE(u.display_name, ''), COALESCE(u.employee_identifier, '')
    INTO v_actor_display_name, v_actor_employee_identifier
    FROM core_users_profiles u
    WHERE u.id = p_actor_user_id;

    SELECT COALESCE(r.role_code, '')
    INTO v_actor_role_code
    FROM auth_roles_assignments ra
    INNER JOIN auth_roles_catalog r ON r.id = ra.role_id
    WHERE ra.user_id = p_actor_user_id
    ORDER BY r.role_rank DESC, r.role_code ASC
    LIMIT 1;

    INSERT INTO core_users_profiles (
        public_id,
        username_normalized,
        first_name,
        last_name,
        password_hash,
        password_salt,
        require_password_change,
        temporary_credential_failed_attempts,
        display_name,
        employee_identifier,
        is_active,
        created_utc,
        updated_utc
    )
    VALUES (
        UUID(),
        v_username,
        v_first_name,
        v_last_name,
        p_password_hash,
        p_password_salt,
        1,
        0,
        v_display_name,
        v_employee_identifier,
        1,
        UTC_TIMESTAMP(),
        UTC_TIMESTAMP()
    );

    SET v_new_user_id = LAST_INSERT_ID();

    INSERT INTO auth_roles_assignments (
        public_id,
        user_id,
        role_id,
        assigned_utc,
        assigned_by_user_id
    )
    VALUES (
        UUID(),
        v_new_user_id,
        v_role_id,
        UTC_TIMESTAMP(),
        p_actor_user_id
    );

    INSERT INTO auth_user_management_audit (
        public_id,
        change_group_id,
        target_user_id,
        field_name,
        previous_value,
        changed_value,
        actor_user_id,
        actor_display_name,
        actor_employee_identifier,
        actor_role_code,
        occurred_utc
    )
    VALUES
        (UUID(), v_change_group_id, v_new_user_id, 'username_normalized', NULL, v_username, p_actor_user_id, v_actor_display_name, v_actor_employee_identifier, v_actor_role_code, UTC_TIMESTAMP()),
        (UUID(), v_change_group_id, v_new_user_id, 'first_name', NULL, v_first_name, p_actor_user_id, v_actor_display_name, v_actor_employee_identifier, v_actor_role_code, UTC_TIMESTAMP()),
        (UUID(), v_change_group_id, v_new_user_id, 'last_name', NULL, v_last_name, p_actor_user_id, v_actor_display_name, v_actor_employee_identifier, v_actor_role_code, UTC_TIMESTAMP()),
        (UUID(), v_change_group_id, v_new_user_id, 'display_name', NULL, v_display_name, p_actor_user_id, v_actor_display_name, v_actor_employee_identifier, v_actor_role_code, UTC_TIMESTAMP()),
        (UUID(), v_change_group_id, v_new_user_id, 'employee_identifier', NULL, v_employee_identifier, p_actor_user_id, v_actor_display_name, v_actor_employee_identifier, v_actor_role_code, UTC_TIMESTAMP()),
        (UUID(), v_change_group_id, v_new_user_id, 'role_code', NULL, TRIM(p_role_code), p_actor_user_id, v_actor_display_name, v_actor_employee_identifier, v_actor_role_code, UTC_TIMESTAMP()),
        (UUID(), v_change_group_id, v_new_user_id, 'is_active', NULL, '1', p_actor_user_id, v_actor_display_name, v_actor_employee_identifier, v_actor_role_code, UTC_TIMESTAMP()),
        (UUID(), v_change_group_id, v_new_user_id, 'password_hash', NULL, NULL, p_actor_user_id, v_actor_display_name, v_actor_employee_identifier, v_actor_role_code, UTC_TIMESTAMP());

    COMMIT;
END$$

DELIMITER ;

-- Stored Procedure: sp_user_management_get
-- Engine: MySQL 5.7
-- Feature: 006-user-management-and-permissions (task T010)
--
-- Purpose: one person, for the person's page.
--
-- Contract:
--   IN  p_user_id   BIGINT   the account to read
--
--   OUT zero or one row:
--     user_id, public_id, username_normalized, first_name, last_name, display_name, employee_identifier,
--     role_code, role_name, role_rank, is_active, temporary_credential_failed_attempts
--
-- Reading is never refused (FR-027). This procedure takes no actor and applies no rank rule, so an account
-- that outranks the reader is still readable; the page shows its fields and actions as unavailable and states
-- the reason in words, which is a presentation decision made from `role_rank` rather than from a refusal here.
--
-- `temporary_credential_failed_attempts` is returned because the person's page is where an administrator
-- explains why a handed-over PIN stopped working. It is a count and nothing more: it is never presented as a
-- record of who tried (FR-043).
--
-- Highest rung wins when a person holds more than one role (FR-017), then the code breaks the tie. The pick is
-- a correlated subquery rather than a window function because the engine baseline is MySQL 5.7.
--
-- Zero rows means no such account, which the caller reports as a not-found state rather than an empty page.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_user_management_get;

CREATE PROCEDURE sp_user_management_get(
    IN p_user_id BIGINT
)
SELECT u.id AS user_id,
       u.public_id,
       u.username_normalized,
       u.first_name,
       u.last_name,
       u.display_name,
       COALESCE(u.employee_identifier, '') AS employee_identifier,
       COALESCE(r.role_code, '') AS role_code,
       COALESCE(r.role_name, '') AS role_name,
       COALESCE(r.role_rank, 0) AS role_rank,
       u.is_active,
       u.temporary_credential_failed_attempts
FROM core_users_profiles u
LEFT JOIN auth_roles_assignments ra
    ON ra.user_id = u.id
   AND ra.id = (
        SELECT ra2.id
        FROM auth_roles_assignments ra2
        INNER JOIN auth_roles_catalog r2 ON r2.id = ra2.role_id
        WHERE ra2.user_id = u.id
        ORDER BY r2.role_rank DESC, r2.role_code ASC
        LIMIT 1
   )
LEFT JOIN auth_roles_catalog r ON r.id = ra.role_id
WHERE u.id = p_user_id
LIMIT 1;

-- Stored Procedure: sp_user_management_list
-- Engine: MySQL 5.7
-- Feature: 006-user-management-and-permissions (task T010)
--
-- Purpose: the roster. Search across the four facts people actually know and filter by role, defaulting to
--          everyone.
--
-- Contract:
--   IN  p_search      VARCHAR(128)   free text, or NULL/empty to match everyone
--   IN  p_role_code   VARCHAR(64)    a role code, or NULL/empty to filter nothing
--
--   OUT one row per person:
--     user_id, public_id, username_normalized, display_name, employee_identifier, role_code, role_name,
--     role_rank, is_active
--
-- Everyone is returned by default and switched-off people are included (FR-088): a deactivated account is
-- still a person the reader needs to find and switch back on.
--
-- Search matches the sign-in name, the display name, the employee number and the role name (FR-086). The
-- comparison is case-insensitive because every column here is utf8mb4_unicode_ci.
--
-- Reading is never refused (FR-027): this procedure takes no actor and applies no rank rule, so an account the
-- reader cannot change is still readable. The unchangeable case is decided where the change is written, not
-- here.
--
-- Where a person holds more than one role, the highest rung decides (FR-017), then the code breaks a tie so the
-- answer is deterministic. The pick is a correlated subquery rather than a window function because this repo's
-- engine baseline is MySQL 5.7, which has no ROW_NUMBER().
--
-- No per-person permission row and no sample row is ever produced here. An unreachable store is reported by the
-- caller as an unavailable state with a retry, never as an empty roster (FR-096).
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_user_management_list;

CREATE PROCEDURE sp_user_management_list(
    IN p_search VARCHAR(128),
    IN p_role_code VARCHAR(64)
)
SELECT u.id AS user_id,
       u.public_id,
       u.username_normalized,
       u.display_name,
       COALESCE(u.employee_identifier, '') AS employee_identifier,
       COALESCE(r.role_code, '') AS role_code,
       COALESCE(r.role_name, '') AS role_name,
       COALESCE(r.role_rank, 0) AS role_rank,
       u.is_active
FROM core_users_profiles u
LEFT JOIN auth_roles_assignments ra
    ON ra.user_id = u.id
   AND ra.id = (
        SELECT ra2.id
        FROM auth_roles_assignments ra2
        INNER JOIN auth_roles_catalog r2 ON r2.id = ra2.role_id
        WHERE ra2.user_id = u.id
        ORDER BY r2.role_rank DESC, r2.role_code ASC
        LIMIT 1
   )
LEFT JOIN auth_roles_catalog r ON r.id = ra.role_id
WHERE (
        p_search IS NULL
        OR TRIM(p_search) = ''
        OR u.username_normalized LIKE CONCAT('%', TRIM(p_search), '%')
        OR u.display_name LIKE CONCAT('%', TRIM(p_search), '%')
        OR COALESCE(u.employee_identifier, '') LIKE CONCAT('%', TRIM(p_search), '%')
        OR COALESCE(r.role_name, '') LIKE CONCAT('%', TRIM(p_search), '%')
    )
  AND (
        p_role_code IS NULL
        OR TRIM(p_role_code) = ''
        OR r.role_code = TRIM(p_role_code)
    )
ORDER BY u.display_name ASC, u.username_normalized ASC;

-- Stored Procedure: sp_user_management_reset_password
-- Engine: MySQL 5.7
-- Feature: 006-user-management-and-permissions (task T013)
--
-- Purpose: issue a fresh one-time PIN for one account, as one act.
--
-- Contract:
--   IN  p_user_id           BIGINT        the account being reset
--   IN  p_actor_user_id     BIGINT        the person performing the reset
--   IN  p_password_hash     VARCHAR(128)  the salted hash of the freshly generated PIN
--   IN  p_password_salt     VARBINARY(32)
--   IN  p_change_group_id   CHAR(36)      the audit grouping id; generated if absent
--
--   OUT the affected-row count, through the non-query seam
--
-- What it does, in one transaction:
--   * refuses a target that outranks the actor (mtm_target_outranks_actor, FR-019, FR-025);
--   * stores the hash and salt of the freshly generated PIN — the salted hash only, never the PIN itself,
--     which is what makes "readable back" mean plaintext in FR-030;
--   * sets `require_password_change = 1`, so the PIN must be replaced at the next sign-in (FR-029);
--   * clears the wrong-attempt count, because a fresh reset is one of only two things that clears it (FR-039);
--   * leaves `is_active` exactly as it was — a reset on a switched-off account does not switch it back on
--     (FR-029);
--   * leaves every existing session for that person alone, because a reset ends none (FR-035);
--   * writes ONE audit row recording the reset with **both value columns null**, because the credential is
--     never stored and there is no before or after value to record (FR-111).
--
-- A second reset simply replaces the earlier PIN, and the screen says so (FR-032): nothing here refuses a
-- repeated reset, and no history row is written for the PIN itself, so the earlier PIN is unrecoverable.
--
-- The actor's rung is read here and never taken from its caller (FR-025).
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_user_management_reset_password;

-- DELIMITER because this body is compound; see the note in
-- sp_auth_temporary_credential_attempt_record/create.sql.
DELIMITER $$

CREATE PROCEDURE sp_user_management_reset_password(
    IN p_user_id BIGINT,
    IN p_actor_user_id BIGINT,
    IN p_password_hash VARCHAR(128),
    IN p_password_salt VARBINARY(32),
    IN p_change_group_id CHAR(36)
)
BEGIN
    DECLARE v_actor_rank INT DEFAULT 0;
    DECLARE v_target_rank INT DEFAULT 0;
    DECLARE v_target_exists INT DEFAULT 0;
    DECLARE v_change_group_id CHAR(36);
    DECLARE v_actor_display_name VARCHAR(256) DEFAULT '';
    DECLARE v_actor_employee_identifier VARCHAR(128) DEFAULT '';
    DECLARE v_actor_role_code VARCHAR(64) DEFAULT '';

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    SET v_change_group_id = COALESCE(NULLIF(TRIM(p_change_group_id), ''), UUID());

    START TRANSACTION;

    SELECT COUNT(*) INTO v_target_exists
    FROM core_users_profiles u
    WHERE u.id = p_user_id;

    SELECT COALESCE(MAX(r.role_rank), 0)
    INTO v_actor_rank
    FROM auth_roles_assignments ra
    INNER JOIN auth_roles_catalog r ON r.id = ra.role_id
    WHERE ra.user_id = p_actor_user_id;

    SELECT COALESCE(MAX(r.role_rank), 0)
    INTO v_target_rank
    FROM auth_roles_assignments ra
    INNER JOIN auth_roles_catalog r ON r.id = ra.role_id
    WHERE ra.user_id = p_user_id;

    IF v_target_exists > 0 AND v_target_rank > v_actor_rank THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'mtm_target_outranks_actor';
    END IF;

    SELECT COALESCE(u.display_name, ''), COALESCE(u.employee_identifier, '')
    INTO v_actor_display_name, v_actor_employee_identifier
    FROM core_users_profiles u
    WHERE u.id = p_actor_user_id;

    SELECT COALESCE(r.role_code, '')
    INTO v_actor_role_code
    FROM auth_roles_assignments ra
    INNER JOIN auth_roles_catalog r ON r.id = ra.role_id
    WHERE ra.user_id = p_actor_user_id
    ORDER BY r.role_rank DESC, r.role_code ASC
    LIMIT 1;

    UPDATE core_users_profiles
    SET password_hash = p_password_hash,
        password_salt = p_password_salt,
        require_password_change = 1,
        temporary_credential_failed_attempts = 0,
        updated_utc = UTC_TIMESTAMP()
    WHERE id = p_user_id;

    INSERT INTO auth_user_management_audit (
        public_id,
        change_group_id,
        target_user_id,
        field_name,
        previous_value,
        changed_value,
        actor_user_id,
        actor_display_name,
        actor_employee_identifier,
        actor_role_code,
        occurred_utc
    )
    VALUES (
        UUID(),
        v_change_group_id,
        p_user_id,
        'password_hash',
        NULL,
        NULL,
        p_actor_user_id,
        v_actor_display_name,
        v_actor_employee_identifier,
        v_actor_role_code,
        UTC_TIMESTAMP()
    );

    COMMIT;
END$$

DELIMITER ;

-- Stored Procedure: sp_user_management_update
-- Engine: MySQL 5.7
-- Feature: 006-user-management-and-permissions (task T012)
--
-- Purpose: correct one person's account, and switch it off or back on, as one act.
--
-- Contract:
--   IN  p_user_id               BIGINT        the account being changed
--   IN  p_username              VARCHAR(128)  the sign-in name as typed; stored upper case
--   IN  p_first_name            VARCHAR(128)
--   IN  p_last_name             VARCHAR(128)
--   IN  p_employee_identifier   VARCHAR(128)
--   IN  p_role_code             VARCHAR(64)   the role the account should hold
--   IN  p_is_active             TINYINT       the active state the account should end in
--   IN  p_actor_user_id         BIGINT        the person performing the change
--   IN  p_change_group_id       CHAR(36)      shared by every audit row this act writes; generated if absent
--
--   OUT the affected-row count, through the non-query seam
--
-- The actor's own rung is read here, never taken from the caller (FR-025).
--
-- Refusals, reported as a stable token:
--   mtm_role_unknown            the requested role is not in the catalogue
--   mtm_target_outranks_actor   the account being changed ranks strictly above the actor (FR-019)
--   mtm_rank_denied             the requested role's rung is above the actor's own (FR-022)
--   mtm_self_deactivate_denied  the actor is switching off their own account (FR-023)
--   mtm_self_rename_denied      the actor is changing the sign-in name of the account they are signed in as
--                               (FR-024)
--
-- A peer is editable, because a person's own rank is not above their own rank (FR-020), and a person's own
-- password change is unaffected by any of this (FR-021).
--
-- The audit rows: one per field that ACTUALLY changed, sharing `p_change_group_id`. A save that changed
-- nothing writes no audit row at all (FR-026, FR-110). The comparison is done here rather than by the caller,
-- so "changed nothing" cannot be mis-reported by a form that sent every field back.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_user_management_update;

-- DELIMITER because this body is compound; see the note in
-- sp_auth_temporary_credential_attempt_record/create.sql.
DELIMITER $$

CREATE PROCEDURE sp_user_management_update(
    IN p_user_id BIGINT,
    IN p_username VARCHAR(128),
    IN p_first_name VARCHAR(128),
    IN p_last_name VARCHAR(128),
    IN p_employee_identifier VARCHAR(128),
    IN p_role_code VARCHAR(64),
    IN p_is_active TINYINT,
    IN p_actor_user_id BIGINT,
    IN p_change_group_id CHAR(36)
)
BEGIN
    DECLARE v_actor_rank INT DEFAULT 0;
    DECLARE v_target_rank INT DEFAULT 0;
    DECLARE v_requested_rank INT DEFAULT NULL;
    DECLARE v_role_id BIGINT DEFAULT NULL;
    DECLARE v_current_role_id BIGINT DEFAULT NULL;
    DECLARE v_current_role_code VARCHAR(64) DEFAULT '';
    DECLARE v_username VARCHAR(128);
    DECLARE v_first_name VARCHAR(128);
    DECLARE v_last_name VARCHAR(128);
    DECLARE v_employee_identifier VARCHAR(128);
    DECLARE v_display_name VARCHAR(256);
    DECLARE v_change_group_id CHAR(36);
    DECLARE v_current_username VARCHAR(128) DEFAULT '';
    DECLARE v_current_first_name VARCHAR(128) DEFAULT '';
    DECLARE v_current_last_name VARCHAR(128) DEFAULT '';
    DECLARE v_current_display_name VARCHAR(256) DEFAULT '';
    DECLARE v_current_employee_identifier VARCHAR(128) DEFAULT NULL;
    DECLARE v_current_is_active TINYINT DEFAULT 0;
    DECLARE v_actor_display_name VARCHAR(256) DEFAULT '';
    DECLARE v_actor_employee_identifier VARCHAR(128) DEFAULT '';
    DECLARE v_actor_role_code VARCHAR(64) DEFAULT '';

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    SET v_username = UPPER(TRIM(p_username));
    SET v_first_name = TRIM(p_first_name);
    SET v_last_name = TRIM(p_last_name);
    SET v_employee_identifier = NULLIF(TRIM(p_employee_identifier), '');
    SET v_display_name = CONCAT(v_first_name, ' ', v_last_name);
    SET v_change_group_id = COALESCE(NULLIF(TRIM(p_change_group_id), ''), UUID());

    START TRANSACTION;

    SET v_requested_rank = (
        SELECT r.role_rank
        FROM auth_roles_catalog r
        WHERE r.role_code = TRIM(p_role_code)
        LIMIT 1
    );

    IF v_requested_rank IS NULL THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'mtm_role_unknown';
    END IF;

    SET v_role_id = (
        SELECT r.id
        FROM auth_roles_catalog r
        WHERE r.role_code = TRIM(p_role_code)
        LIMIT 1
    );

    SELECT COALESCE(MAX(r.role_rank), 0)
    INTO v_actor_rank
    FROM auth_roles_assignments ra
    INNER JOIN auth_roles_catalog r ON r.id = ra.role_id
    WHERE ra.user_id = p_actor_user_id;

    -- The target's rung is checked BEFORE the requested role's, so the reader is told the real reason. A reader
    -- editing somebody who outranks them must hear "this account outranks you", not "you cannot assign that
    -- role": the second is true but describes the smaller half of the problem, and the page states the first.
    SELECT COALESCE(r.role_rank, 0), COALESCE(r.id, 0), COALESCE(r.role_code, '')
    INTO v_target_rank, v_current_role_id, v_current_role_code
    FROM auth_roles_assignments ra
    INNER JOIN auth_roles_catalog r ON r.id = ra.role_id
    WHERE ra.user_id = p_user_id
    ORDER BY r.role_rank DESC, r.role_code ASC
    LIMIT 1;

    IF v_target_rank > v_actor_rank THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'mtm_target_outranks_actor';
    END IF;

    IF v_requested_rank > v_actor_rank THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'mtm_rank_denied';
    END IF;

    SELECT COALESCE(u.username_normalized, ''),
           COALESCE(u.first_name, ''),
           COALESCE(u.last_name, ''),
           COALESCE(u.display_name, ''),
           u.employee_identifier,
           u.is_active
    INTO v_current_username,
         v_current_first_name,
         v_current_last_name,
         v_current_display_name,
         v_current_employee_identifier,
         v_current_is_active
    FROM core_users_profiles u
    WHERE u.id = p_user_id;

    IF p_is_active = 0 AND p_user_id = p_actor_user_id THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'mtm_self_deactivate_denied';
    END IF;

    IF v_username <> v_current_username AND p_user_id = p_actor_user_id THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'mtm_self_rename_denied';
    END IF;

    SELECT COALESCE(u.display_name, ''), COALESCE(u.employee_identifier, '')
    INTO v_actor_display_name, v_actor_employee_identifier
    FROM core_users_profiles u
    WHERE u.id = p_actor_user_id;

    SELECT COALESCE(r.role_code, '')
    INTO v_actor_role_code
    FROM auth_roles_assignments ra
    INNER JOIN auth_roles_catalog r ON r.id = ra.role_id
    WHERE ra.user_id = p_actor_user_id
    ORDER BY r.role_rank DESC, r.role_code ASC
    LIMIT 1;

    UPDATE core_users_profiles
    SET username_normalized = v_username,
        first_name = v_first_name,
        last_name = v_last_name,
        display_name = v_display_name,
        employee_identifier = v_employee_identifier,
        is_active = p_is_active,
        updated_utc = UTC_TIMESTAMP()
    WHERE id = p_user_id;

    IF v_role_id <> v_current_role_id OR v_current_role_id = 0 THEN
        DELETE FROM auth_roles_assignments WHERE user_id = p_user_id;

        INSERT INTO auth_roles_assignments (
            public_id,
            user_id,
            role_id,
            assigned_utc,
            assigned_by_user_id
        )
        VALUES (
            UUID(),
            p_user_id,
            v_role_id,
            UTC_TIMESTAMP(),
            p_actor_user_id
        );
    END IF;

    INSERT INTO auth_user_management_audit (
        public_id,
        change_group_id,
        target_user_id,
        field_name,
        previous_value,
        changed_value,
        actor_user_id,
        actor_display_name,
        actor_employee_identifier,
        actor_role_code,
        occurred_utc
    )
    SELECT UUID(),
           v_change_group_id,
           p_user_id,
           changed.field_name,
           changed.previous_value,
           changed.changed_value,
           p_actor_user_id,
           v_actor_display_name,
           v_actor_employee_identifier,
           v_actor_role_code,
           UTC_TIMESTAMP()
    FROM (
        SELECT 'username_normalized' AS field_name, v_current_username AS previous_value, v_username AS changed_value
        UNION ALL
        SELECT 'first_name', v_current_first_name, v_first_name
        UNION ALL
        SELECT 'last_name', v_current_last_name, v_last_name
        UNION ALL
        SELECT 'display_name', v_current_display_name, v_display_name
        UNION ALL
        SELECT 'employee_identifier', COALESCE(v_current_employee_identifier, ''), COALESCE(v_employee_identifier, '')
        UNION ALL
        SELECT 'role_code', v_current_role_code, TRIM(p_role_code)
        UNION ALL
        -- The two active flags are written as literals rather than CAST(... AS CHAR). A CAST takes the
        -- CONNECTION's collation while the routine's own variables take the database's, and MySQL 5.7 refuses
        -- to UNION the two: "Illegal mix of collations for operation 'UNION'". That is a real failure, not a
        -- theoretical one: on a utf8mb4 connection this save failed every time. A literal is coercible, so it
        -- adopts the branches' own collation and the save works whatever connection calls it.
        SELECT 'is_active', IF(v_current_is_active <> 0, '1', '0'), IF(p_is_active <> 0, '1', '0')
    ) AS changed
    WHERE NOT (changed.previous_value <=> changed.changed_value);

    COMMIT;
END$$

DELIMITER ;

-- Create procedure: sp_waitlist_defect_types_delete
-- Engine: MySQL 5.7
-- Purpose: Remove an NCM defect type from waitlist_defect_types by id (hard delete; the managed
--          defect list is a small reference catalog, so removal is a true delete rather than a soft flag).

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_defect_types_delete;

CREATE PROCEDURE sp_waitlist_defect_types_delete(
    IN p_id BIGINT
)
DELETE FROM waitlist_defect_types
WHERE id = p_id;

-- Create procedure: sp_waitlist_defect_types_get_all
-- Engine: MySQL 5.7
-- Purpose: List active NCM defect types (for the worker picker and the Module_Settings editor),
--          ordered by sort_order then defect_name.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_defect_types_get_all;

CREATE PROCEDURE sp_waitlist_defect_types_get_all()
SELECT
    id,
    public_id,
    defect_name,
    description,
    sort_order,
    is_active,
    created_by_user_id,
    updated_by_user_id,
    created_utc,
    updated_utc
FROM waitlist_defect_types
WHERE is_active = 1
ORDER BY sort_order ASC, defect_name ASC;

-- Create procedure: sp_waitlist_defect_types_insert
-- Engine: MySQL 5.7
-- Purpose: Insert a new active NCM defect type into waitlist_defect_types.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_defect_types_insert;

CREATE PROCEDURE sp_waitlist_defect_types_insert(
    IN p_defect_name VARCHAR(100),
    IN p_description VARCHAR(500),
    IN p_sort_order INT,
    IN p_created_by_user_id BIGINT
)
INSERT INTO waitlist_defect_types (
    public_id, defect_name, description, sort_order, is_active,
    created_by_user_id, updated_by_user_id, created_utc, updated_utc
)
VALUES (
    UUID(),
    NULLIF(TRIM(p_defect_name), ''),
    NULLIF(TRIM(COALESCE(p_description, '')), ''),
    COALESCE(p_sort_order, 0),
    1,
    p_created_by_user_id,
    NULL,
    UTC_TIMESTAMP(),
    UTC_TIMESTAMP()
);

-- Create procedure: sp_waitlist_defect_types_update
-- Engine: MySQL 5.7
-- Purpose: Update an existing NCM defect type in waitlist_defect_types by id.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_defect_types_update;

CREATE PROCEDURE sp_waitlist_defect_types_update(
    IN p_id BIGINT,
    IN p_defect_name VARCHAR(100),
    IN p_description VARCHAR(500),
    IN p_sort_order INT,
    IN p_updated_by_user_id BIGINT
)
UPDATE waitlist_defect_types
SET defect_name = NULLIF(TRIM(p_defect_name), ''),
    description = NULLIF(TRIM(COALESCE(p_description, '')), ''),
    sort_order = COALESCE(p_sort_order, 0),
    updated_by_user_id = p_updated_by_user_id,
    updated_utc = UTC_TIMESTAMP()
WHERE id = p_id;

-- Create procedure: sp_waitlist_request_audit_insert
-- Engine: MySQL 5.7

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_request_audit_insert;

CREATE PROCEDURE sp_waitlist_request_audit_insert(
    IN p_request_public_id CHAR(36),
    IN p_from_status VARCHAR(32),
    IN p_to_status VARCHAR(32),
    IN p_event_type VARCHAR(32),
    IN p_actor_employee_number VARCHAR(32),
    IN p_actor_employee_name VARCHAR(128),
    IN p_details VARCHAR(255)
)
INSERT INTO waitlist_requests_audit (
    public_id,
    request_public_id,
    from_status,
    to_status,
    event_type,
    actor_employee_number,
    actor_employee_name,
    details,
    occurred_utc
)
VALUES (
    UUID(),
    TRIM(p_request_public_id),
    NULLIF(TRIM(COALESCE(p_from_status, '')) COLLATE utf8mb4_unicode_ci, ''),
    NULLIF(TRIM(COALESCE(p_to_status, '')) COLLATE utf8mb4_unicode_ci, ''),
    TRIM(p_event_type),
    NULLIF(TRIM(COALESCE(p_actor_employee_number, '')) COLLATE utf8mb4_unicode_ci, ''),
    NULLIF(TRIM(COALESCE(p_actor_employee_name, '')) COLLATE utf8mb4_unicode_ci, ''),
    NULLIF(TRIM(COALESCE(p_details, '')) COLLATE utf8mb4_unicode_ci, ''),
    UTC_TIMESTAMP()
);

-- Create procedure: sp_waitlist_request_audit_list
-- Engine: MySQL 5.7
-- Purpose: Read one request's persisted audit/history entries, oldest first, so the request page can show
--          the history that was recorded before this session. The write half is sp_waitlist_request_audit_insert.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_request_audit_list;

CREATE PROCEDURE sp_waitlist_request_audit_list(
    IN p_request_public_id CHAR(36)
)
SELECT
    id,
    public_id,
    request_public_id,
    from_status,
    to_status,
    event_type,
    actor_employee_number,
    actor_employee_name,
    details,
    occurred_utc
FROM waitlist_requests_audit
WHERE request_public_id = TRIM(p_request_public_id)
ORDER BY occurred_utc ASC, id ASC;

-- Create procedure: sp_waitlist_request_active_match_get
-- Engine: MySQL 5.7
-- Feature: 026-dependency-modernization-apply (DB-001, FR-006)
-- Contract: specs/026-dependency-modernization-apply/contracts/sp_waitlist_request_active_match_get.md
--
-- Purpose: answer the active request that already holds the draft's place, so a submission made on one
-- workstation can be refused when the same work was already raised from another. The submit path asks this
-- before it inserts; the in-memory check in front of it stays, and it is what refuses a duplicate raised on this
-- workstation without a round trip (FR-004).
--
-- Why this is a read of its own rather than a filter over an existing procedure
-- ---------------------------------------------------------------------------
-- `sp_waitlist_request_list` answers a whole building and is ordered for the board; `sp_waitlist_request_get`
-- answers one request by public id, which a submit does not have yet. Neither takes the four values a draft
-- knows, so a new read is the smallest artifact that answers "is this exact request already active".
--
-- Row shape: the same columns `sp_waitlist_request_get` returns, so the caller hands this row to the existing
-- duplicate result without a second read or a second shape. The column list below is copied from
-- `Database/StoredProcedures/sp_waitlist_request_get/create.sql` and must stay in step with it.
--
-- Active predicate: `status IN ('Pending', 'Accepted')`, the same rule `sp_waitlist_request_list` uses for its
-- open-only board, so a request cannot be active to the submit check and closed to the board.
--
-- No dynamic SQL and no new privilege: it reads the queue table the existing request reads already read (FR-006).
-- `input_value` is nullable, so the comparison against it is NULL-safe (`<=>`); with plain `=`, a draft carrying
-- no input value would compare as unknown and a duplicate would pass the check.
--
-- Duplicate detail for a generic part request: `input_value` holds the part number on new rows; an older
-- generic part row may have no `input_value`, so its recorded part answer (`part.number` in `answers_json`)
-- is the same detail. Two different parts at one work center are two requests, not a duplicate.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_request_active_match_get;

CREATE PROCEDURE sp_waitlist_request_active_match_get(
    IN p_building VARCHAR(64),
    IN p_work_center VARCHAR(64),
    IN p_item VARCHAR(64),
    IN p_input_value VARCHAR(255)
)
SELECT
    id,
    public_id,
    building,
    work_center,
    category,
    item,
    input_value,
    handler_status,
    answers_json,
    is_generic,
    description,
    accepted_warnings_json,
    active_setup_job_id,
    provenance_work_order,
    work_center_name,
    requester_employee_number,
    requester_employee_name,
    status,
    requested_utc,
    target_time_utc,
    is_overdue,
    assigned_material_handler,
    -- The handler's display name, resolved the same way `sp_waitlist_request_get` resolves it: from the entry
    -- the handler themselves wrote, matched to the current handler's own number.
    (SELECT a.actor_employee_name
       FROM waitlist_requests_audit a
      WHERE a.request_public_id = waitlist_requests_queue.public_id
        AND a.actor_employee_name IS NOT NULL
        AND a.actor_employee_number = waitlist_requests_queue.assigned_material_handler
      ORDER BY a.occurred_utc DESC
      LIMIT 1) AS assigned_material_handler_name,
    cancellation_reason,
    canceled_utc,
    canceled_by_employee_number,
    note,
    accepted_utc,
    completed_utc,
    released_utc,
    created_utc,
    updated_utc
FROM waitlist_requests_queue
WHERE building = p_building
  AND work_center = p_work_center
  AND item = p_item
  AND (
      input_value <=> p_input_value
      OR (
          p_input_value IS NOT NULL
          AND is_generic = 1
          AND JSON_UNQUOTE(JSON_EXTRACT(answers_json, '$."part.number"')) = p_input_value
      )
  )
  AND status IN ('Pending', 'Accepted')
ORDER BY requested_utc ASC
LIMIT 1;

-- Create procedure: sp_waitlist_request_get
-- Engine: MySQL 5.7
-- Re-keyed by specs/004-unified-card-item-picker: a request is identified by the Category and the Item the
-- requester chose, and the two legacy columns this procedure used to return no longer exist (FR-004).
-- Extended for FR-022: the row also carries the material handler's display name, so a reader never has to
-- print the employee number the queue stores to say who holds the request.
-- Extended by specs/016-generic-wc-request-foundation: the row now carries `is_generic`, `description` and
-- `accepted_warnings_json`, and the two columns the list read already returned and this one did not
-- (`handler_status`, `answers_json`). A detail page that shows a generic request cannot be written against a read
-- that omits the three new facts, and a page drawing the same request as the list must not disagree with it about
-- the condition or the answers.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_request_get;

CREATE PROCEDURE sp_waitlist_request_get(
    IN p_public_id CHAR(36)
)
SELECT
    id,
    public_id,
    building,
    work_center,
    category,
    item,
    input_value,
    handler_status,
    answers_json,
    is_generic,
    description,
    accepted_warnings_json,
    active_setup_job_id,
    provenance_work_order,
    work_center_name,
    requester_employee_number,
    requester_employee_name,
    status,
    requested_utc,
    target_time_utc,
    is_overdue,
    assigned_material_handler,
    -- The handler's display name, resolved from the entry the handler themselves wrote when they took the
    -- request. See sp_waitlist_request_list for why the name comes from there and not from this table.
    (SELECT a.actor_employee_name
       FROM waitlist_requests_audit a
      WHERE a.request_public_id = waitlist_requests_queue.public_id
        AND a.actor_employee_name IS NOT NULL
        AND a.actor_employee_number = waitlist_requests_queue.assigned_material_handler
      ORDER BY a.occurred_utc DESC
      LIMIT 1) AS assigned_material_handler_name,
    cancellation_reason,
    canceled_utc,
    canceled_by_employee_number,
    note,
    accepted_utc,
    completed_utc,
    released_utc,
    created_utc,
    updated_utc
FROM waitlist_requests_queue
WHERE public_id = p_public_id
LIMIT 1;

-- Create procedure: sp_waitlist_request_handler_status_update
-- Engine: MySQL 5.7
-- The write is CONDITIONAL on the handler the caller read (FR-070, FR-073, FR-076). Two handlers acting on the
-- same request at the same moment must produce exactly one outcome: the second caller matches no row, the update
-- reports zero affected rows, and the caller is told rather than shown a success it did not get. Matching on
-- public_id alone would let a caller that is not the row's own material handler set a condition on somebody
-- else's work, which is the same lost-race hole sp_waitlist_request_status_update closes with p_expected_status.
-- p_expected_material_handler is the handler the caller saw, and it is what decides the match. Unlike that
-- sibling's p_expected_status, an absent or empty value is NOT treated as "unconditional": a handler gate with
-- nothing to match on leaves the row alone and reports 0, because the one thing this procedure must never do is
-- write a handler status for somebody who is not that handler.
-- The return value is the UPDATE's own affected-row count, the same way sp_waitlist_request_status_update
-- reports it, so the caller's write seam can tell a lost race from a write.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_request_handler_status_update;

CREATE PROCEDURE sp_waitlist_request_handler_status_update(
    IN p_public_id CHAR(36),
    IN p_handler_status VARCHAR(32),
    IN p_expected_material_handler VARCHAR(128)
)
UPDATE waitlist_requests_queue
SET handler_status = NULLIF(TRIM(COALESCE(p_handler_status, '')) COLLATE utf8mb4_unicode_ci, ''),
    updated_utc = UTC_TIMESTAMP()
WHERE public_id = p_public_id
  AND NULLIF(TRIM(COALESCE(p_expected_material_handler, '')), '') IS NOT NULL
  AND assigned_material_handler = TRIM(p_expected_material_handler);

-- Create procedure: sp_waitlist_request_insert
-- Engine: MySQL 5.7
-- Re-keyed by specs/004-unified-card-item-picker: a new request is raised with the Category and the Item the
-- requester chose, and no longer with a request type or a subtype (FR-004). The lifecycle columns this
-- procedure writes are unchanged, because the request lifecycle does not change with the Item (FR-032).
-- Extended by specs/012-waitlist-card-layout: a request now also carries the answers it captured beyond
-- `input_value`, which holds exactly one answer while the die Items ask two questions and each of the four
-- returning Items asks one (FR-073, FR-087). The map is keyed by the label the Item declared, the same
-- label-to-value shape the row's `answers_json` column holds, and it is written through exactly as it arrives:
-- a JSON column needs no TRIM, and a caller with no answers passes NULL, which stores NULL rather than an
-- empty object.
-- Extended by specs/016-generic-wc-request-foundation: a generic request carries no work order, so
-- `p_active_setup_job_id` is written through the same optional-value idiom the other nullable columns use, and
-- three parameters are appended. Appending them rather than interleaving them keeps every existing caller's
-- dictionary valid: a caller that passes none of the three writes a work-order request, exactly as before.
-- `p_is_generic` is what the row states, never an inference from a null job id (research R2), and
-- `p_accepted_warnings_json` is written through as it arrives for the same reason `p_answers_json` is: a JSON
-- column needs no TRIM, and a caller with none passes NULL.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_request_insert;

CREATE PROCEDURE sp_waitlist_request_insert(
    IN p_public_id CHAR(36),
    IN p_building VARCHAR(64),
    IN p_work_center VARCHAR(64),
    IN p_category VARCHAR(16),
    IN p_item VARCHAR(64),
    IN p_input_value VARCHAR(255),
    IN p_active_setup_job_id VARCHAR(64),
    IN p_work_center_name VARCHAR(64),
    IN p_requester_employee_number VARCHAR(32),
    IN p_requester_employee_name VARCHAR(128),
    IN p_status VARCHAR(32),
    IN p_requested_utc DATETIME,
    IN p_target_time_utc DATETIME,
    IN p_is_overdue TINYINT,
    IN p_assigned_material_handler VARCHAR(128),
    IN p_cancellation_reason VARCHAR(255),
    IN p_note VARCHAR(500),
    IN p_answers_json JSON,
    IN p_is_generic TINYINT,
    IN p_description VARCHAR(500),
    IN p_accepted_warnings_json JSON,
    IN p_provenance_work_order VARCHAR(64)
)
INSERT INTO waitlist_requests_queue (
    public_id,
    building,
    work_center,
    category,
    item,
    input_value,
    answers_json,
    is_generic,
    description,
    accepted_warnings_json,
    active_setup_job_id,
    provenance_work_order,
    work_center_name,
    requester_employee_number,
    requester_employee_name,
    status,
    requested_utc,
    target_time_utc,
    is_overdue,
    assigned_material_handler,
    cancellation_reason,
    note,
    created_utc,
    updated_utc
)
VALUES (
    TRIM(p_public_id),
    TRIM(p_building),
    TRIM(p_work_center),
    TRIM(p_category),
    TRIM(p_item),
    NULLIF(TRIM(COALESCE(p_input_value, '')) COLLATE utf8mb4_unicode_ci, ''),
    p_answers_json,
    IF(p_is_generic = 1, 1, 0),
    NULLIF(TRIM(COALESCE(p_description, '')) COLLATE utf8mb4_unicode_ci, ''),
    p_accepted_warnings_json,
    NULLIF(TRIM(COALESCE(p_active_setup_job_id, '')) COLLATE utf8mb4_unicode_ci, ''),
    NULLIF(TRIM(COALESCE(p_provenance_work_order, '')) COLLATE utf8mb4_unicode_ci, ''),
    TRIM(p_work_center_name),
    TRIM(p_requester_employee_number),
    TRIM(p_requester_employee_name),
    COALESCE(NULLIF(TRIM(COALESCE(p_status, '')) COLLATE utf8mb4_unicode_ci, ''), 'Pending'),
    COALESCE(p_requested_utc, UTC_TIMESTAMP()),
    p_target_time_utc,
    COALESCE(p_is_overdue, 0),
    NULLIF(TRIM(COALESCE(p_assigned_material_handler, '')) COLLATE utf8mb4_unicode_ci, ''),
    NULLIF(TRIM(COALESCE(p_cancellation_reason, '')) COLLATE utf8mb4_unicode_ci, ''),
    NULLIF(TRIM(COALESCE(p_note, '')) COLLATE utf8mb4_unicode_ci, ''),
    UTC_TIMESTAMP(),
    UTC_TIMESTAMP()
);

-- Create procedure: sp_waitlist_request_item_allotted_minutes_update
-- Engine: MySQL 5.7
-- Purpose: Write the configured allotment for one Item. This is the ONLY writer of a configured allotment:
--          the observed average is display data, and it is never written back as though it were configured
--          (FR-018, FR-019).
-- Contract: specs/004-unified-card-item-picker/contracts/item-configuration.md section 3.
--   p_item            the Item code whose allotment is being set.
--   p_allotted_minutes the configured minutes. A non-NULL value is clamped here to 1..1440 as well as in the
--                     caller (UrgencySettingsService.SetMaxAllottedAsync clamps to the same range). A NULL
--                     value clears the configured figure, so the Item falls back to the labelled 15-minute
--                     default rather than to a stale number.
--   p_updated_by_user_id the auditing column this table's row carries, matching the repo's other update
--                     procedures.
-- Returns the affected-row count through the caller's non-query seam, so a caller can tell an Item that does
-- not exist (0 rows) from one that does.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_request_item_allotted_minutes_update;

CREATE PROCEDURE sp_waitlist_request_item_allotted_minutes_update(
    IN p_item VARCHAR(64),
    IN p_allotted_minutes INT,
    IN p_updated_by_user_id BIGINT
)
UPDATE waitlist_request_item_configs
SET allotted_minutes = CASE
        WHEN p_allotted_minutes IS NULL THEN NULL
        ELSE LEAST(GREATEST(p_allotted_minutes, 1), 1440)
    END,
    updated_by_user_id = p_updated_by_user_id,
    updated_utc = UTC_TIMESTAMP()
WHERE item = TRIM(COALESCE(p_item, ''));

-- Create procedure: sp_waitlist_request_item_configs_get
-- Engine: MySQL 5.7
-- Purpose: Return one row per configured Item: the behaviour the application reads once, as the wizard's
--          Item step is entered (never per keystroke and never per row render).
-- Contract: specs/004-unified-card-item-picker/contracts/item-configuration.md section 2.
--           No parameters. Every column of waitlist_request_item_configs except id, and except the audit
--           column updated_by_user_id, which is not part of the read contract.
--           detail_fields_json and options_json are returned as JSON strings and parsed by the application:
--           the schema targets MySQL 5.7, where JSON_TABLE is unavailable.
--           A row whose item is not in the code catalog is dropped by the application, not here, because the
--           catalog lives in code.
-- Read-only: this procedure writes nothing and must not be reused to write anything.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_request_item_configs_get;

CREATE PROCEDURE sp_waitlist_request_item_configs_get()
SELECT
    public_id,
    item,
    category,
    control_flow,
    requires_answer,
    answer_value_type,
    prompt_text,
    min_length,
    max_length,
    options_json,
    detail_fields_json,
    allotted_minutes
FROM waitlist_request_item_configs
ORDER BY item ASC;

-- Create procedure: sp_waitlist_request_item_observed_average_get
-- Engine: MySQL 5.7
-- Purpose: Per Item, how long its completed requests actually took. This is the observed half of the pair a
--          screen shows beside the configured allotment, and it is derived and never stored (FR-019).
-- Contract: specs/004-unified-card-item-picker/contracts/item-configuration.md section 4.
--   item                    the Item code.
--   completed_request_count  how many of that Item's requests completed.
--   average_seconds         the mean of completed_utc - accepted_utc over those requests.
-- The rules, and why each is written the way it is:
--   * Completed requests only. The stored status vocabulary is unchanged (FR-032), so this filters on the
--     existing 'Completed' value and adds no status.
--   * A request missing either endpoint is excluded; the average never treats a missing timestamp as zero.
--   * released_utc is deliberately NOT read. A request that was released and later completed is one row with
--     one accepted -> completed pair, so it contributes exactly once. Reading released_utc as a second
--     interval is how such a request would be counted twice, which is why it is absent here.
--   * No time window. The average covers all of an Item's completed requests.
--   * An Item with no completed request yields no row, so the screen shows the configured minutes alone
--     rather than a fabricated zero (FR-026).
-- Read-only: this procedure writes nothing, and the observed value never reaches
-- sp_waitlist_request_item_allotted_minutes_update (FR-018).

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_request_item_observed_average_get;

CREATE PROCEDURE sp_waitlist_request_item_observed_average_get()
SELECT
    q.item,
    COUNT(*) AS completed_request_count,
    AVG(TIMESTAMPDIFF(SECOND, q.accepted_utc, q.completed_utc)) AS average_seconds
FROM waitlist_requests_queue q
WHERE q.status = 'Completed'
  AND q.accepted_utc IS NOT NULL
  AND q.completed_utc IS NOT NULL
GROUP BY q.item
ORDER BY q.item ASC;

-- Create procedure: sp_waitlist_request_list
-- Engine: MySQL 5.7
-- Re-keyed by specs/004-unified-card-item-picker: the list carries each request's Category and Item, which is
-- what the one card shape is built from, and no longer carries a request type or a subtype (FR-004).
-- Extended by specs/012-waitlist-card-layout (FR-073): every row now also carries the handler's reported
-- condition and the request's answers, because the card states the condition and restores the answers from the
-- list it already reads, rather than issuing a second read per row.
-- Extended for FR-022: every row now also carries the material handler's display name, because the card names
-- the people on a request and a person is named by name, never by the employee number the queue stores.
-- Extended by specs/016-generic-wc-request-foundation: every row now also carries `is_generic`, `description` and
-- `accepted_warnings_json`, so one read gives the board everything a generic card draws and no per-row second read
-- is needed (research R10).
-- Extended for waitlist.resolved_retention_days: `p_include_resolved = 1` now answers only the requests that
-- resolved at or after `p_resolved_since`, instead of every resolved request the store has ever held. A resolved
-- request inside the window is returned, so "my requests" can show a finished request and a detail page can still
-- be reached by id after a refresh; one older than the window is dropped from this read while remaining in the
-- queue, never purged. The board's own open-only rule is unaffected: it filters to Pending and Accepted after the
-- read. The caller computes the instant from the configured window (ResolvedRetentionFilter.RetentionCutoff) so the
-- number of days has one owner; a NULL instant means "no window", which is what a caller that genuinely wants the
-- whole history passes.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_request_list;

-- last_message_utc is the newest NoteUpdated entry written by a person, and it is what the card's
-- new-message marker compares against. The request's own updated_utc cannot serve that purpose: it moves
-- for every lifecycle change, so a system event (created, accepted, completed, canceled) would raise the
-- marker as if somebody had sent a message. Entries with no actor are system writes and are excluded.
CREATE PROCEDURE sp_waitlist_request_list(
    IN p_building VARCHAR(64),
    IN p_include_resolved TINYINT,
    IN p_resolved_since DATETIME
)
SELECT
    q.id,
    q.public_id,
    q.building,
    q.work_center,
    q.category,
    q.item,
    q.input_value,
    q.handler_status,
    q.answers_json,
    q.is_generic,
    q.description,
    q.accepted_warnings_json,
    q.active_setup_job_id,
    q.provenance_work_order,
    q.work_center_name,
    q.requester_employee_number,
    q.requester_employee_name,
    q.status,
    q.requested_utc,
    q.target_time_utc,
    q.is_overdue,
    q.assigned_material_handler,
    -- The handler's display name. The queue column beside this one holds the handler's employee *number*,
    -- because that number is what every handler authorization compares; the name a person reads instead comes
    -- from the entry the handler themselves wrote, which carries both. Matching the name to the current
    -- handler's own number is what keeps it honest: a later entry by somebody else - a requester cancelling a
    -- request they no longer need, say - can never name the wrong person.
    (SELECT a.actor_employee_name
       FROM waitlist_requests_audit a
      WHERE a.request_public_id = q.public_id
        AND a.actor_employee_name IS NOT NULL
        AND a.actor_employee_number = q.assigned_material_handler
      ORDER BY a.occurred_utc DESC
      LIMIT 1) AS assigned_material_handler_name,
    q.cancellation_reason,
    q.canceled_utc,
    q.canceled_by_employee_number,
    q.note,
    q.accepted_utc,
    q.completed_utc,
    q.released_utc,
    q.created_utc,
    q.updated_utc,
    (SELECT MAX(a.occurred_utc)
       FROM waitlist_requests_audit a
      WHERE a.request_public_id = q.public_id
        AND a.event_type = 'NoteUpdated'
        AND a.actor_employee_number IS NOT NULL) AS last_message_utc
FROM waitlist_requests_queue q
WHERE (p_building IS NULL OR TRIM(p_building) = '' OR q.building = TRIM(p_building))
  AND (
        q.status IN ('Pending', 'Accepted')
        -- A resolved request is returned only while it is inside the retention window, so "my requests" can show
        -- recently finished work without the read growing without limit. Canceled rows are not resolved ones: they
        -- carry no completed_utc and this read has never returned them.
        OR (p_include_resolved = 1
            AND q.completed_utc IS NOT NULL
            AND (p_resolved_since IS NULL OR q.completed_utc >= p_resolved_since))
      )
ORDER BY q.requested_utc ASC;

-- Create procedure: sp_waitlist_request_status_update
-- Engine: MySQL 5.7
-- The transition is CONDITIONAL on the state the caller read (FR-043). Two handlers acting on the same request
-- at the same moment must produce exactly one outcome: the second handler's accept matches no row, the update
-- reports zero affected rows, and the caller is told rather than shown a success it did not get. Matching on
-- public_id alone is what let a second accept overwrite the first handler's assignment.
-- p_expected_status is the state the caller saw. An absent or empty value keeps the unconditional behaviour for
-- a caller that genuinely has no state to guard on.
-- The handler's condition does not outlive the assignment it was reported against: whenever the incoming assignee
-- is empty, the condition is cleared with it. Returning a job to the open pool (Give back) clears the assignee,
-- so it clears the condition too, and the card reads the lifecycle word again -- Waiting -- rather than showing
-- the condition the previous handler left on a job nobody holds (FR-106).
--
-- The clear is keyed on the PARAMETER and not on the assigned_material_handler COLUMN on purpose. A single-table
-- UPDATE evaluates its SET list left to right, so an expression that named the column would read the value this
-- same statement had just written -- which is NULL for every transition, because releasing always clears it -- and
-- would clear the condition on Accept as well as on Give back.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_request_status_update;

CREATE PROCEDURE sp_waitlist_request_status_update(
    IN p_public_id CHAR(36),
    IN p_status VARCHAR(32),
    IN p_assigned_material_handler VARCHAR(128),
    IN p_cancellation_reason VARCHAR(255),
    IN p_canceled_by_employee_number VARCHAR(32),
    IN p_note VARCHAR(500),
    IN p_expected_status VARCHAR(32)
)
UPDATE waitlist_requests_queue
SET status = TRIM(p_status),
    assigned_material_handler = NULLIF(TRIM(COALESCE(p_assigned_material_handler, '')) COLLATE utf8mb4_unicode_ci, ''),
    handler_status = CASE
        WHEN NULLIF(TRIM(COALESCE(p_assigned_material_handler, '')) COLLATE utf8mb4_unicode_ci, '') IS NULL
            THEN NULL
        ELSE handler_status
    END,
    note = COALESCE(NULLIF(TRIM(COALESCE(p_note, '')) COLLATE utf8mb4_unicode_ci, ''), note),
    accepted_utc = CASE
        WHEN UPPER(TRIM(p_status)) = 'ACCEPTED'
            THEN COALESCE(accepted_utc, UTC_TIMESTAMP())
        ELSE accepted_utc
    END,
    completed_utc = CASE
        WHEN UPPER(TRIM(p_status)) = 'COMPLETED'
            THEN COALESCE(completed_utc, UTC_TIMESTAMP())
        ELSE completed_utc
    END,
    released_utc = CASE
        WHEN UPPER(TRIM(p_status)) = 'PENDING'
            THEN COALESCE(released_utc, UTC_TIMESTAMP())
        ELSE released_utc
    END,
    cancellation_reason = CASE
        WHEN UPPER(TRIM(p_status)) = 'CANCELED'
            THEN NULLIF(TRIM(COALESCE(p_cancellation_reason, '')) COLLATE utf8mb4_unicode_ci, '')
        ELSE NULL
    END,
    canceled_utc = CASE
        WHEN UPPER(TRIM(p_status)) = 'CANCELED'
            THEN COALESCE(canceled_utc, UTC_TIMESTAMP())
        ELSE NULL
    END,
    canceled_by_employee_number = CASE
        WHEN UPPER(TRIM(p_status)) = 'CANCELED'
            THEN NULLIF(TRIM(COALESCE(p_canceled_by_employee_number, '')) COLLATE utf8mb4_unicode_ci, '')
        ELSE NULL
    END,
    updated_utc = UTC_TIMESTAMP()
WHERE public_id = p_public_id
  AND (
      NULLIF(TRIM(COALESCE(p_expected_status, '')), '') IS NULL
      OR UPPER(TRIM(status)) = UPPER(TRIM(p_expected_status) COLLATE utf8mb4_unicode_ci)
  );

-- Stored Procedure: sp_waitlist_lugger_locations_list
-- Engine: MySQL 5.7
-- Feature: 013-lugger-location-config (task T012)
--
-- Purpose: read every named lugger the Material Handler Lead maintains, in the order the set is displayed, so the
--          settings page, the summary and the notice all draw the same list from one call (FR-001).
--
-- Contract:
--   IN  none
--
--   OUT id, public_id, lugger_name, status, status_reason, display_position, created_utc, updated_utc
--       one row per lugger that exists, ordered by display_position ascending then lugger_name ascending.
--
-- Guarantee:
--   A removed lugger has no row, because removal deletes it (research D3). status is always one of the four pinned
--   strings, and status_reason is null except where the lugger is Do Not Use. display_position is what the caller
--   orders by; the second key is only a tie-break, so two luggers written at one position still come back in a
--   stable order.
--
--   This is a read. It opens no transaction, writes nothing and appends no change row.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_lugger_locations_list;

CREATE PROCEDURE sp_waitlist_lugger_locations_list()
SELECT
    id,
    public_id,
    lugger_name,
    status,
    status_reason,
    display_position,
    created_utc,
    updated_utc
FROM waitlist_lugger_locations
ORDER BY
    display_position ASC,
    lugger_name ASC;

-- Stored Procedure: sp_waitlist_lugger_locations_insert
-- Engine: MySQL 5.7
-- Feature: 013-lugger-location-config (task T013)
--
-- Purpose: add one named lugger to the set, at the place in the display order the lead asked for, and record
--          that it was added (FR-003, FR-004, FR-032).
--
-- Contract:
--   IN  p_lugger_name            VARCHAR(64)   the name the lead typed
--       p_display_position       INT           where it sits in the display order
--       p_actor_employee_number  VARCHAR(32)   who added it
--       p_actor_employee_name    VARCHAR(128)  the same person's name
--
--   OUT one row, one column: affected_rows, which is 1 on a successful add.
--
-- Guarantee: the name is trimmed and a blank one is refused. A name another lugger already holds is refused,
--            compared without regard to case by the table's utf8mb4_unicode_ci collation, and the refusal is a
--            plain sentence rather than the engine's duplicate-key error. The lugger is written as `Backup`
--            with a null reason, because it holds no dump point until a scrap type's order makes it one
--            (FR-013). Every existing row at or after the requested position is shifted up by one in the same
--            transaction, so the display order stays distinct and contiguous (FR-001). One `lugger_added`
--            change row is written with both scrap-type columns null and the actor on it (FR-032).
--
-- A refused add writes nothing at all: the refusal raises before the insert, the handler rolls the
-- transaction back, and the caller sees the sentence rather than a half-written set.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_lugger_locations_insert;

-- DELIMITER because this body is compound; see the note in
-- sp_auth_temporary_credential_attempt_record/create.sql.
DELIMITER $$

CREATE PROCEDURE sp_waitlist_lugger_locations_insert(
    IN p_lugger_name VARCHAR(64),
    IN p_display_position INT,
    IN p_actor_employee_number VARCHAR(32),
    IN p_actor_employee_name VARCHAR(128)
)
BEGIN
    DECLARE v_lugger_name VARCHAR(64) DEFAULT '';
    DECLARE v_display_position INT DEFAULT 0;
    DECLARE v_highest_position INT DEFAULT 0;
    DECLARE v_name_taken INT DEFAULT 0;
    DECLARE v_lugger_id BIGINT DEFAULT NULL;
    DECLARE v_affected INT DEFAULT 0;
    DECLARE v_refusal VARCHAR(255) DEFAULT '';

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    -- The unique key is caught as well as checked below, so a name that slips past the check between the two
    -- statements is answered with the same plain sentence instead of a bare 1062 reaching the caller (FR-004).
    DECLARE EXIT HANDLER FOR 1062
    BEGIN
        ROLLBACK;
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'A lugger with that name already exists. Choose a different name.';
    END;

    SET v_lugger_name = TRIM(COALESCE(p_lugger_name, ''));

    START TRANSACTION;

    IF v_lugger_name = '' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'A lugger needs a name before it can be added.';
    END IF;

    -- Case-insensitive by the column collation, which is exactly the rule the unique key enforces (FR-004).
    SELECT COUNT(*)
    INTO v_name_taken
    FROM waitlist_lugger_locations l
    WHERE l.lugger_name = v_lugger_name;

    IF v_name_taken > 0 THEN
        SET v_refusal = CONCAT('A lugger called ', v_lugger_name, ' already exists. Choose a different name.');
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = v_refusal;
    END IF;

    SELECT COALESCE(MAX(l.display_position), 0)
    INTO v_highest_position
    FROM waitlist_lugger_locations l;

    -- A position past the end is clamped to the end, otherwise "contiguous" would be broken by the call itself.
    SET v_display_position = IFNULL(p_display_position, 0);
    IF v_display_position < 1 THEN
        SET v_display_position = 1;
    END IF;
    IF v_display_position > v_highest_position + 1 THEN
        SET v_display_position = v_highest_position + 1;
    END IF;

    -- `updated_utc` is deliberately left alone: a shifted row's content did not change, only its place, and
    -- nothing in the change log records a move.
    UPDATE waitlist_lugger_locations l
    SET l.display_position = l.display_position + 1
    WHERE l.display_position >= v_display_position;

    INSERT INTO waitlist_lugger_locations (
        public_id,
        lugger_name,
        status,
        status_reason,
        display_position,
        created_utc,
        updated_utc
    )
    VALUES (
        UUID(),
        v_lugger_name,
        'Backup',
        NULL,
        v_display_position,
        UTC_TIMESTAMP(),
        UTC_TIMESTAMP()
    );

    SET v_affected = ROW_COUNT();
    SET v_lugger_id = LAST_INSERT_ID();

    INSERT INTO waitlist_lugger_arrangement_changes (
        public_id,
        change_kind,
        lugger_id,
        lugger_name,
        scrap_type,
        scrap_type_key,
        previous_value,
        new_value,
        change_reason,
        changed_by_employee_number,
        changed_by_employee_name,
        changed_utc
    )
    VALUES (
        UUID(),
        'lugger_added',
        v_lugger_id,
        v_lugger_name,
        NULL,
        NULL,
        NULL,
        v_lugger_name,
        NULL,
        p_actor_employee_number,
        p_actor_employee_name,
        UTC_TIMESTAMP()
    );

    COMMIT;

    SELECT v_affected AS affected_rows;
END$$

DELIMITER ;

-- Stored Procedure: sp_waitlist_lugger_locations_rename
-- Engine: MySQL 5.7
-- Feature: 013-lugger-location-config (task T014)
--
-- Purpose: rename one lugger, refusing a blank name and a name another lugger already holds, and record the
--          rename against every scrap type the lugger takes so the in-application notice can name both what it
--          was called and what it is called now (FR-003, FR-004, FR-035).
--
-- Contract:
--   IN  p_lugger_public_id        CHAR(36)     the lugger to rename
--   IN  p_lugger_name             VARCHAR(64)  the new name
--   IN  p_actor_employee_number   VARCHAR(32)  who renamed it
--   IN  p_actor_employee_name     VARCHAR(128) the same person's name
--
--   OUT affected_rows             0 when the public id matches no lugger, 1 when it does.
--
-- Guarantee: the name is trimmed before it is judged, so a name of spaces is refused like an empty one. The
--            duplicate test runs under the same case-insensitive collation as the unique key, so `door 7 lugger`
--            is refused beside `Door 7 Lugger`, and a lugger renamed to the name it already holds is not a clash.
--            A rename writes one `lugger_renamed` change row per affected scrap type, each naming the old name in
--            previous_value and the new name in new_value, so the notice names both (FR-035). A lugger that takes
--            no scrap type writes one row with both scrap-type columns null. The unique key is still the last
--            word: a concurrent insert that beats the duplicate test is reported as a plain refusal rather than
--            escaping as a bare 1062.
--
-- One clock for the whole call: v_now_utc is read once, so the updated row and its change rows share one
-- timestamp.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_lugger_locations_rename;

-- DELIMITER because this body is compound; see the note in
-- sp_auth_temporary_credential_attempt_record/create.sql.
DELIMITER $$

CREATE PROCEDURE sp_waitlist_lugger_locations_rename(
    IN p_lugger_public_id CHAR(36),
    IN p_lugger_name VARCHAR(64),
    IN p_actor_employee_number VARCHAR(32),
    IN p_actor_employee_name VARCHAR(128)
)
BEGIN
    DECLARE v_lugger_id BIGINT DEFAULT NULL;
    DECLARE v_old_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_new_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_name_holder_id BIGINT DEFAULT NULL;
    DECLARE v_affected INT DEFAULT 0;
    DECLARE v_now_utc DATETIME DEFAULT NULL;

    -- Declared ahead of the general handler so a concurrent insert that slips past the duplicate test is
    -- reported as a sentence rather than escaping as a bare 1062.
    DECLARE CONTINUE HANDLER FOR 1062
    BEGIN
        ROLLBACK;
        SIGNAL SQLSTATE '45000'
            SET MESSAGE_TEXT = 'Another lugger already has that name.';
    END;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    SET v_new_name = TRIM(p_lugger_name);

    IF v_new_name IS NULL OR v_new_name = '' THEN
        SIGNAL SQLSTATE '45000'
            SET MESSAGE_TEXT = 'A lugger needs a name.';
    END IF;

    START TRANSACTION;

    SET v_now_utc = UTC_TIMESTAMP();

    SELECT
        l.id,
        l.lugger_name
    INTO v_lugger_id,
    v_old_name
    FROM
        waitlist_lugger_locations AS l
    WHERE
        l.public_id = TRIM(p_lugger_public_id)
    FOR UPDATE;

    IF v_lugger_id IS NOT NULL AND BINARY v_new_name <> BINARY v_old_name THEN
        SELECT
            l.id
        INTO v_name_holder_id
        FROM
            waitlist_lugger_locations AS l
        WHERE
            l.lugger_name = v_new_name
            AND l.id <> v_lugger_id
        LIMIT 1;

        IF v_name_holder_id IS NOT NULL THEN
            SIGNAL SQLSTATE '45000'
                SET MESSAGE_TEXT = 'Another lugger already has that name.';
        END IF;

        INSERT INTO waitlist_lugger_arrangement_changes (
            public_id,
            change_kind,
            lugger_id,
            lugger_name,
            scrap_type,
            scrap_type_key,
            previous_value,
            new_value,
            change_reason,
            changed_by_employee_number,
            changed_by_employee_name,
            changed_utc
        )
        SELECT
            UUID(),
            'lugger_renamed',
            v_lugger_id,
            v_new_name,
            a.scrap_type,
            a.scrap_type_key,
            v_old_name,
            v_new_name,
            NULL,
            TRIM(p_actor_employee_number),
            TRIM(p_actor_employee_name),
            v_now_utc
        FROM
            waitlist_lugger_scrap_assignments AS a
        WHERE
            a.lugger_id = v_lugger_id
        ORDER BY
            a.scrap_type_key ASC,
            a.sort_position ASC;

        IF ROW_COUNT() = 0 THEN
            INSERT INTO waitlist_lugger_arrangement_changes (
                public_id,
                change_kind,
                lugger_id,
                lugger_name,
                scrap_type,
                scrap_type_key,
                previous_value,
                new_value,
                change_reason,
                changed_by_employee_number,
                changed_by_employee_name,
                changed_utc
            )
            VALUES (
                UUID(),
                'lugger_renamed',
                v_lugger_id,
                v_new_name,
                NULL,
                NULL,
                v_old_name,
                v_new_name,
                NULL,
                TRIM(p_actor_employee_number),
                TRIM(p_actor_employee_name),
                v_now_utc
            );
        END IF;

        UPDATE waitlist_lugger_locations
        SET
            lugger_name = v_new_name,
            updated_utc = v_now_utc
        WHERE
            id = v_lugger_id;

        SET v_affected = ROW_COUNT();
    ELSEIF v_lugger_id IS NOT NULL THEN
        -- The lugger already holds this exact name. The call succeeds and changes nothing: a change row
        -- reading `renamed from X to X` would tell the reader nothing (FR-035).
        SET v_affected = 1;
    END IF;

    COMMIT;

    SELECT v_affected AS affected_rows;
END$$

DELIMITER ;

-- Stored Procedure: sp_waitlist_lugger_locations_delete
-- Engine: MySQL 5.7
-- Feature: 013-lugger-location-config (task T015)
--
-- Purpose: remove one named lugger from the plant's set and leave every scrap type it served in a state the cards
--          and the editor can draw: no assignment pointing at a lugger that no longer exists, and each affected
--          scrap type still holding exactly one dump point whenever a usable lugger remains (FR-003, FR-005,
--          FR-026, FR-032).
--
-- Contract:
--   IN  p_lugger_public_id      CHAR(36)      the lugger to remove
--   IN  p_actor_employee_number VARCHAR(32)   who removed it
--   IN  p_actor_employee_name   VARCHAR(128)  the same person's name, so the notice reads without a join
--
--   OUT affected_rows INT  1 when a lugger was removed, 0 when the id matches no lugger. The result set is the
--       contract: ExecuteNonQueryAsync cannot report a count through a transaction, so the procedure answers with
--       one column named affected_rows as its last statement.
--
-- Guarantee:
--   * The lugger's name and the scrap types it takes are read BEFORE the delete, in the same transaction. A scrap
--     type whose only lugger was this one keeps no assignment row afterwards, so its key would otherwise be
--     unrecoverable and it could be neither re-derived nor recorded.
--   * The delete is the removal (research D3). The foreign key's ON DELETE CASCADE takes every assignment with it,
--     so no assignment survives the delete and none can point at a lugger that no longer exists (FR-005).
--   * Each affected scrap type is re-derived inside the same transaction, and its assignment rows are held with
--     SELECT ... FOR UPDATE for the whole of that derivation, so two leads changing the same scrap type at the
--     same moment produce one outcome rather than a half-moved arrangement.
--
--   The dump point rule, applied to one scrap type key K inside this transaction:
--     1. read K's assignment rows joined to their luggers, ordered by sort_position then lugger_name, FOR UPDATE;
--     2. renumber them contiguously from 1 so every usable lugger (Available or Backup) comes before every
--        blocked one (Full or Do Not Use), preserving each group's relative order, and update only the rows whose
--        position actually moved;
--     3. keep the existing holder when its lugger is usable, otherwise give the role to the first usable lugger in
--        the new order, otherwise leave it with nobody;
--     4. set is_dump_point on exactly that row and clear it on every other row of K;
--     5. when the holder changed, including when it changed to nobody, write one dump_point_promoted row naming
--        the lugger that held it and the one that holds it now, with a null new_value when none can receive.
--
--   * One `lugger_removed` change row is written per affected scrap type. It carries the removed name in
--     previous_value, the scrap type as spelled at the time, and a null new_value, and its lugger_id is null
--     because the lugger it names is gone. That is what keeps the notice able to say what was removed (FR-032).
--   * A lugger that took no scrap type still records one `lugger_removed` row, with both scrap_type columns null,
--     exactly as a rename of an unassigned lugger does. Without it, removing a lugger nothing was using would
--     leave no trace at all.
--   * A `dump_point_promoted` row is written wherever another lugger took the role. When the removed lugger held
--     it, previous_value names the removed lugger even though its row is already deleted, because that is the
--     lugger the handler was told about.
--   * A scrap type that loses its last lugger keeps no assignment and no dump point; its cards draw no lugger
--     cell until the lead assigns one (FR-026). The procedure never invents a replacement lugger.
--   * The change table is append only here: nothing updates or deletes a change row, and the rows survive the
--     lugger they describe.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_lugger_locations_delete;

-- DELIMITER because this body is compound; see the note in
-- sp_auth_temporary_credential_attempt_record/create.sql.
DELIMITER $$

CREATE PROCEDURE sp_waitlist_lugger_locations_delete(
    IN p_lugger_public_id CHAR(36),
    IN p_actor_employee_number VARCHAR(32),
    IN p_actor_employee_name VARCHAR(128)
)
BEGIN
    DECLARE v_lugger_id BIGINT DEFAULT NULL;
    DECLARE v_lugger_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_affected INT DEFAULT 0;

    DECLARE v_type_total INT DEFAULT 0;
    DECLARE v_type_index INT DEFAULT 0;
    DECLARE v_key VARCHAR(128) DEFAULT '';
    DECLARE v_spelling VARCHAR(128) DEFAULT '';
    DECLARE v_was_dump_point TINYINT(1) DEFAULT 0;

    DECLARE v_row_total INT DEFAULT 0;
    DECLARE v_usable_total INT DEFAULT 0;
    DECLARE v_row_index INT DEFAULT 0;
    DECLARE v_usable_seen INT DEFAULT 0;
    DECLARE v_blocked_seen INT DEFAULT 0;
    DECLARE v_arranged_position INT DEFAULT 0;
    DECLARE v_assignment_id BIGINT DEFAULT NULL;
    DECLARE v_assignment_name VARCHAR(64) DEFAULT '';
    DECLARE v_assignment_status VARCHAR(16) DEFAULT '';
    DECLARE v_assignment_position INT DEFAULT 0;
    DECLARE v_assignment_is_dump_point TINYINT(1) DEFAULT 0;
    DECLARE v_assignment_usable TINYINT(1) DEFAULT 0;

    DECLARE v_holder_id BIGINT DEFAULT NULL;
    DECLARE v_holder_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_holder_usable TINYINT(1) DEFAULT 0;
    DECLARE v_first_usable_id BIGINT DEFAULT NULL;
    DECLARE v_first_usable_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_target_id BIGINT DEFAULT NULL;
    DECLARE v_target_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_previous_name VARCHAR(255) DEFAULT NULL;
    DECLARE v_change_lugger_name VARCHAR(64) DEFAULT NULL;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    -- Two session-scoped staging tables, created before the transaction opens so their DDL never sits inside it.
    -- The first holds the scrap types read before the delete; the second holds one scrap type's new order, because
    -- the renumbering cannot be applied while the rows are still being read in sort_position order.
    DROP TEMPORARY TABLE IF EXISTS tmp_sp_lugger_locations_delete_types;
    CREATE TEMPORARY TABLE tmp_sp_lugger_locations_delete_types (
        scrap_type_key VARCHAR(128) NOT NULL,
        scrap_type VARCHAR(128) NOT NULL,
        is_previous_dump_point TINYINT(1) NOT NULL,
        PRIMARY KEY (scrap_type_key)
    ) ENGINE = InnoDB;

    DROP TEMPORARY TABLE IF EXISTS tmp_sp_lugger_locations_delete_order;
    CREATE TEMPORARY TABLE tmp_sp_lugger_locations_delete_order (
        seq INT NOT NULL,
        assignment_id BIGINT NOT NULL,
        arranged_position INT NOT NULL,
        PRIMARY KEY (seq)
    ) ENGINE = InnoDB;

    START TRANSACTION;

    SELECT id, lugger_name
      INTO v_lugger_id, v_lugger_name
      FROM waitlist_lugger_locations
     WHERE public_id = p_lugger_public_id
     FOR UPDATE;

    IF v_lugger_id IS NOT NULL THEN
        INSERT INTO tmp_sp_lugger_locations_delete_types (scrap_type_key, scrap_type, is_previous_dump_point)
        SELECT a.scrap_type_key, MIN(a.scrap_type), MAX(a.is_dump_point)
          FROM waitlist_lugger_scrap_assignments AS a
         WHERE a.lugger_id = v_lugger_id
         GROUP BY a.scrap_type_key;

        DELETE FROM waitlist_lugger_locations
         WHERE id = v_lugger_id;

        SET v_affected = ROW_COUNT();
    END IF;

    IF v_affected > 0 THEN
        SELECT COUNT(*)
          INTO v_type_total
          FROM tmp_sp_lugger_locations_delete_types;

        SET v_type_index = 0;

        WHILE v_type_index < v_type_total DO
            SELECT scrap_type_key, scrap_type, is_previous_dump_point
              INTO v_key, v_spelling, v_was_dump_point
              FROM tmp_sp_lugger_locations_delete_types
             ORDER BY scrap_type_key
             LIMIT v_type_index, 1;

            -- Step 1: hold every remaining assignment row of this scrap type for the whole derivation.
            DELETE FROM tmp_sp_lugger_locations_delete_order;

            SELECT COUNT(*)
              INTO v_row_total
              FROM waitlist_lugger_scrap_assignments AS a
              JOIN waitlist_lugger_locations AS l ON l.id = a.lugger_id
             WHERE a.scrap_type_key = v_key
             FOR UPDATE;

            SELECT COUNT(*)
              INTO v_usable_total
              FROM waitlist_lugger_scrap_assignments AS a
              JOIN waitlist_lugger_locations AS l ON l.id = a.lugger_id
             WHERE a.scrap_type_key = v_key
               AND l.status IN ('Available', 'Backup');

            SET v_row_index = 0;
            SET v_usable_seen = 0;
            SET v_blocked_seen = 0;
            SET v_holder_id = NULL;
            SET v_holder_name = NULL;
            SET v_holder_usable = 0;
            SET v_first_usable_id = NULL;
            SET v_first_usable_name = NULL;

            -- Step 2, first half: read the rows in their current order and compute the new one into the staging
            -- table. Writing sort_position while still reading in sort_position order would make this loop revisit
            -- or skip a row.
            WHILE v_row_index < v_row_total DO
                SELECT a.id, a.is_dump_point, a.sort_position, l.lugger_name, l.status
                  INTO v_assignment_id, v_assignment_is_dump_point, v_assignment_position,
                       v_assignment_name, v_assignment_status
                  FROM waitlist_lugger_scrap_assignments AS a
                  JOIN waitlist_lugger_locations AS l ON l.id = a.lugger_id
                 WHERE a.scrap_type_key = v_key
                 ORDER BY a.sort_position, l.lugger_name
                 LIMIT v_row_index, 1
                 FOR UPDATE;

                SET v_assignment_usable = IF(v_assignment_status IN ('Available', 'Backup'), 1, 0);

                IF v_assignment_usable = 1 THEN
                    SET v_arranged_position = v_usable_seen + 1;
                    SET v_usable_seen = v_usable_seen + 1;
                ELSE
                    SET v_arranged_position = v_usable_total + v_blocked_seen + 1;
                    SET v_blocked_seen = v_blocked_seen + 1;
                END IF;

                INSERT INTO tmp_sp_lugger_locations_delete_order (seq, assignment_id, arranged_position)
                VALUES (v_row_index + 1, v_assignment_id, v_arranged_position);

                IF v_assignment_is_dump_point = 1 THEN
                    SET v_holder_id = v_assignment_id;
                    SET v_holder_name = v_assignment_name;
                    SET v_holder_usable = v_assignment_usable;
                END IF;

                IF v_assignment_usable = 1 AND v_first_usable_id IS NULL THEN
                    SET v_first_usable_id = v_assignment_id;
                    SET v_first_usable_name = v_assignment_name;
                END IF;

                SET v_row_index = v_row_index + 1;
            END WHILE;

            -- Step 2, second half: only the rows whose order actually changed are written.
            UPDATE waitlist_lugger_scrap_assignments AS a
              JOIN tmp_sp_lugger_locations_delete_order AS t ON t.assignment_id = a.id
               SET a.sort_position = t.arranged_position,
                   a.updated_utc = UTC_TIMESTAMP()
             WHERE a.scrap_type_key = v_key
               AND a.sort_position <> t.arranged_position;

            -- Step 3: the current holder keeps the role while its lugger is usable; otherwise the first usable
            -- lugger in the new order takes it; otherwise nobody does.
            IF v_holder_id IS NOT NULL AND v_holder_usable = 1 THEN
                SET v_target_id = v_holder_id;
                SET v_target_name = v_holder_name;
            ELSE
                SET v_target_id = v_first_usable_id;
                SET v_target_name = v_first_usable_name;
            END IF;

            -- Steps 4 and 5.
            IF NOT (v_target_id <=> v_holder_id) THEN
                UPDATE waitlist_lugger_scrap_assignments
                   SET is_dump_point = IF(id = v_target_id, 1, 0)
                 WHERE scrap_type_key = v_key;

                IF v_was_dump_point = 1 THEN
                    SET v_previous_name = v_lugger_name;
                ELSE
                    SET v_previous_name = v_holder_name;
                END IF;

                SET v_change_lugger_name = IFNULL(v_target_name, IFNULL(v_previous_name, v_lugger_name));

                INSERT INTO waitlist_lugger_arrangement_changes (
                    public_id,
                    change_kind,
                    lugger_id,
                    lugger_name,
                    scrap_type,
                    scrap_type_key,
                    previous_value,
                    new_value,
                    change_reason,
                    changed_by_employee_number,
                    changed_by_employee_name,
                    changed_utc
                )
                VALUES (
                    UUID(),
                    'dump_point_promoted',
                    v_target_id,
                    v_change_lugger_name,
                    v_spelling,
                    v_key,
                    v_previous_name,
                    v_target_name,
                    NULL,
                    p_actor_employee_number,
                    p_actor_employee_name,
                    UTC_TIMESTAMP()
                );
            END IF;

            INSERT INTO waitlist_lugger_arrangement_changes (
                public_id,
                change_kind,
                lugger_id,
                lugger_name,
                scrap_type,
                scrap_type_key,
                previous_value,
                new_value,
                change_reason,
                changed_by_employee_number,
                changed_by_employee_name,
                changed_utc
            )
            VALUES (
                UUID(),
                'lugger_removed',
                NULL,
                v_lugger_name,
                v_spelling,
                v_key,
                v_lugger_name,
                NULL,
                NULL,
                p_actor_employee_number,
                p_actor_employee_name,
                UTC_TIMESTAMP()
            );

            SET v_type_index = v_type_index + 1;
        END WHILE;

        IF v_type_total = 0 THEN
            INSERT INTO waitlist_lugger_arrangement_changes (
                public_id,
                change_kind,
                lugger_id,
                lugger_name,
                scrap_type,
                scrap_type_key,
                previous_value,
                new_value,
                change_reason,
                changed_by_employee_number,
                changed_by_employee_name,
                changed_utc
            )
            VALUES (
                UUID(),
                'lugger_removed',
                NULL,
                v_lugger_name,
                NULL,
                NULL,
                v_lugger_name,
                NULL,
                NULL,
                p_actor_employee_number,
                p_actor_employee_name,
                UTC_TIMESTAMP()
            );
        END IF;
    END IF;

    COMMIT;

    DROP TEMPORARY TABLE IF EXISTS tmp_sp_lugger_locations_delete_types;
    DROP TEMPORARY TABLE IF EXISTS tmp_sp_lugger_locations_delete_order;

    SELECT v_affected AS affected_rows;
END$$

DELIMITER ;

-- Stored Procedure: sp_waitlist_lugger_locations_status_set
-- Engine: MySQL 5.7
-- Feature: 013-lugger-location-config (task T016)
--
-- Purpose: apply one lugger's status and leave every scrap type that dumps through it complete, so a lead sets Full,
--          Backup, Available or Do Not Use and never reconciles a dump point by hand (FR-014, FR-021).
--
-- Contract:
--   IN  p_lugger_public_id         CHAR(36)     the lugger whose status is being set
--   IN  p_status                   VARCHAR(16)  one of Available, Backup, Full, Do Not Use
--   IN  p_reason                   VARCHAR(500) the reason, required for Do Not Use and cleared for the others
--   IN  p_actor_employee_number    VARCHAR(32)  who set it
--   IN  p_actor_employee_name      VARCHAR(128) the same person's name
--
--   OUT affected_rows              1 when the lugger was found and its status applied, 0 when the public id matches
--                                  no lugger.
--
-- Guarantee:
--   One transaction. A refusal raises SQLSTATE 45000 and changes nothing: a status outside the four pinned strings is
--   refused, and Do Not Use with a blank or whitespace-only reason is refused. The reason is trimmed and stored only
--   for Do Not Use; for the other three it is written as null (FR-019).
--
--   The scrap types the lugger is assigned to are read BEFORE the status changes, then the status is written, then
--   each of those scrap types is re-derived in the same transaction:
--
--     1. its assignment rows are held with SELECT ... FOR UPDATE for the rest of the transaction, which is what makes
--        two leads changing at the same moment produce one outcome rather than a half-moved arrangement;
--     2. positions are renumbered contiguously 1..n so every usable lugger (Available or Backup) sorts before every
--        blocked one (Full or Do Not Use), each group keeping its relative order, and only rows whose position
--        changed are updated (FR-017);
--     3. the holder is the current is_dump_point row when its lugger is usable, otherwise the first usable lugger in
--        the new order, otherwise nobody — so a lugger that has been emptied does not reclaim the role by itself
--        (FR-013, FR-016, FR-020);
--     4. the flag is set on exactly that row and cleared on every other row of the scrap type, so there are never two
--        dump points and never one that cannot receive while another could.
--
--   It writes one status_changed row per affected scrap type, and one dump_point_promoted row for each scrap type
--   whose role moved, naming the lugger that held it and the lugger that holds it now (null when nobody can
--   receive). A lugger assigned to no scrap type writes a single status_changed row with both scrap-type columns
--   null. Every row carries the actor and one shared UTC timestamp (FR-032).
--
--   The last statement is the affected_rows result set. ExecuteNonQueryAsync cannot report a count through a
--   transaction, so the result set is the contract, not a convenience.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_lugger_locations_status_set;

DELIMITER $$

CREATE PROCEDURE sp_waitlist_lugger_locations_status_set(
    IN p_lugger_public_id CHAR(36),
    IN p_status VARCHAR(16),
    IN p_reason VARCHAR(500),
    IN p_actor_employee_number VARCHAR(32),
    IN p_actor_employee_name VARCHAR(128)
)
BEGIN
    DECLARE v_status VARCHAR(16) DEFAULT NULL;
    DECLARE v_reason VARCHAR(500) DEFAULT NULL;
    DECLARE v_old_status VARCHAR(16) DEFAULT NULL;
    DECLARE v_lugger_id BIGINT DEFAULT NULL;
    DECLARE v_lugger_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_found INT DEFAULT 0;
    DECLARE v_affected INT DEFAULT 0;
    DECLARE v_now DATETIME DEFAULT NULL;

    DECLARE v_key VARCHAR(128) DEFAULT NULL;
    DECLARE v_scrap_type VARCHAR(128) DEFAULT NULL;
    DECLARE v_affected_types INT DEFAULT 0;

    DECLARE v_row_count INT DEFAULT 0;
    DECLARE v_usable_count INT DEFAULT 0;
    DECLARE v_usable_seen INT DEFAULT 0;
    DECLARE v_blocked_seen INT DEFAULT 0;
    DECLARE v_arranged_position INT DEFAULT 0;
    DECLARE v_row_id BIGINT DEFAULT NULL;
    DECLARE v_row_position INT DEFAULT 0;
    DECLARE v_row_usable TINYINT DEFAULT 0;
    DECLARE v_row_is_dump_point TINYINT DEFAULT 0;
    DECLARE v_row_name VARCHAR(64) DEFAULT NULL;

    DECLARE v_current_holder_id BIGINT DEFAULT NULL;
    DECLARE v_current_holder_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_current_holder_usable TINYINT DEFAULT 0;
    DECLARE v_first_usable_id BIGINT DEFAULT NULL;
    DECLARE v_first_usable_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_prev_holder_id BIGINT DEFAULT NULL;
    DECLARE v_prev_holder_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_next_holder_id BIGINT DEFAULT NULL;
    DECLARE v_next_holder_name VARCHAR(64) DEFAULT NULL;

    DECLARE v_done TINYINT DEFAULT 0;

    DECLARE cur_affected_types CURSOR FOR
        SELECT t.scrap_type, t.scrap_type_key
        FROM tmp_affected_lugger_types AS t
        ORDER BY t.scrap_type_key ASC;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    DECLARE CONTINUE HANDLER FOR NOT FOUND SET v_done = 1;

    -- Refusals are decided before any write opens, so a rejected call leaves the arrangement untouched.
    IF p_status IS NULL
        OR BINARY p_status NOT IN (BINARY 'Available', BINARY 'Backup', BINARY 'Full', BINARY 'Do Not Use') THEN
        SIGNAL SQLSTATE '45000'
            SET MESSAGE_TEXT = 'A lugger status must be Available, Backup, Full or Do Not Use.';
    END IF;

    SET v_status = p_status;

    IF v_status = 'Do Not Use' THEN
        SET v_reason = NULLIF(TRIM(IFNULL(p_reason, '')), '');
        IF v_reason IS NULL THEN
            SIGNAL SQLSTATE '45000'
                SET MESSAGE_TEXT = 'A reason is required when a lugger is marked Do Not Use.';
        END IF;
    ELSE
        SET v_reason = NULL;
    END IF;

    START TRANSACTION;

    SET v_now = UTC_TIMESTAMP();

    SELECT COUNT(*)
    INTO v_found
    FROM waitlist_lugger_locations
    WHERE public_id = p_lugger_public_id
    FOR UPDATE;

    IF v_found = 0 THEN
        ROLLBACK;

        SELECT 0 AS affected_rows;
    ELSE
        SELECT id, lugger_name, status
        INTO v_lugger_id, v_lugger_name, v_old_status
        FROM waitlist_lugger_locations
        WHERE public_id = p_lugger_public_id;

        -- The affected scrap types are read before the status moves, so the set cannot shrink underneath the loop.
        DROP TEMPORARY TABLE IF EXISTS tmp_affected_lugger_types;

        CREATE TEMPORARY TABLE tmp_affected_lugger_types (
            scrap_type VARCHAR(128) NOT NULL,
            scrap_type_key VARCHAR(128) NOT NULL,
            PRIMARY KEY (scrap_type_key)
        );

        INSERT INTO tmp_affected_lugger_types (scrap_type, scrap_type_key)
        SELECT a.scrap_type, a.scrap_type_key
        FROM waitlist_lugger_scrap_assignments AS a
        WHERE a.lugger_id = v_lugger_id;

        SELECT COUNT(*)
        INTO v_affected_types
        FROM tmp_affected_lugger_types;

        UPDATE waitlist_lugger_locations
        SET status = v_status,
            status_reason = v_reason,
            updated_utc = v_now
        WHERE id = v_lugger_id;

        -- The row matched, so the status was applied. A second write of the status it already holds reports the lugger
        -- rather than a lost race, because ROW_COUNT() answers 0 for an update that changes nothing.
        SET v_affected = ROW_COUNT();
        IF v_affected = 0 THEN
            SET v_affected = 1;
        END IF;

        SET v_done = 0;

        OPEN cur_affected_types;

        read_affected_types: LOOP
            FETCH cur_affected_types INTO v_scrap_type, v_key;

            IF v_done = 1 THEN
                LEAVE read_affected_types;
            END IF;

            -- The re-derivation owns its cursor and its own end-of-cursor flag, so reaching the end of one scrap
            -- type's lugger order cannot also end the outer loop over the affected scrap types.
            BEGIN
                DECLARE v_order_done TINYINT DEFAULT 0;
                DECLARE cur_order CURSOR FOR
                    SELECT t.assignment_id, t.sort_position, t.is_usable, t.is_dump_point, t.lugger_name
                    FROM tmp_lugger_placement AS t
                    ORDER BY t.sort_position ASC, t.lugger_name ASC;
                DECLARE CONTINUE HANDLER FOR NOT FOUND SET v_order_done = 1;

                DROP TEMPORARY TABLE IF EXISTS tmp_lugger_placement;

                CREATE TEMPORARY TABLE tmp_lugger_placement (
                    assignment_id BIGINT NOT NULL,
                    lugger_id BIGINT NOT NULL,
                    lugger_name VARCHAR(64) NOT NULL,
                    status VARCHAR(16) NOT NULL,
                    sort_position INT NOT NULL,
                    is_dump_point TINYINT(1) NOT NULL,
                    is_usable TINYINT(1) NOT NULL DEFAULT 0,
                    PRIMARY KEY (assignment_id)
                );

                -- The locks are taken before a single row is read for the decision, for the whole transaction.
                SELECT COUNT(*)
                INTO v_row_count
                FROM waitlist_lugger_scrap_assignments AS a
                INNER JOIN waitlist_lugger_locations AS l ON l.id = a.lugger_id
                WHERE a.scrap_type_key = v_key
                FOR UPDATE;

                INSERT INTO tmp_lugger_placement (
                    assignment_id,
                    lugger_id,
                    lugger_name,
                    status,
                    sort_position,
                    is_dump_point
                )
                SELECT
                    a.id,
                    a.lugger_id,
                    l.lugger_name,
                    l.status,
                    a.sort_position,
                    a.is_dump_point
                FROM waitlist_lugger_scrap_assignments AS a
                INNER JOIN waitlist_lugger_locations AS l ON l.id = a.lugger_id
                WHERE a.scrap_type_key = v_key;

                UPDATE tmp_lugger_placement
                SET is_usable = CASE WHEN status IN ('Available', 'Backup') THEN 1 ELSE 0 END;

                SELECT COUNT(*)
                INTO v_usable_count
                FROM tmp_lugger_placement
                WHERE is_usable = 1;

                -- One ordered pass decides the current holder, the first usable lugger and every position, which also
                -- keeps a temporary table from being opened twice in one statement (MySQL 5.7 refuses that).
                SET v_current_holder_id = NULL;
                SET v_current_holder_name = NULL;
                SET v_current_holder_usable = 0;
                SET v_first_usable_id = NULL;
                SET v_first_usable_name = NULL;
                SET v_usable_seen = 0;
                SET v_blocked_seen = 0;
                SET v_order_done = 0;

                OPEN cur_order;

                renumber_positions: LOOP
                    FETCH cur_order INTO v_row_id, v_row_position, v_row_usable, v_row_is_dump_point, v_row_name;

                    IF v_order_done = 1 THEN
                        LEAVE renumber_positions;
                    END IF;

                    IF v_row_is_dump_point = 1 AND v_current_holder_id IS NULL THEN
                        SET v_current_holder_id = v_row_id;
                        SET v_current_holder_name = v_row_name;
                        SET v_current_holder_usable = v_row_usable;
                    END IF;

                    IF v_row_usable = 1 AND v_first_usable_id IS NULL THEN
                        SET v_first_usable_id = v_row_id;
                        SET v_first_usable_name = v_row_name;
                    END IF;

                    IF v_row_usable = 1 THEN
                        SET v_usable_seen = v_usable_seen + 1;
                        SET v_arranged_position = v_usable_seen;
                    ELSE
                        SET v_blocked_seen = v_blocked_seen + 1;
                        SET v_arranged_position = v_usable_count + v_blocked_seen;
                    END IF;

                    IF v_arranged_position <> v_row_position THEN
                        UPDATE waitlist_lugger_scrap_assignments
                        SET sort_position = v_arranged_position,
                            updated_utc = v_now
                        WHERE id = v_row_id;
                    END IF;
                END LOOP;

                CLOSE cur_order;

                -- The holder keeps the role while its lugger can receive material; only a blocked holder is replaced.
                IF v_current_holder_id IS NOT NULL AND v_current_holder_usable = 1 THEN
                    SET v_next_holder_id = v_current_holder_id;
                    SET v_next_holder_name = v_current_holder_name;
                ELSE
                    SET v_next_holder_id = v_first_usable_id;
                    SET v_next_holder_name = v_first_usable_name;
                END IF;

                SET v_prev_holder_id = v_current_holder_id;
                SET v_prev_holder_name = v_current_holder_name;

                -- Exactly one dump point: the chosen row set, every other row of the scrap type cleared.
                UPDATE waitlist_lugger_scrap_assignments
                SET is_dump_point = 0,
                    updated_utc = v_now
                WHERE scrap_type_key = v_key
                  AND is_dump_point = 1
                  AND (v_next_holder_id IS NULL OR id <> v_next_holder_id);

                IF v_next_holder_id IS NOT NULL THEN
                    UPDATE waitlist_lugger_scrap_assignments
                    SET is_dump_point = 1,
                        updated_utc = v_now
                    WHERE id = v_next_holder_id
                      AND is_dump_point = 0;
                END IF;
            END;

            INSERT INTO waitlist_lugger_arrangement_changes (
                public_id,
                change_kind,
                lugger_id,
                lugger_name,
                scrap_type,
                scrap_type_key,
                previous_value,
                new_value,
                change_reason,
                changed_by_employee_number,
                changed_by_employee_name,
                changed_utc
            ) VALUES (
                UUID(),
                'status_changed',
                v_lugger_id,
                v_lugger_name,
                v_scrap_type,
                v_key,
                v_old_status,
                v_status,
                v_reason,
                p_actor_employee_number,
                p_actor_employee_name,
                v_now
            );

            IF NOT (v_prev_holder_name <=> v_next_holder_name) THEN
                INSERT INTO waitlist_lugger_arrangement_changes (
                    public_id,
                    change_kind,
                    lugger_id,
                    lugger_name,
                    scrap_type,
                    scrap_type_key,
                    previous_value,
                    new_value,
                    change_reason,
                    changed_by_employee_number,
                    changed_by_employee_name,
                    changed_utc
                ) VALUES (
                    UUID(),
                    'dump_point_promoted',
                    IFNULL(v_next_holder_id, v_prev_holder_id),
                    IFNULL(v_next_holder_name, v_prev_holder_name),
                    v_scrap_type,
                    v_key,
                    v_prev_holder_name,
                    v_next_holder_name,
                    NULL,
                    p_actor_employee_number,
                    p_actor_employee_name,
                    v_now
                );
            END IF;
        END LOOP;

        CLOSE cur_affected_types;

        -- A lugger no scrap type dumps through still records its status change, with both scrap-type columns null.
        IF v_affected_types = 0 THEN
            INSERT INTO waitlist_lugger_arrangement_changes (
                public_id,
                change_kind,
                lugger_id,
                lugger_name,
                scrap_type,
                scrap_type_key,
                previous_value,
                new_value,
                change_reason,
                changed_by_employee_number,
                changed_by_employee_name,
                changed_utc
            ) VALUES (
                UUID(),
                'status_changed',
                v_lugger_id,
                v_lugger_name,
                NULL,
                NULL,
                v_old_status,
                v_status,
                v_reason,
                p_actor_employee_number,
                p_actor_employee_name,
                v_now
            );
        END IF;

        DROP TEMPORARY TABLE IF EXISTS tmp_lugger_placement;
        DROP TEMPORARY TABLE IF EXISTS tmp_affected_lugger_types;

        COMMIT;

        SELECT v_affected AS affected_rows;
    END IF;
END
$$

DELIMITER ;

-- Stored Procedure: sp_waitlist_lugger_locations_promote
-- Engine: MySQL 5.7
-- Feature: 013-lugger-location-config (task T017)
--
-- Purpose: let a lead choose which assigned lugger a scrap type dumps through, and leave the scrap type in a
--          complete state: one usable holder, the previous holder stepped back to `Backup`, every blocked
--          lugger ordered after every usable one (FR-018, FR-020).
--
-- Contract:
--   IN  p_lugger_public_id           CHAR(36)      the lugger the lead chose
--       p_scrap_type_key             VARCHAR(128)  the normalised scrap type it is promoted for
--       p_actor_employee_number      VARCHAR(32)   who promoted it
--       p_actor_employee_name        VARCHAR(128)  the same person's name
--
--   OUT one row, one column: affected_rows, which is 1 when the lugger was promoted and 0 when the lugger does
--       not exist, so a caller can tell a lost race from a success.
--
-- Guarantee: the chosen lugger becomes the dump point for that scrap type and is set `Available`; the previous
--            holder returns to `Backup` unless it is the lugger being promoted (FR-018). A lugger that does not
--            take that scrap type is refused, and so is one that is `Full` or `Do Not Use`, because a blocked
--            lugger cannot receive material. The scrap type's pairing rows are held with `SELECT ... FOR UPDATE`
--            for the whole transaction and re-ordered so every usable lugger comes before every blocked one,
--            preserving each group's own order. One `dump_point_promoted` change row names both luggers, and is
--            written only when the holder actually moved.
--
-- Both refusals raise before the first write, and the exit handler rolls the transaction back, so a refused
-- promotion leaves the arrangement exactly as it was.
--
-- The write count is the promotion's own: the chosen pairing's `is_dump_point` is cleared with every other
-- pairing of the scrap type and then set, so it always changes one row and never reports a stale zero.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_lugger_locations_promote;

-- DELIMITER because this body is compound; see the note in
-- sp_auth_temporary_credential_attempt_record/create.sql.
DELIMITER $$

CREATE PROCEDURE sp_waitlist_lugger_locations_promote(
    IN p_lugger_public_id CHAR(36),
    IN p_scrap_type_key VARCHAR(128),
    IN p_actor_employee_number VARCHAR(32),
    IN p_actor_employee_name VARCHAR(128)
)
BEGIN
    DECLARE v_scrap_type_key VARCHAR(128) DEFAULT '';
    DECLARE v_scrap_type VARCHAR(128) DEFAULT NULL;
    DECLARE v_lugger_id BIGINT DEFAULT NULL;
    DECLARE v_lugger_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_lugger_status VARCHAR(16) DEFAULT NULL;
    DECLARE v_assignment_count INT DEFAULT 0;
    DECLARE v_previous_holder_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_affected INT DEFAULT 0;
    DECLARE v_refusal VARCHAR(255) DEFAULT '';

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    -- A temp table survives a rollback, so a stale one from an earlier refused call is cleared first.
    DROP TEMPORARY TABLE IF EXISTS tmp_waitlist_lugger_ordering;

    SET v_scrap_type_key = LOWER(TRIM(COALESCE(p_scrap_type_key, '')));

    START TRANSACTION;

    SELECT l.id, l.lugger_name, l.status
    INTO v_lugger_id, v_lugger_name, v_lugger_status
    FROM waitlist_lugger_locations l
    WHERE l.public_id = p_lugger_public_id
    FOR UPDATE;

    -- A lugger that is not there is not an error: the row may simply have been removed by another lead.
    IF v_lugger_id IS NOT NULL THEN
        SELECT COUNT(*), MIN(a.scrap_type)
        INTO v_assignment_count, v_scrap_type
        FROM waitlist_lugger_scrap_assignments a
        WHERE a.scrap_type_key = v_scrap_type_key
          AND a.lugger_id = v_lugger_id;

        IF v_assignment_count = 0 THEN
            SET v_refusal = CONCAT(v_lugger_name, ' does not take ', v_scrap_type_key, ', so it cannot hold its dump point.');
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = v_refusal;
        END IF;

        IF v_lugger_status IN ('Full', 'Do Not Use') THEN
            SET v_refusal = CONCAT(v_lugger_name, ' is ', v_lugger_status, ' and cannot receive material.');
            SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = v_refusal;
        END IF;

        -- Hold this scrap type's pairings for the rest of the transaction, and read the order they sit in with
        -- the contiguous re-ordering already worked out: usable first, then blocked, each group in its own order.
        CREATE TEMPORARY TABLE tmp_waitlist_lugger_ordering (
            assignment_id BIGINT NOT NULL,
            lugger_name VARCHAR(64) NOT NULL,
            is_blocked TINYINT(1) NOT NULL,
            old_position INT NOT NULL,
            arranged_position INT NOT NULL,
            PRIMARY KEY (assignment_id)
        );

        INSERT INTO tmp_waitlist_lugger_ordering (
            assignment_id,
            lugger_name,
            is_blocked,
            old_position,
            arranged_position
        )
        SELECT a.id,
               l.lugger_name,
               IF(l.status IN ('Full', 'Do Not Use'), 1, 0),
               a.sort_position,
               (SELECT COUNT(*) + 1
                FROM waitlist_lugger_scrap_assignments b
                INNER JOIN waitlist_lugger_locations bl ON bl.id = b.lugger_id
                WHERE b.scrap_type_key = a.scrap_type_key
                  AND (
                        IF(bl.status IN ('Full', 'Do Not Use'), 1, 0)
                            < IF(l.status IN ('Full', 'Do Not Use'), 1, 0)
                     OR (IF(bl.status IN ('Full', 'Do Not Use'), 1, 0)
                            = IF(l.status IN ('Full', 'Do Not Use'), 1, 0)
                         AND (b.sort_position < a.sort_position
                              OR (b.sort_position = a.sort_position
                                  AND (bl.lugger_name < l.lugger_name
                                       OR (bl.lugger_name = l.lugger_name AND b.id < a.id)))))
                  ))
        FROM waitlist_lugger_scrap_assignments a
        INNER JOIN waitlist_lugger_locations l ON l.id = a.lugger_id
        WHERE a.scrap_type_key = v_scrap_type_key
        ORDER BY a.sort_position, l.lugger_name
        FOR UPDATE;

        -- Read before anything moves: this is the holder the promotion replaces.
        SELECT l.lugger_name
        INTO v_previous_holder_name
        FROM waitlist_lugger_scrap_assignments a
        INNER JOIN waitlist_lugger_locations l ON l.id = a.lugger_id
        WHERE a.scrap_type_key = v_scrap_type_key
          AND a.is_dump_point = 1
        ORDER BY a.sort_position, l.lugger_name
        LIMIT 1;

        UPDATE waitlist_lugger_locations l
        SET l.status = 'Available',
            l.status_reason = NULL,
            l.updated_utc = UTC_TIMESTAMP()
        WHERE l.id = v_lugger_id
          AND (l.status <> 'Available' OR l.status_reason IS NOT NULL);

        UPDATE waitlist_lugger_locations l
        INNER JOIN waitlist_lugger_scrap_assignments a ON a.lugger_id = l.id
        SET l.status = 'Backup',
            l.status_reason = NULL,
            l.updated_utc = UTC_TIMESTAMP()
        WHERE a.scrap_type_key = v_scrap_type_key
          AND a.is_dump_point = 1
          AND l.id <> v_lugger_id
          AND (l.status <> 'Backup' OR l.status_reason IS NOT NULL);

        UPDATE waitlist_lugger_scrap_assignments a
        INNER JOIN tmp_waitlist_lugger_ordering o ON o.assignment_id = a.id
        SET a.sort_position = o.arranged_position,
            a.updated_utc = UTC_TIMESTAMP()
        WHERE a.sort_position <> o.arranged_position;

        -- Exactly one holder: every pairing of the scrap type is cleared, then the chosen one is set.
        UPDATE waitlist_lugger_scrap_assignments a
        SET a.is_dump_point = 0,
            a.updated_utc = UTC_TIMESTAMP()
        WHERE a.scrap_type_key = v_scrap_type_key
          AND a.is_dump_point = 1;

        UPDATE waitlist_lugger_scrap_assignments a
        SET a.is_dump_point = 1,
            a.updated_utc = UTC_TIMESTAMP()
        WHERE a.scrap_type_key = v_scrap_type_key
          AND a.lugger_id = v_lugger_id;

        SET v_affected = ROW_COUNT();

        IF v_previous_holder_name IS NULL OR v_previous_holder_name <> v_lugger_name THEN
            INSERT INTO waitlist_lugger_arrangement_changes (
                public_id,
                change_kind,
                lugger_id,
                lugger_name,
                scrap_type,
                scrap_type_key,
                previous_value,
                new_value,
                change_reason,
                changed_by_employee_number,
                changed_by_employee_name,
                changed_utc
            )
            VALUES (
                UUID(),
                'dump_point_promoted',
                v_lugger_id,
                v_lugger_name,
                v_scrap_type,
                v_scrap_type_key,
                v_previous_holder_name,
                v_lugger_name,
                NULL,
                p_actor_employee_number,
                p_actor_employee_name,
                UTC_TIMESTAMP()
            );
        END IF;

        DROP TEMPORARY TABLE IF EXISTS tmp_waitlist_lugger_ordering;
    END IF;

    COMMIT;

    SELECT v_affected AS affected_rows;
END$$

DELIMITER ;

-- Stored Procedure: sp_waitlist_lugger_scrap_assignments_list
-- Engine: MySQL 5.7
-- Feature: 013-lugger-location-config (task T018)
--
-- Purpose: read one scrap type's luggers in the order the system tries them, each carrying the lugger's current
--          status, so the editor can show the try order and the blocked reason without a second call.
--
-- Contract:
--   IN  p_scrap_type_key VARCHAR(128) the normalised scrap type to read
--
--   OUT id, public_id, scrap_type, scrap_type_key, lugger_public_id, lugger_name, status, status_reason,
--       is_dump_point, sort_position
--
-- Guarantee: one row per assignment of that scrap type, in `sort_position` then `lugger_name` order, with the
--            status read live from the lugger rather than copied onto the pairing (research D2). A scrap type
--            nobody is assigned to returns no row, which is how the caller tells "no lugger for this type" from
--            "the read failed" (FR-006, FR-026, FR-031).

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_lugger_scrap_assignments_list;

CREATE PROCEDURE sp_waitlist_lugger_scrap_assignments_list(
    IN p_scrap_type_key VARCHAR(128)
)
SELECT
    a.id,
    a.public_id,
    a.scrap_type,
    a.scrap_type_key,
    l.public_id AS lugger_public_id,
    l.lugger_name,
    l.status,
    l.status_reason,
    a.is_dump_point,
    a.sort_position
FROM
    waitlist_lugger_scrap_assignments AS a
    INNER JOIN waitlist_lugger_locations AS l ON l.id = a.lugger_id
WHERE
    a.scrap_type_key = LOWER(TRIM(p_scrap_type_key))
ORDER BY
    a.sort_position ASC,
    l.lugger_name ASC;

-- Stored Procedure: sp_waitlist_lugger_scrap_assignments_set
-- Engine: MySQL 5.7
-- Feature: 013-lugger-location-config (task T019)
--
-- Purpose: give one scrap type one lugger at one place in that scrap type's try order, or move an existing pairing,
--          and leave the scrap type complete in the same act: contiguous positions with every usable lugger ahead
--          of every blocked one, exactly one dump point while a usable lugger can receive, and the change recorded
--          (FR-006, FR-010, FR-011, FR-013, FR-032).
--
-- Contract:
--   IN  p_scrap_type            VARCHAR(128)  the scrap type as the lead entered it
--   IN  p_lugger_public_id      CHAR(36)      the lugger to assign
--   IN  p_sort_position         INT           the position in that scrap type's try order
--   IN  p_actor_employee_number VARCHAR(32)   who assigned or reordered it
--   IN  p_actor_employee_name   VARCHAR(128)  the same person's name, so the notice reads without a join
--
--   OUT affected_rows INT  1 when a pairing was written, 0 when the lugger id matches no lugger. The result set is
--       the contract: ExecuteNonQueryAsync cannot report a count through a transaction, so the procedure answers
--       with one column named affected_rows as its last statement.
--
-- Guarantee:
--   * The key is LOWER(TRIM(p_scrap_type)) and the stored spelling is TRIM(p_scrap_type), and both are written by
--     the same statement, so the two cannot disagree (FR-009, research D5). The inner spelling is never
--     normalised: `5052 aluminum` and `5052  aluminum` stay two different scrap types.
--   * `Scrap Type Required` and `No Scrap` are refused after normalising, under any letter case and any amount of
--     surrounding space, because neither is a scrap type and neither may be assigned a lugger (FR-010). A blank
--     entry is refused as required. Nothing is written by a refusal: the signal is raised before the transaction
--     opens.
--   * Any other spelling is accepted, including one the shipped list does not name, because the setup workflow
--     accepts a scrap type it does not recognise and keeps it (FR-011).
--   * An existing pairing is updated in place, keyed on (scrap_type_key, lugger_id), which is the unique key that
--     makes one pairing exist once. Its spelling, its position and its updated_utc are rewritten; the rest of the
--     row is untouched. Otherwise the pairing is inserted with a fresh public id, is_dump_point 0 until the
--     derivation below decides, and both timestamps set to this call's clock.
--   * A position below 1 is read as 1, so a caller that sends 0 or a negative number cannot sort a lugger ahead of
--     the try order itself.
--   * The scrap type's assignment rows are held with SELECT ... FOR UPDATE for the whole derivation, so two leads
--     assigning into the same scrap type at the same moment produce one outcome rather than a half-moved order.
--
--   The dump point rule, applied to this scrap type's key K inside this transaction:
--     1. read K's assignment rows joined to their luggers, ordered by sort_position then lugger_name, FOR UPDATE;
--        the pairing this call wrote wins any tie on its own position, so the position the lead asked for is the
--        position it ends up in;
--     2. renumber them contiguously from 1 so every usable lugger (Available or Backup) comes before every
--        blocked one (Full or Do Not Use), preserving each group's relative order, and update only the rows whose
--        position actually moved. That is what makes the positions contiguous again after an assignment, and what
--        keeps the order the order the system tries them in (FR-006, FR-013);
--     3. keep the existing holder when its lugger is usable, otherwise give the role to the first usable lugger in
--        the new order, otherwise leave it with nobody;
--     4. set is_dump_point on exactly that row and clear it on every other row of K;
--     5. when the holder changed, including when it changed to nobody, write one dump_point_promoted row naming
--        the lugger that held it and the one that holds it now, with a null new_value when none can receive.
--
--   * One `assignment_added` change row is written for a new pairing, with a null previous_value and the lugger's
--     name as new_value; one `assignment_reordered` row is written for an existing pairing, naming the position it
--     held and the position it now holds. A `dump_point_promoted` row is added only when the role moved.
--   * A blocked lugger may be assigned to a scrap type and is then ordered after every usable one; it simply
--     cannot take the role. The status lives on the lugger, never on the pairing (research D2).
--   * The change table is append only here: nothing updates or deletes a change row.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_lugger_scrap_assignments_set;

-- DELIMITER because this body is compound; see the note in
-- sp_auth_temporary_credential_attempt_record/create.sql.
DELIMITER $$

CREATE PROCEDURE sp_waitlist_lugger_scrap_assignments_set(
    IN p_scrap_type VARCHAR(128),
    IN p_lugger_public_id CHAR(36),
    IN p_sort_position INT,
    IN p_actor_employee_number VARCHAR(32),
    IN p_actor_employee_name VARCHAR(128)
)
BEGIN
    DECLARE v_spelling VARCHAR(128) DEFAULT '';
    DECLARE v_key VARCHAR(128) DEFAULT '';
    DECLARE v_position INT DEFAULT 1;

    DECLARE v_lugger_id BIGINT DEFAULT NULL;
    DECLARE v_lugger_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_assignment_id BIGINT DEFAULT NULL;
    DECLARE v_assignment_is_new TINYINT(1) DEFAULT 0;
    DECLARE v_existing_id BIGINT DEFAULT NULL;
    DECLARE v_existing_position INT DEFAULT NULL;
    DECLARE v_assignment_arranged_position INT DEFAULT NULL;
    DECLARE v_affected INT DEFAULT 0;

    DECLARE v_row_total INT DEFAULT 0;
    DECLARE v_usable_total INT DEFAULT 0;
    DECLARE v_row_index INT DEFAULT 0;
    DECLARE v_usable_seen INT DEFAULT 0;
    DECLARE v_blocked_seen INT DEFAULT 0;
    DECLARE v_arranged_position INT DEFAULT 0;
    DECLARE v_row_id BIGINT DEFAULT NULL;
    DECLARE v_row_name VARCHAR(64) DEFAULT '';
    DECLARE v_row_status VARCHAR(16) DEFAULT '';
    DECLARE v_row_position INT DEFAULT 0;
    DECLARE v_row_is_dump_point TINYINT(1) DEFAULT 0;
    DECLARE v_row_usable TINYINT(1) DEFAULT 0;

    DECLARE v_holder_id BIGINT DEFAULT NULL;
    DECLARE v_holder_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_holder_usable TINYINT(1) DEFAULT 0;
    DECLARE v_first_usable_id BIGINT DEFAULT NULL;
    DECLARE v_first_usable_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_target_id BIGINT DEFAULT NULL;
    DECLARE v_target_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_change_lugger_name VARCHAR(64) DEFAULT NULL;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    SET v_spelling = TRIM(IFNULL(p_scrap_type, ''));
    SET v_key = LOWER(v_spelling);

    IF v_key = '' OR v_key = 'scrap type required' THEN
        SIGNAL SQLSTATE '45000'
            SET MESSAGE_TEXT = 'Scrap Type Required is not a scrap type a lugger can be assigned to.';
    END IF;

    IF v_key = 'no scrap' THEN
        SIGNAL SQLSTATE '45000'
            SET MESSAGE_TEXT = 'No Scrap is not a scrap type a lugger can be assigned to.';
    END IF;

    IF p_sort_position IS NULL OR p_sort_position < 1 THEN
        SET v_position = 1;
    ELSE
        SET v_position = p_sort_position;
    END IF;

    -- One session-scoped staging table, created before the transaction opens so its DDL never sits inside it. It
    -- holds this scrap type's new order, because the renumbering cannot be applied while the rows are still being
    -- read in sort_position order.
    DROP TEMPORARY TABLE IF EXISTS tmp_sp_lugger_scrap_assignments_set_order;
    CREATE TEMPORARY TABLE tmp_sp_lugger_scrap_assignments_set_order (
        seq INT NOT NULL,
        assignment_id BIGINT NOT NULL,
        arranged_position INT NOT NULL,
        PRIMARY KEY (seq)
    ) ENGINE = InnoDB;

    START TRANSACTION;

    SELECT id, lugger_name
      INTO v_lugger_id, v_lugger_name
      FROM waitlist_lugger_locations
     WHERE public_id = p_lugger_public_id
     FOR UPDATE;

    IF v_lugger_id IS NOT NULL THEN
        SELECT id, sort_position
          INTO v_existing_id, v_existing_position
          FROM waitlist_lugger_scrap_assignments
         WHERE scrap_type_key = v_key
           AND lugger_id = v_lugger_id
         FOR UPDATE;

        IF v_existing_id IS NOT NULL THEN
            UPDATE waitlist_lugger_scrap_assignments
               SET scrap_type = v_spelling,
                   scrap_type_key = v_key,
                   sort_position = v_position,
                   updated_utc = UTC_TIMESTAMP()
             WHERE id = v_existing_id;

            SET v_affected = ROW_COUNT();
            SET v_assignment_id = v_existing_id;
            SET v_assignment_arranged_position = v_position;
        ELSE
            INSERT INTO waitlist_lugger_scrap_assignments (
                public_id,
                lugger_id,
                scrap_type,
                scrap_type_key,
                is_dump_point,
                sort_position,
                created_utc,
                updated_utc
            )
            VALUES (
                UUID(),
                v_lugger_id,
                v_spelling,
                v_key,
                0,
                v_position,
                UTC_TIMESTAMP(),
                UTC_TIMESTAMP()
            );

            SET v_affected = ROW_COUNT();
            SET v_assignment_id = LAST_INSERT_ID();
            SET v_assignment_is_new = 1;
        END IF;

        -- Step 1: hold every assignment row of this scrap type for the whole derivation.
        SELECT COUNT(*)
          INTO v_row_total
          FROM waitlist_lugger_scrap_assignments AS a
          JOIN waitlist_lugger_locations AS l ON l.id = a.lugger_id
         WHERE a.scrap_type_key = v_key
         FOR UPDATE;

        SELECT COUNT(*)
          INTO v_usable_total
          FROM waitlist_lugger_scrap_assignments AS a
          JOIN waitlist_lugger_locations AS l ON l.id = a.lugger_id
         WHERE a.scrap_type_key = v_key
           AND l.status IN ('Available', 'Backup');

        DELETE FROM tmp_sp_lugger_scrap_assignments_set_order;

        SET v_row_index = 0;
        SET v_usable_seen = 0;
        SET v_blocked_seen = 0;
        SET v_holder_id = NULL;
        SET v_holder_name = NULL;
        SET v_holder_usable = 0;
        SET v_first_usable_id = NULL;
        SET v_first_usable_name = NULL;

        -- Step 2, first half: read the rows in their current order and compute the new one into the staging table.
        WHILE v_row_index < v_row_total DO
            SELECT a.id, a.is_dump_point, a.sort_position, l.lugger_name, l.status
              INTO v_row_id, v_row_is_dump_point, v_row_position, v_row_name, v_row_status
              FROM waitlist_lugger_scrap_assignments AS a
              JOIN waitlist_lugger_locations AS l ON l.id = a.lugger_id
             WHERE a.scrap_type_key = v_key
             ORDER BY a.sort_position, IF(a.id = v_assignment_id, 0, 1), l.lugger_name
             LIMIT v_row_index, 1
             FOR UPDATE;

            SET v_row_usable = IF(v_row_status IN ('Available', 'Backup'), 1, 0);

            IF v_row_usable = 1 THEN
                SET v_arranged_position = v_usable_seen + 1;
                SET v_usable_seen = v_usable_seen + 1;
            ELSE
                SET v_arranged_position = v_usable_total + v_blocked_seen + 1;
                SET v_blocked_seen = v_blocked_seen + 1;
            END IF;

            INSERT INTO tmp_sp_lugger_scrap_assignments_set_order (seq, assignment_id, arranged_position)
            VALUES (v_row_index + 1, v_row_id, v_arranged_position);

            IF v_row_id = v_assignment_id THEN
                SET v_assignment_arranged_position = v_arranged_position;
            END IF;

            IF v_row_is_dump_point = 1 THEN
                SET v_holder_id = v_row_id;
                SET v_holder_name = v_row_name;
                SET v_holder_usable = v_row_usable;
            END IF;

            IF v_row_usable = 1 AND v_first_usable_id IS NULL THEN
                SET v_first_usable_id = v_row_id;
                SET v_first_usable_name = v_row_name;
            END IF;

            SET v_row_index = v_row_index + 1;
        END WHILE;

        -- Step 2, second half: only the rows whose order actually changed are written.
        UPDATE waitlist_lugger_scrap_assignments AS a
          JOIN tmp_sp_lugger_scrap_assignments_set_order AS t ON t.assignment_id = a.id
           SET a.sort_position = t.arranged_position,
               a.updated_utc = UTC_TIMESTAMP()
         WHERE a.scrap_type_key = v_key
           AND a.sort_position <> t.arranged_position;

        -- Step 3: the current holder keeps the role while its lugger is usable; otherwise the first usable lugger
        -- in the new order takes it; otherwise nobody does.
        IF v_holder_id IS NOT NULL AND v_holder_usable = 1 THEN
            SET v_target_id = v_holder_id;
            SET v_target_name = v_holder_name;
        ELSE
            SET v_target_id = v_first_usable_id;
            SET v_target_name = v_first_usable_name;
        END IF;

        -- Steps 4 and 5.
        IF NOT (v_target_id <=> v_holder_id) THEN
            UPDATE waitlist_lugger_scrap_assignments
               SET is_dump_point = IF(id = v_target_id, 1, 0)
             WHERE scrap_type_key = v_key;

            SET v_change_lugger_name = IFNULL(v_target_name, IFNULL(v_holder_name, v_lugger_name));

            INSERT INTO waitlist_lugger_arrangement_changes (
                public_id,
                change_kind,
                lugger_id,
                lugger_name,
                scrap_type,
                scrap_type_key,
                previous_value,
                new_value,
                change_reason,
                changed_by_employee_number,
                changed_by_employee_name,
                changed_utc
            )
            VALUES (
                UUID(),
                'dump_point_promoted',
                v_target_id,
                v_change_lugger_name,
                v_spelling,
                v_key,
                v_holder_name,
                v_target_name,
                NULL,
                p_actor_employee_number,
                p_actor_employee_name,
                UTC_TIMESTAMP()
            );
        END IF;

        IF v_assignment_is_new = 1 THEN
            INSERT INTO waitlist_lugger_arrangement_changes (
                public_id,
                change_kind,
                lugger_id,
                lugger_name,
                scrap_type,
                scrap_type_key,
                previous_value,
                new_value,
                change_reason,
                changed_by_employee_number,
                changed_by_employee_name,
                changed_utc
            )
            VALUES (
                UUID(),
                'assignment_added',
                v_lugger_id,
                v_lugger_name,
                v_spelling,
                v_key,
                NULL,
                v_lugger_name,
                NULL,
                p_actor_employee_number,
                p_actor_employee_name,
                UTC_TIMESTAMP()
            );
        ELSE
            INSERT INTO waitlist_lugger_arrangement_changes (
                public_id,
                change_kind,
                lugger_id,
                lugger_name,
                scrap_type,
                scrap_type_key,
                previous_value,
                new_value,
                change_reason,
                changed_by_employee_number,
                changed_by_employee_name,
                changed_utc
            )
            VALUES (
                UUID(),
                'assignment_reordered',
                v_lugger_id,
                v_lugger_name,
                v_spelling,
                v_key,
                CAST(v_existing_position AS CHAR),
                CAST(IFNULL(v_assignment_arranged_position, v_position) AS CHAR),
                NULL,
                p_actor_employee_number,
                p_actor_employee_name,
                UTC_TIMESTAMP()
            );
        END IF;
    END IF;

    COMMIT;

    DROP TEMPORARY TABLE IF EXISTS tmp_sp_lugger_scrap_assignments_set_order;

    SELECT v_affected AS affected_rows;
END$$

DELIMITER ;

-- Stored Procedure: sp_waitlist_lugger_scrap_assignments_delete
-- Engine: MySQL 5.7
-- Feature: 013-lugger-location-config (task T020)
--
-- Purpose: remove one lugger from one scrap type's try order and leave that scrap type complete, so a lead
--          unassigns a lugger without reconciling the dump point by hand (FR-005, FR-013).
--
-- Contract:
--   IN  p_scrap_type_key           VARCHAR(128) the normalised scrap type, LOWER(TRIM(scrap_type))
--   IN  p_lugger_public_id         CHAR(36)     the lugger to unassign
--   IN  p_actor_employee_number    VARCHAR(32)  who unassigned it
--   IN  p_actor_employee_name      VARCHAR(128) the same person's name
--
--   OUT affected_rows              1 when the pairing existed and was removed, 0 when there was no such pairing.
--
-- Guarantee:
--   One transaction. The pairing's scrap type and the lugger's name are read before the row is deleted, so the change
--   rows can name both after the row is gone. The delete then runs, and the scrap type is re-derived only when it
--   still has pairings:
--
--     1. its remaining assignment rows are held with SELECT ... FOR UPDATE for the rest of the transaction;
--     2. positions are renumbered contiguously 1..n so every usable lugger (Available or Backup) sorts before every
--        blocked one (Full or Do Not Use), each group keeping its relative order, and only rows whose position
--        changed are updated (FR-017);
--     3. the holder is the remaining is_dump_point row when its lugger is usable, otherwise the first usable lugger in
--        the new order, otherwise nobody (FR-013, FR-020).
--
--   When the removed pairing held the role and luggers remain, the first usable lugger remaining in the order takes
--   it and a dump_point_promoted row records the move, carrying the removed lugger's name as previous_value and null
--   as new_value when nothing can receive. One assignment_removed row always records the removal (previous_value = the
--   lugger's name, new_value null). When this was the last pairing for the scrap type, no re-derivation is possible:
--   the scrap type simply holds no assignment, so no role is left to move and its cards draw no lugger cell
--   (FR-026). Every row carries the actor and one shared UTC timestamp (FR-032).
--
--   The last statement is the affected_rows result set. ExecuteNonQueryAsync cannot report a count through a
--   transaction, so the result set is the contract, not a convenience.
-- ============================================================

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_lugger_scrap_assignments_delete;

DELIMITER $$

CREATE PROCEDURE sp_waitlist_lugger_scrap_assignments_delete(
    IN p_scrap_type_key VARCHAR(128),
    IN p_lugger_public_id CHAR(36),
    IN p_actor_employee_number VARCHAR(32),
    IN p_actor_employee_name VARCHAR(128)
)
BEGIN
    DECLARE v_key VARCHAR(128) DEFAULT NULL;
    DECLARE v_found INT DEFAULT 0;
    DECLARE v_affected INT DEFAULT 0;
    DECLARE v_now DATETIME DEFAULT NULL;
    DECLARE v_assignment_id BIGINT DEFAULT NULL;
    DECLARE v_lugger_id BIGINT DEFAULT NULL;
    DECLARE v_lugger_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_scrap_type VARCHAR(128) DEFAULT NULL;
    DECLARE v_was_dump_point TINYINT DEFAULT 0;

    DECLARE v_row_count INT DEFAULT 0;
    DECLARE v_usable_count INT DEFAULT 0;
    DECLARE v_usable_seen INT DEFAULT 0;
    DECLARE v_blocked_seen INT DEFAULT 0;
    DECLARE v_arranged_position INT DEFAULT 0;
    DECLARE v_row_id BIGINT DEFAULT NULL;
    DECLARE v_row_position INT DEFAULT 0;
    DECLARE v_row_usable TINYINT DEFAULT 0;
    DECLARE v_row_is_dump_point TINYINT DEFAULT 0;
    DECLARE v_row_name VARCHAR(64) DEFAULT NULL;

    DECLARE v_current_holder_id BIGINT DEFAULT NULL;
    DECLARE v_current_holder_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_current_holder_usable TINYINT DEFAULT 0;
    DECLARE v_first_usable_id BIGINT DEFAULT NULL;
    DECLARE v_first_usable_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_next_holder_id BIGINT DEFAULT NULL;
    DECLARE v_next_holder_name VARCHAR(64) DEFAULT NULL;

    DECLARE v_done TINYINT DEFAULT 0;

    DECLARE cur_order CURSOR FOR
        SELECT t.assignment_id, t.sort_position, t.is_usable, t.is_dump_point, t.lugger_name
        FROM tmp_lugger_placement AS t
        ORDER BY t.sort_position ASC, t.lugger_name ASC;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    DECLARE CONTINUE HANDLER FOR NOT FOUND SET v_done = 1;

    SET v_key = LOWER(TRIM(IFNULL(p_scrap_type_key, '')));

    START TRANSACTION;

    SET v_now = UTC_TIMESTAMP();

    SELECT COUNT(*)
    INTO v_found
    FROM waitlist_lugger_scrap_assignments AS a
    INNER JOIN waitlist_lugger_locations AS l ON l.id = a.lugger_id
    WHERE a.scrap_type_key = v_key
      AND l.public_id = p_lugger_public_id
    FOR UPDATE;

    IF v_found = 0 THEN
        ROLLBACK;

        SELECT 0 AS affected_rows;
    ELSE
        SELECT a.id, a.lugger_id, a.scrap_type, a.is_dump_point, l.lugger_name
        INTO v_assignment_id, v_lugger_id, v_scrap_type, v_was_dump_point, v_lugger_name
        FROM waitlist_lugger_scrap_assignments AS a
        INNER JOIN waitlist_lugger_locations AS l ON l.id = a.lugger_id
        WHERE a.scrap_type_key = v_key
          AND l.public_id = p_lugger_public_id;

        DELETE FROM waitlist_lugger_scrap_assignments
        WHERE id = v_assignment_id;

        SET v_affected = ROW_COUNT();

        SELECT COUNT(*)
        INTO v_row_count
        FROM waitlist_lugger_scrap_assignments
        WHERE scrap_type_key = v_key;

        -- The role can only move when this pairing held it and the scrap type still has a lugger to give it to.
        IF v_row_count > 0 THEN
            DROP TEMPORARY TABLE IF EXISTS tmp_lugger_placement;

            CREATE TEMPORARY TABLE tmp_lugger_placement (
                assignment_id BIGINT NOT NULL,
                lugger_id BIGINT NOT NULL,
                lugger_name VARCHAR(64) NOT NULL,
                status VARCHAR(16) NOT NULL,
                sort_position INT NOT NULL,
                is_dump_point TINYINT(1) NOT NULL,
                is_usable TINYINT(1) NOT NULL DEFAULT 0,
                PRIMARY KEY (assignment_id)
            );

            -- The locks are taken before a single row is read for the decision, for the whole transaction.
            SELECT COUNT(*)
            INTO v_row_count
            FROM waitlist_lugger_scrap_assignments AS a
            INNER JOIN waitlist_lugger_locations AS l ON l.id = a.lugger_id
            WHERE a.scrap_type_key = v_key
            FOR UPDATE;

            INSERT INTO tmp_lugger_placement (
                assignment_id,
                lugger_id,
                lugger_name,
                status,
                sort_position,
                is_dump_point
            )
            SELECT
                a.id,
                a.lugger_id,
                l.lugger_name,
                l.status,
                a.sort_position,
                a.is_dump_point
            FROM waitlist_lugger_scrap_assignments AS a
            INNER JOIN waitlist_lugger_locations AS l ON l.id = a.lugger_id
            WHERE a.scrap_type_key = v_key;

            UPDATE tmp_lugger_placement
            SET is_usable = CASE WHEN status IN ('Available', 'Backup') THEN 1 ELSE 0 END;

            SELECT COUNT(*)
            INTO v_usable_count
            FROM tmp_lugger_placement
            WHERE is_usable = 1;

            -- One ordered pass decides the remaining holder, the first usable lugger and every position, which also
            -- keeps a temporary table from being opened twice in one statement (MySQL 5.7 refuses that).
            SET v_current_holder_id = NULL;
            SET v_current_holder_name = NULL;
            SET v_current_holder_usable = 0;
            SET v_first_usable_id = NULL;
            SET v_first_usable_name = NULL;
            SET v_usable_seen = 0;
            SET v_blocked_seen = 0;
            SET v_done = 0;

            OPEN cur_order;

            renumber_positions: LOOP
                FETCH cur_order INTO v_row_id, v_row_position, v_row_usable, v_row_is_dump_point, v_row_name;

                IF v_done = 1 THEN
                    LEAVE renumber_positions;
                END IF;

                IF v_row_is_dump_point = 1 AND v_current_holder_id IS NULL THEN
                    SET v_current_holder_id = v_row_id;
                    SET v_current_holder_name = v_row_name;
                    SET v_current_holder_usable = v_row_usable;
                END IF;

                IF v_row_usable = 1 AND v_first_usable_id IS NULL THEN
                    SET v_first_usable_id = v_row_id;
                    SET v_first_usable_name = v_row_name;
                END IF;

                IF v_row_usable = 1 THEN
                    SET v_usable_seen = v_usable_seen + 1;
                    SET v_arranged_position = v_usable_seen;
                ELSE
                    SET v_blocked_seen = v_blocked_seen + 1;
                    SET v_arranged_position = v_usable_count + v_blocked_seen;
                END IF;

                IF v_arranged_position <> v_row_position THEN
                    UPDATE waitlist_lugger_scrap_assignments
                    SET sort_position = v_arranged_position,
                        updated_utc = v_now
                    WHERE id = v_row_id;
                END IF;
            END LOOP;

            CLOSE cur_order;

            IF v_current_holder_id IS NOT NULL AND v_current_holder_usable = 1 THEN
                SET v_next_holder_id = v_current_holder_id;
                SET v_next_holder_name = v_current_holder_name;
            ELSE
                SET v_next_holder_id = v_first_usable_id;
                SET v_next_holder_name = v_first_usable_name;
            END IF;

            UPDATE waitlist_lugger_scrap_assignments
            SET is_dump_point = 0,
                updated_utc = v_now
            WHERE scrap_type_key = v_key
              AND is_dump_point = 1
              AND (v_next_holder_id IS NULL OR id <> v_next_holder_id);

            IF v_next_holder_id IS NOT NULL THEN
                UPDATE waitlist_lugger_scrap_assignments
                SET is_dump_point = 1,
                    updated_utc = v_now
                WHERE id = v_next_holder_id
                  AND is_dump_point = 0;
            END IF;

            DROP TEMPORARY TABLE IF EXISTS tmp_lugger_placement;
        END IF;

        INSERT INTO waitlist_lugger_arrangement_changes (
            public_id,
            change_kind,
            lugger_id,
            lugger_name,
            scrap_type,
            scrap_type_key,
            previous_value,
            new_value,
            change_reason,
            changed_by_employee_number,
            changed_by_employee_name,
            changed_utc
        ) VALUES (
            UUID(),
            'assignment_removed',
            v_lugger_id,
            v_lugger_name,
            v_scrap_type,
            v_key,
            v_lugger_name,
            NULL,
            NULL,
            p_actor_employee_number,
            p_actor_employee_name,
            v_now
        );

        IF v_was_dump_point = 1 AND v_row_count > 0 THEN
            INSERT INTO waitlist_lugger_arrangement_changes (
                public_id,
                change_kind,
                lugger_id,
                lugger_name,
                scrap_type,
                scrap_type_key,
                previous_value,
                new_value,
                change_reason,
                changed_by_employee_number,
                changed_by_employee_name,
                changed_utc
            ) VALUES (
                UUID(),
                'dump_point_promoted',
                IFNULL(v_next_holder_id, v_lugger_id),
                IFNULL(v_next_holder_name, v_lugger_name),
                v_scrap_type,
                v_key,
                v_lugger_name,
                v_next_holder_name,
                NULL,
                p_actor_employee_number,
                p_actor_employee_name,
                v_now
            );
        END IF;

        COMMIT;

        SELECT v_affected AS affected_rows;
    END IF;
END
$$

DELIMITER ;

-- Stored Procedure: sp_waitlist_lugger_arrangement_list
-- Engine: MySQL 5.7
-- Feature: 013-lugger-location-config (task T021)
--
-- Purpose: the one read behind the arrangement summary, the arrangement editor and the card path, so a list
--          load costs one call for the whole arrangement rather than one call per lugger (FR-030, FR-031,
--          research D1).
--
-- Contract:
--   IN  none
--
--   OUT zero or more rows, ordered by lugger_display_position ascending, then assignment_sort_position
--       ascending, then lugger_name ascending, in exactly this column order:
--         lugger_public_id, lugger_name, status, status_reason, lugger_display_position,
--         scrap_type, scrap_type_key, assignment_public_id, is_dump_point, assignment_sort_position
--
-- Guarantee: one row per lugger and assignment pairing, and a lugger that takes no scrap type appears once with
--            `scrap_type`, `scrap_type_key`, `assignment_public_id`, `is_dump_point` and
--            `assignment_sort_position` all null, which is what the editor draws its empty lugger cell from
--            (FR-026). The LEFT JOIN is what makes that single row possible: an inner join would silently drop
--            every lugger with no assignment, so the summary would lose a lugger the lead had just added.
--
-- The read is not a transaction. It takes no locks and writes nothing, so it can never be the call that blocks
-- a lead mid-edit.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_lugger_arrangement_list;

CREATE PROCEDURE sp_waitlist_lugger_arrangement_list()
SELECT l.public_id AS lugger_public_id,
       l.lugger_name AS lugger_name,
       l.status AS status,
       l.status_reason AS status_reason,
       l.display_position AS lugger_display_position,
       a.scrap_type AS scrap_type,
       a.scrap_type_key AS scrap_type_key,
       a.public_id AS assignment_public_id,
       a.is_dump_point AS is_dump_point,
       a.sort_position AS assignment_sort_position
FROM waitlist_lugger_locations l
LEFT JOIN waitlist_lugger_scrap_assignments a ON a.lugger_id = l.id
ORDER BY l.display_position ASC,
         a.sort_position ASC,
         l.lugger_name ASC;

-- Stored Procedure: sp_waitlist_lugger_arrangement_changes_list
-- Engine: MySQL 5.7
-- Feature: 013-lugger-location-config (task T022)
--
-- Purpose: hand the caller the arrangement changes it has not seen yet, and hand it its starting watermark in
--          the same shape, so a change made before the list opened is never replayed as though it had just
--          happened (FR-033, FR-037).
--
-- Contract:
--   IN  p_after_id BIGINT  the highest change id the caller has already seen, or NULL to take a watermark
--
--   OUT id, public_id, change_kind, lugger_name, scrap_type, previous_value, new_value, change_reason,
--       changed_by_employee_name, changed_utc
--
-- Guarantee: with a value in p_after_id, only rows whose `id` is greater are returned, in `id` order, so the
--            caller's cursor advances and nothing is skipped or replayed. With a NULL p_after_id, exactly one
--            row is returned whose `id` is the current highest change id (0 when no change has been recorded)
--            and whose every other column is NULL. That row is the watermark and nothing else: it is never a
--            change, so a caller cannot mistake it for one.
--
-- The watermark is read from the same table the poll reads, under one statement, so the watermark a caller takes
-- is a value that already exists on disk rather than a guess between two reads.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_lugger_arrangement_changes_list;

-- DELIMITER because this body is compound; see the note in
-- sp_auth_temporary_credential_attempt_record/create.sql.
DELIMITER $$

CREATE PROCEDURE sp_waitlist_lugger_arrangement_changes_list(
    IN p_after_id BIGINT
)
BEGIN
    IF p_after_id IS NULL THEN
        SELECT
            COALESCE(MAX(c.id), 0) AS id,
            NULL AS public_id,
            NULL AS change_kind,
            NULL AS lugger_name,
            NULL AS scrap_type,
            NULL AS previous_value,
            NULL AS new_value,
            NULL AS change_reason,
            NULL AS changed_by_employee_name,
            NULL AS changed_utc
        FROM
            waitlist_lugger_arrangement_changes AS c;
    ELSE
        SELECT
            c.id,
            c.public_id,
            c.change_kind,
            c.lugger_name,
            c.scrap_type,
            c.previous_value,
            c.new_value,
            c.change_reason,
            c.changed_by_employee_name,
            c.changed_utc
        FROM
            waitlist_lugger_arrangement_changes AS c
        WHERE
            c.id > p_after_id
        ORDER BY
            c.id ASC;
    END IF;
END$$

DELIMITER ;

-- Stored Procedure: sp_waitlist_lugger_locations_position_set
-- Engine: MySQL 5.7
-- Feature: 013-lugger-location-config (display-order maintenance)
--
-- Purpose: move one lugger to a position in the display order and renumber the rest behind it, so a lead can
--          arrange the cards by dragging them instead of stepping a lugger up or down one place at a time
--          (FR-001, FR-003).
--
-- Contract:
--   IN  p_lugger_public_id        CHAR(36)     the lugger to move
--   IN  p_display_position        INT          1-based position it should hold
--   IN  p_actor_employee_number   VARCHAR(32)  who moved it
--   IN  p_actor_employee_name     VARCHAR(128) the same person's name
--
--   OUT affected_rows             0 when the public id matches no lugger, 1 when it does.
--
-- Guarantee: the requested position is clamped to the range the arrangement actually holds, so a move past the
--            last card lands on the last place rather than leaving a gap. The whole order is renumbered
--            contiguously from 1 in one transaction, so two luggers can never share a position and no hole is
--            left behind a move. A move that asks for the place the lugger already holds changes nothing and
--            records nothing. Any real move writes one `lugger_reordered` change row naming the old and the new
--            position, which is what keeps the audit whole (FR-032); the row carries no scrap type, because a
--            display position belongs to the lugger rather than to a pairing.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_lugger_locations_position_set;

-- DELIMITER because this body is compound; see the note in
-- sp_auth_temporary_credential_attempt_record/create.sql.
DELIMITER $$

CREATE PROCEDURE sp_waitlist_lugger_locations_position_set(
    IN p_lugger_public_id CHAR(36),
    IN p_display_position INT,
    IN p_actor_employee_number VARCHAR(32),
    IN p_actor_employee_name VARCHAR(128)
)
BEGIN
    DECLARE v_lugger_id BIGINT DEFAULT NULL;
    DECLARE v_lugger_name VARCHAR(64) DEFAULT NULL;
    DECLARE v_old_position INT DEFAULT 0;
    DECLARE v_arranged_position INT DEFAULT 0;
    DECLARE v_lugger_count INT DEFAULT 0;
    DECLARE v_now_utc DATETIME DEFAULT NULL;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        DROP TEMPORARY TABLE IF EXISTS tmp_lugger_placement;
        ROLLBACK;
        RESIGNAL;
    END;

    START TRANSACTION;

    SET v_now_utc = UTC_TIMESTAMP();

    SELECT
        l.id,
        l.lugger_name,
        l.display_position
    INTO v_lugger_id,
    v_lugger_name,
    v_old_position
    FROM
        waitlist_lugger_locations AS l
    WHERE
        l.public_id = TRIM(p_lugger_public_id)
    FOR UPDATE;

    IF v_lugger_id IS NULL THEN
        COMMIT;

        SELECT 0 AS affected_rows;
    ELSE
        SELECT
            COUNT(*)
        INTO v_lugger_count
        FROM
            waitlist_lugger_locations;

        -- The requested place, clamped to the arrangement that exists, so a drag past either end is still a move
        -- to the end rather than a refused one.
        SET v_arranged_position = GREATEST(1, LEAST(COALESCE(p_display_position, 1), v_lugger_count));

        IF v_arranged_position = v_old_position THEN
            COMMIT;

            SELECT 1 AS affected_rows;
        ELSE
            DROP TEMPORARY TABLE IF EXISTS tmp_lugger_placement;

            CREATE TEMPORARY TABLE tmp_lugger_placement (
                lugger_id BIGINT NOT NULL,
                arranged_position INT NOT NULL,
                PRIMARY KEY (lugger_id)
            );

            -- Every other lugger in its current order, numbered from 1; then the place the moved lugger takes is
            -- opened by shifting the rows at or after it down by one.
            SET @v_sequence := 0;

            INSERT INTO tmp_lugger_placement (
                lugger_id,
                arranged_position
            )
            SELECT
                l.id,
                (@v_sequence := @v_sequence + 1)
            FROM
                waitlist_lugger_locations AS l
            WHERE
                l.id <> v_lugger_id
            ORDER BY
                l.display_position ASC,
                l.lugger_name ASC;

            UPDATE tmp_lugger_placement
            SET
                arranged_position = arranged_position + 1
            WHERE
                arranged_position >= v_arranged_position;

            INSERT INTO tmp_lugger_placement (
                lugger_id,
                arranged_position
            )
            VALUES (
                v_lugger_id,
                v_arranged_position
            );

            UPDATE waitlist_lugger_locations AS l
            JOIN tmp_lugger_placement AS o ON o.lugger_id = l.id
            SET
                l.display_position = o.arranged_position,
                l.updated_utc = v_now_utc
            WHERE
                l.display_position <> o.arranged_position;

            INSERT INTO waitlist_lugger_arrangement_changes (
                public_id,
                change_kind,
                lugger_id,
                lugger_name,
                scrap_type,
                scrap_type_key,
                previous_value,
                new_value,
                change_reason,
                changed_by_employee_number,
                changed_by_employee_name,
                changed_utc
            )
            VALUES (
                UUID(),
                'lugger_reordered',
                v_lugger_id,
                v_lugger_name,
                NULL,
                NULL,
                CAST(v_old_position AS CHAR),
                CAST(v_arranged_position AS CHAR),
                NULL,
                TRIM(p_actor_employee_number),
                TRIM(p_actor_employee_name),
                v_now_utc
            );

            DROP TEMPORARY TABLE IF EXISTS tmp_lugger_placement;

            COMMIT;

            SELECT 1 AS affected_rows;
        END IF;
    END IF;
END$$

DELIMITER ;

-- Stored Procedure: sp_core_buildings_get
-- Engine: MySQL 5.7
--
-- Purpose: the buildings every chooser offers, in the catalog's own display order. The caller decides whether a
--          withdrawn building is drawn: `is_active` travels with each row so a screen that must show what a work
--          centre still names can do so, and a chooser that must not offer it filters on the flag it received.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_core_buildings_get;

CREATE PROCEDURE sp_core_buildings_get()
SELECT
    building_name,
    is_active,
    sort_rank,
    updated_utc
FROM core_buildings_catalog
ORDER BY sort_rank ASC, building_name ASC;

-- Stored Procedure: sp_core_buildings_upsert
-- Engine: MySQL 5.7
--
-- Purpose: add a building, or rename one that exists.
--
-- Contract:
--   IN  p_original_name  VARCHAR(64)  the building being edited, or NULL/'' to add a new one
--   IN  p_building_name  VARCHAR(64)  the name the building is to carry
--   OUT the affected-row count, through the non-query seam.
--
-- Why a rename rewrites the rows that name the building
--   A work centre records `setup_work_centers_catalog.building` and a computer records
--   `core_computer_buildings.building_name`; both are plain names rather than identifiers. Renaming only the
--   catalog row would leave every work centre and every computer naming a building the catalog no longer holds,
--   which is a screen full of buildings that cannot be chosen. So the three writes are one transaction: the
--   rename either lands everywhere or nowhere.
--
-- Why a duplicate name is left to the store
--   `uq_core_buildings_catalog_building_name` is the authority on a name being taken, and it is enforced here
--   rather than by a read-then-write the application would have to race. A colliding name raises the store's
--   own duplicate-key error, which the caller reports as a refusal.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_core_buildings_upsert;

DELIMITER $$

CREATE PROCEDURE sp_core_buildings_upsert(
    IN p_original_name VARCHAR(64),
    IN p_building_name VARCHAR(64)
)
BEGIN
    DECLARE v_now_utc DATETIME;
    DECLARE v_next_rank INT;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    SET v_now_utc = fn_server_utc_now();

    START TRANSACTION;

    IF p_original_name IS NULL OR p_original_name = '' THEN
        SELECT COALESCE(MAX(sort_rank), 0) + 10
        INTO v_next_rank
        FROM core_buildings_catalog;

        INSERT INTO core_buildings_catalog (
            public_id,
            building_name,
            is_active,
            sort_rank,
            created_utc,
            updated_utc
        )
        VALUES (
            UUID(),
            p_building_name,
            1,
            v_next_rank,
            v_now_utc,
            v_now_utc
        );
    ELSE
        UPDATE core_buildings_catalog
        SET building_name = p_building_name,
            updated_utc = v_now_utc
        WHERE building_name = p_original_name;

        UPDATE setup_work_centers_catalog
        SET building = p_building_name,
            updated_utc = v_now_utc
        WHERE building = p_original_name;

        UPDATE core_computer_buildings
        SET building_name = p_building_name,
            updated_utc = v_now_utc
        WHERE building_name = p_original_name;
    END IF;

    COMMIT;
END$$

DELIMITER ;

-- Stored Procedure: sp_core_computer_building_get
-- Engine: MySQL 5.7
--
-- Purpose: the building one computer stands in, which is the answer every building chooser opens on.
--
-- Contract:
--   IN  p_computer_name  VARCHAR(128)  a registry `computer_name` or its normalised hostname
--   OUT building_name, or no row when the computer has never been set up
--
-- No row is an answer rather than a failure: a computer that has never been configured has no building, and the
-- caller falls back to the plant default. Returning the default here would make "never asked" indistinguishable
-- from "answered Expo Drive".

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_core_computer_building_get;

CREATE PROCEDURE sp_core_computer_building_get(
    IN p_computer_name VARCHAR(128)
)
SELECT
    cb.building_name
FROM core_computer_buildings cb
INNER JOIN core_computers_registry r ON r.id = cb.computer_id
WHERE r.computer_name = p_computer_name
   OR r.hostname_normalized = p_computer_name
ORDER BY r.id ASC
LIMIT 1;

-- Stored Procedure: sp_core_computer_building_set
-- Engine: MySQL 5.7
--
-- Purpose: record which building one computer stands in. Machine setup is the only caller, through
--          `MachineConfigurationService`, which is the single writer of a computer's configuration rows.
--
-- Contract:
--   IN  p_computer_name  VARCHAR(128)  a registry `computer_name` or its normalised hostname
--   OUT the affected-row count, through the non-query seam. A name that matches no registry row writes nothing,
--       which the caller reports as a configuration that was not written rather than as a success.
--
-- Why one row per computer is updated in place
--   `uq_core_computer_buildings_computer_id` is the identity here, not the row: a computer that is set up again
--   moves to the building it was asked for instead of gaining a second row, so nothing has to pick between two
--   answers later.
--
-- Why an unchanged answer reports zero rows
--   Setting a computer to the building it already stands in changes nothing, and the store reports that as zero
--   rows. The caller reads its answer back rather than counting rows, so a save that changed nothing is still a
--   save that succeeded.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_core_computer_building_set;

DELIMITER $$

CREATE PROCEDURE sp_core_computer_building_set(
    IN p_computer_name VARCHAR(128),
    IN p_building_name VARCHAR(64)
)
BEGIN
    DECLARE v_computer_id BIGINT DEFAULT NULL;
    DECLARE v_now_utc DATETIME;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    SET v_now_utc = fn_server_utc_now();

    SELECT r.id
    INTO v_computer_id
    FROM core_computers_registry r
    WHERE r.computer_name = p_computer_name
       OR r.hostname_normalized = p_computer_name
    ORDER BY r.id ASC
    LIMIT 1;

    IF v_computer_id IS NOT NULL THEN
        START TRANSACTION;

        IF EXISTS (SELECT 1 FROM core_computer_buildings WHERE computer_id = v_computer_id) THEN
            UPDATE core_computer_buildings
            SET building_name = p_building_name,
                updated_utc = v_now_utc
            WHERE computer_id = v_computer_id;
        ELSE
            INSERT INTO core_computer_buildings (
                public_id,
                computer_id,
                building_name,
                created_utc,
                updated_utc
            )
            VALUES (
                UUID(),
                v_computer_id,
                p_building_name,
                v_now_utc,
                v_now_utc
            );
        END IF;

        COMMIT;
    END IF;
END$$

DELIMITER ;

-- Create procedure: sp_waitlist_part_classifications_get
-- Engine: MySQL 5.7
-- Purpose: Return every active part-classification code with the words a person reads and the part kind it names.
--          The application reads this once per session and answers every "what kind of part is this?" question
--          from that snapshot, so a part step, a card and a snapshot all name a code the same way.
-- Read-only: this procedure writes nothing and must not be reused to write anything.
-- Columns: source, code_kind, code, display_name, part_type, sort_rank. The identifiers and the audit timestamps
--          are not part of the read contract.

USE mtm_waitlist;

DROP PROCEDURE IF EXISTS sp_waitlist_part_classifications_get;

CREATE PROCEDURE sp_waitlist_part_classifications_get()
SELECT
    source,
    code_kind,
    code,
    display_name,
    part_type,
    sort_rank
FROM waitlist_part_classifications
WHERE is_active = 1
ORDER BY
    source ASC,
    code_kind ASC,
    sort_rank ASC,
    code ASC;
