-- Center-owned add-on services
-- * Each service belongs to one sport center (Services.SportCenterId).
-- * A service is offered on many fields of that center, and a field offers many services (FieldServices).
-- * The old global services are copied into every center and linked to all of its fields, so booking
--   keeps working; the originals stay (Inactive, SportCenterId NULL) because old bookings point to them.
-- Safe to run more than once. Run with: sqlcmd -S "(localdb)\MSSQLLocalDB" -d SportCenterManagement -E -i <this file>

SET XACT_ABORT ON;
SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;

-- 1. Services.SportCenterId
IF COL_LENGTH('dbo.Services', 'SportCenterId') IS NULL
    ALTER TABLE dbo.Services ADD SportCenterId uniqueidentifier NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Services_SportCenters')
    ALTER TABLE dbo.Services ADD CONSTRAINT FK_Services_SportCenters
        FOREIGN KEY (SportCenterId) REFERENCES dbo.SportCenters (Id);
GO

-- 2. Service names are unique per center instead of globally.
IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Services_ServiceName' AND object_id = OBJECT_ID('dbo.Services'))
    DROP INDEX IX_Services_ServiceName ON dbo.Services;
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Services_SportCenterId_ServiceName' AND object_id = OBJECT_ID('dbo.Services'))
    CREATE UNIQUE INDEX IX_Services_SportCenterId_ServiceName
        ON dbo.Services (SportCenterId, ServiceName) WHERE SportCenterId IS NOT NULL;
GO

-- 3. FieldServices: which services each field offers.
IF OBJECT_ID('dbo.FieldServices', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.FieldServices
    (
        FieldId   uniqueidentifier NOT NULL,
        ServiceId uniqueidentifier NOT NULL,
        CONSTRAINT PK_FieldServices PRIMARY KEY (FieldId, ServiceId),
        CONSTRAINT FK_FieldServices_Fields FOREIGN KEY (FieldId) REFERENCES dbo.Fields (Id),
        CONSTRAINT FK_FieldServices_Services FOREIGN KEY (ServiceId) REFERENCES dbo.Services (Id) ON DELETE CASCADE
    );
    CREATE INDEX IX_FieldServices_ServiceId ON dbo.FieldServices (ServiceId);
END
GO

-- 4. Copy legacy global services into each center and link them to all of its fields.
BEGIN TRANSACTION;

IF EXISTS (SELECT 1 FROM dbo.Services WHERE SportCenterId IS NULL AND Status <> 2)
BEGIN
    INSERT INTO dbo.Services (Id, ServiceName, Price, [Type], [Description], [Status], CreatedAt, SportCenterId)
    SELECT NEWID(), s.ServiceName, s.Price, s.[Type], s.[Description], s.[Status], GETUTCDATE(), c.Id
    FROM dbo.Services s
    CROSS JOIN dbo.SportCenters c
    WHERE s.SportCenterId IS NULL
      AND s.[Status] <> 2
      AND NOT EXISTS (SELECT 1 FROM dbo.Services x WHERE x.SportCenterId = c.Id AND x.ServiceName = s.ServiceName);

    INSERT INTO dbo.FieldServices (FieldId, ServiceId)
    SELECT f.Id, s.Id
    FROM dbo.Services s
    JOIN dbo.Fields f ON f.SportCenterId = s.SportCenterId
    WHERE NOT EXISTS (SELECT 1 FROM dbo.FieldServices fs WHERE fs.FieldId = f.Id AND fs.ServiceId = s.Id);

    -- Legacy rows stay for old bookings but are no longer sold.
    UPDATE dbo.Services SET [Status] = 2 WHERE SportCenterId IS NULL;
END

COMMIT TRANSACTION;
GO
