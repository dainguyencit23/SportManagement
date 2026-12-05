-- Demo data only: gives the seeded sport centers a ward so Smart Booking Recovery can be tested by location.
-- Matches centers by name and only fills centers that have no ward yet. Safe to run more than once.
--   Trung tâm Thể thao Bình Dương -> Phường Thủ Dầu Một (25747, TP. Hồ Chí Minh)
--   Test Center QA                -> Phường Thủ Dầu Một (25747)   same ward as the center above
--   Sân thể thao EIU              -> Phường Bình Dương  (25760)   same province, other ward
-- It also trims the old "Thủ Dầu Một, Bình Dương" suffix from their street address.
-- Run after 2026-12-06_center_ward.sql.

USE SportCenterManagement;
GO
SET NOCOUNT ON;

UPDATE dbo.SportCenters SET WardCode = '25747' WHERE WardCode IS NULL AND CenterName = N'Trung tâm Thể thao Bình Dương';
UPDATE dbo.SportCenters SET WardCode = '25747' WHERE WardCode IS NULL AND CenterName = N'Test Center QA';
UPDATE dbo.SportCenters SET WardCode = '25760' WHERE WardCode IS NULL AND CenterName = N'Sân thể thao EIU';

-- Address now holds only the street part; the ward and province are shown from WardCode.
UPDATE dbo.SportCenters SET Address = N'12 Đại lộ Bình Dương' WHERE Address = N'12 Đại lộ Bình Dương, Thủ Dầu Một, Bình Dương';
UPDATE dbo.SportCenters SET Address = N'Nam Kỳ Khởi Nghĩa' WHERE Address = N'Nam Kỳ Khởi Nghĩa, Thủ Dầu Một, Bình Dương';
UPDATE dbo.SportCenters SET Address = N'1 Test Street' WHERE Address = N'1 Test Street, Thu Dau Mot';

SELECT c.CenterName, c.WardCode, w.Name AS Ward, p.Name AS Province
FROM dbo.SportCenters c
LEFT JOIN dbo.Wards w ON w.Code = c.WardCode
LEFT JOIN dbo.Provinces p ON p.Code = w.ProvinceCode;
GO
