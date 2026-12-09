-- Local development catalogue expansion. No deletes or changes to existing IDs.
-- Run only against the SoloMate_Local database via local-dev instructions.
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() <> N'SoloMate_Local' OR ISNULL(CONVERT(int, SERVERPROPERTY('IsLocalDB')), 0) <> 1
    THROW 50001, 'This script is for the SoloMate_Local LocalDB only.', 1;

DECLARE @Districts TABLE (Name nvarchar(100) PRIMARY KEY, Alias nvarchar(100) NULL);
INSERT @Districts (Name, Alias) VALUES
(N'Ampara', N'Digamadulla'), (N'Anuradhapura', NULL), (N'Badulla', NULL),
(N'Batticaloa', NULL), (N'Colombo', NULL), (N'Galle', NULL),
(N'Gampaha', NULL), (N'Hambantota', NULL), (N'Jaffna', NULL),
(N'Kalutara', NULL), (N'Kandy', NULL), (N'Kegalle', NULL),
(N'Kilinochchi', N'Killinochchi'), (N'Kurunegala', NULL), (N'Mannar', NULL),
(N'Matale', NULL), (N'Matara', NULL), (N'Monaragala', N'Moneragala'),
(N'Mullaitivu', N'Mullaittivu'), (N'Nuwara Eliya', N'Nuwara-Eliya'),
(N'Polonnaruwa', NULL), (N'Puttalam', NULL), (N'Ratnapura', N'Ratnapure'),
(N'Trincomalee', NULL), (N'Vavuniya', NULL);

BEGIN TRANSACTION;
-- Reactivate matching local catalogue rows, preserving their existing GUIDs.
UPDATE d SET IsActive = 1
FROM dbo.Districts AS d
WHERE d.IsActive = 0 AND EXISTS (
    SELECT 1 FROM @Districts AS s WHERE d.Name = s.Name OR d.Name = s.Alias
);

INSERT dbo.Districts (DistrictId, Name, IsActive)
SELECT NEWID(), s.Name, 1
FROM @Districts AS s
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.Districts AS d WITH (UPDLOCK, HOLDLOCK)
    WHERE d.Name = s.Name OR d.Name = s.Alias
);
COMMIT TRANSACTION;

SELECT COUNT(*) AS ActiveAdministrativeDistricts
FROM @Districts AS s WHERE EXISTS (
    SELECT 1 FROM dbo.Districts AS d WHERE d.IsActive = 1 AND (d.Name = s.Name OR d.Name = s.Alias)
);
SELECT d.Name AS District, COUNT(a.AttractionId) AS ActiveAttractions
FROM dbo.Districts AS d
LEFT JOIN dbo.Attractions AS a ON a.DistrictId = d.DistrictId AND a.IsActive = 1
WHERE d.IsActive = 1
GROUP BY d.Name ORDER BY d.Name;
