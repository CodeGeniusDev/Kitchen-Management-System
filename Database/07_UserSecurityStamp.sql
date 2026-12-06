-- ============================================================
-- 07_UserSecurityStamp.sql
-- Adds a per-user SecurityStamp used to invalidate other sessions
-- after a password change, admin password reset, role change or
-- deactivation. Additive only: NULL is allowed and MUST be treated
-- as valid so existing users are not logged out by the migration.
--
-- Run as an ADMIN MySQL user. Safe to re-run (IF NOT EXISTS).
-- ============================================================

ALTER TABLE Users
    ADD COLUMN IF NOT EXISTS SecurityStamp VARCHAR(64) NULL AFTER PasswordHash;
