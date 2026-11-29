-- ============================================================
-- 01_CreateDatabase.sql
-- Creates the database for the Kitchen Management System.
-- Safe to run multiple times: uses IF NOT EXISTS.
-- ============================================================

CREATE DATABASE IF NOT EXISTS kitchen_management
    CHARACTER SET utf8mb4
    COLLATE utf8mb4_unicode_ci;

USE kitchen_management;

SELECT 'Database kitchen_management is ready.' AS message;
