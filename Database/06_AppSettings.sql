-- ============================================================
-- 06_AppSettings.sql
-- Creates the AppSettings key/value table used by the Settings
-- area (business name, currency symbol, ...). Additive only:
-- no existing table or data is touched.
--
-- Run as an ADMIN MySQL user, AFTER 05_CreateAppUser.sql.
-- Safe to re-run.
-- ============================================================

CREATE TABLE IF NOT EXISTS AppSettings (
    SettingKey   VARCHAR(50)  NOT NULL PRIMARY KEY,
    SettingValue VARCHAR(255) NOT NULL,
    UpdatedAt    DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP
                ON UPDATE CURRENT_TIMESTAMP
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Seed defaults only when the key is missing (safe to re-run).
INSERT INTO AppSettings (SettingKey, SettingValue)
SELECT 'BusinessName', 'Kitchen Management'
WHERE NOT EXISTS (SELECT 1 FROM AppSettings WHERE SettingKey = 'BusinessName');

INSERT INTO AppSettings (SettingKey, SettingValue)
SELECT 'CurrencySymbol', 'Rs'
WHERE NOT EXISTS (SELECT 1 FROM AppSettings WHERE SettingKey = 'CurrencySymbol');

-- The app user may read and write settings values but must NOT be
-- able to create/alter/drop the table (schema stays admin-only).
-- NOTE: the wildcard grant in 05_CreateAppUser.sql already covers
-- these privileges; this explicit grant documents the intent and
-- keeps working if the wildcard grant is ever narrowed.
GRANT SELECT, INSERT, UPDATE
    ON kitchen_management.AppSettings
    TO 'kitchen_app'@'localhost';

FLUSH PRIVILEGES;

SELECT 'AppSettings table ready.' AS message;
