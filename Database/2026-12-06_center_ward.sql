-- Sport center location: each center points to one ward/commune (dbo.Wards); the province comes from the ward.
-- * SportCenters.WardCode is nullable so existing centers keep working; owners must pick a ward when they edit a center.
-- * Used by Smart Booking Recovery: replacement fields come from the same center or the same province, and the
--   location score ranks same center > same ward > same province.
-- Run after 2026-12-06_admin_units_schema.sql and 2026-12-06_admin_units_seed.sql. Safe to run more than once.
-- Run in SSMS, or: sqlcmd -S "(localdb)\MSSQLLocalDB" -d SportCenterManagement -E -i <this file>

USE SportCenterManagement;
GO
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF COL_LENGTH('dbo.SportCenters', 'WardCode') IS NULL
    ALTER TABLE dbo.SportCenters ADD WardCode char(5) NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_SportCenters_Wards')
    ALTER TABLE dbo.SportCenters ADD CONSTRAINT FK_SportCenters_Wards
        FOREIGN KEY (WardCode) REFERENCES dbo.Wards (Code);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_SportCenters_WardCode' AND object_id = OBJECT_ID('dbo.SportCenters'))
    CREATE INDEX IX_SportCenters_WardCode ON dbo.SportCenters (WardCode);
GO
