-- Vietnamese administrative units (2-tier: province -> ward/commune, since 2025-07-01)
-- * Provinces: 34 provinces and centrally-governed cities. Type 1 = Thanh pho, 2 = Tinh.
-- * Wards: wards, communes and special zones. Type 1 = Phuong, 2 = Xa, 3 = Dac khu.
-- * Codes are the official administrative codes, stored as char because of leading zeros.
-- Read-only reference data; fill it with 2026-12-06_admin_units_seed.sql.
-- Safe to run more than once. Run in SSMS, or: sqlcmd -S "(localdb)\MSSQLLocalDB" -d SportCenterManagement -E -i <this file>

USE SportCenterManagement;
GO
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
GO

IF OBJECT_ID('dbo.Provinces', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Provinces
    (
        Code             char(2)       NOT NULL,
        Name             nvarchar(100) NOT NULL,
        [Type]           tinyint       NOT NULL,
        PostalCodePrefix varchar(50)   NULL,
        CONSTRAINT PK_Provinces PRIMARY KEY (Code),
        CONSTRAINT UQ_Provinces_Name UNIQUE (Name),
        CONSTRAINT CK_Provinces_Type CHECK ([Type] IN (1, 2))
    );
END
GO

IF OBJECT_ID('dbo.Wards', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Wards
    (
        Code         char(5)       NOT NULL,
        Name         nvarchar(100) NOT NULL,
        [Type]       tinyint       NOT NULL,
        ProvinceCode char(2)       NOT NULL,
        PostalCode   varchar(10)   NULL,
        CONSTRAINT PK_Wards PRIMARY KEY (Code),
        CONSTRAINT FK_Wards_Provinces FOREIGN KEY (ProvinceCode) REFERENCES dbo.Provinces (Code),
        CONSTRAINT CK_Wards_Type CHECK ([Type] IN (1, 2, 3))
    );
    CREATE INDEX IX_Wards_ProvinceCode ON dbo.Wards (ProvinceCode) INCLUDE (Name, [Type]);
END
GO
