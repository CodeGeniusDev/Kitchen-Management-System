-- ============================================================
-- 05_CreateAppUser.sql
-- Creates a DEDICATED application database user with only the
-- permissions the app needs. Do NOT use the MySQL root account
-- for the application's connection string.
--
-- !! IMPORTANT !!
-- Replace 'CHANGE_ME_STRONG_PASSWORD' with a real, strong password
-- before running, and put the SAME password in your local
-- appsettings.Development.json connection string (never commit it).
--
-- This script only needs to be run ONCE per database server.
-- Safe to re-run (uses IF NOT EXISTS / DROP+CREATE for the user).
-- ============================================================

-- Remove the user first if it exists so the password can be reset cleanly.
DROP USER IF EXISTS 'kitchen_app'@'localhost';
DROP USER IF EXISTS 'kitchen_app'@'127.0.0.1';
DROP USER IF EXISTS 'kitchen_app'@'%';

-- Localhost-only user (recommended for development on this machine).
CREATE USER 'kitchen_app'@'localhost' IDENTIFIED BY 'CHANGE_ME_STRONG_PASSWORD';

-- Grant ONLY what the application needs on the app database.
-- No DROP, no CREATE USER, no access to other databases.
GRANT SELECT, INSERT, UPDATE, DELETE
    ON kitchen_management.*
    TO 'kitchen_app'@'localhost';

FLUSH PRIVILEGES;

SELECT 'Application user kitchen_app created.' AS message;

-- ------------------------------------------------------------
-- Optional: if the app ever runs from another machine/container,
-- create a network-accessible user instead (use with caution):
--
--   CREATE USER 'kitchen_app'@'%' IDENTIFIED BY 'CHANGE_ME_STRONG_PASSWORD';
--   GRANT SELECT, INSERT, UPDATE, DELETE ON kitchen_management.*
--       TO 'kitchen_app'@'%';
--   FLUSH PRIVILEGES;
-- ------------------------------------------------------------
