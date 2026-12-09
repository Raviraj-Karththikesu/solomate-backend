-- Local development only: add public town-centre anchor locations.
-- Existing coordinates, names, IDs and trip references are not overwritten.
-- Review geographic reference points and obtain team approval before shared deployment.
-- Independent city coordinate references:
-- https://www.allplacesmap.com/asia/sri-lanka/lat-long.html
-- https://geokeo.com/database/city/lk/2/ (Mullaitivu, Vavuniya)
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF DB_NAME() <> N'SoloMate_Local' OR ISNULL(CONVERT(int,SERVERPROPERTY('IsLocalDB')),0) <> 1
    THROW 50001, 'Local SoloMate_Local LocalDB only.', 1;
DECLARE @Centers TABLE (District nvarchar(100) PRIMARY KEY, Alias nvarchar(100), Name nvarchar(200), Latitude decimal(9,6), Longitude decimal(9,6));
INSERT @Centers VALUES
(N'Ampara', N'Digamadulla', N'Ampara', 7.287608, 81.664803),
(N'Anuradhapura', NULL, N'Anuradhapura', 8.311400, 80.403700),
(N'Badulla', NULL, N'Badulla', 6.984758, 81.056478),
(N'Batticaloa', NULL, N'Batticaloa', 7.717226, 81.702046),
(N'Colombo', NULL, N'Colombo Fort', 6.934400, 79.850300),
(N'Galle', NULL, N'Galle Fort', 6.026800, 80.217000),
(N'Gampaha', NULL, N'Gampaha', 7.089961, 79.999430),
(N'Hambantota', NULL, N'Hambantota', 6.123372, 81.120508),
(N'Jaffna', NULL, N'Jaffna', 9.661500, 80.025500),
(N'Kalutara', NULL, N'Kalutara', 6.579320, 79.964755),
(N'Kandy', NULL, N'Kandy city', 7.290600, 80.633700),
(N'Kegalle', N'Kegalla', N'Kegalle', 7.251508, 80.346358),
(N'Kilinochchi', N'Killinochchi', N'Kilinochchi', 9.383380, 80.400167),
(N'Kurunegala', NULL, N'Kurunegala', 7.483636, 80.366614),
(N'Mannar', NULL, N'Mannar', 8.977802, 79.909308),
(N'Matale', NULL, N'Matale', 7.467594, 80.623205),
(N'Matara', NULL, N'Matara', 5.949419, 80.535314),
(N'Monaragala', N'Moneragala', N'Monaragala', 6.869520, 81.345384),
(N'Mullaitivu', N'Mullaittivu', N'Mullaitivu', 9.269853, 80.814535),
(N'Nuwara Eliya', N'Nuwara-Eliya', N'Nuwara Eliya', 6.949700, 80.789100),
(N'Polonnaruwa', NULL, N'Polonnaruwa', 7.932938, 81.008198),
(N'Puttalam', NULL, N'Puttalam', 8.034214, 79.835236),
(N'Ratnapura', N'Ratnapure', N'Ratnapura', 6.693136, 80.386484),
(N'Trincomalee', NULL, N'Trincomalee', 8.587400, 81.215200),
(N'Vavuniya', NULL, N'Vavuniya', 8.759352, 80.500078);
BEGIN TRANSACTION;
IF EXISTS (SELECT 1 FROM @Centers c WHERE (SELECT COUNT(*) FROM dbo.Districts d WHERE d.IsActive=1 AND (d.Name=c.District OR d.Name=c.Alias)) <> 1)
    THROW 50002, 'Run all-district seed first; each district must have exactly one active match.', 1;
INSERT dbo.Locations (LocationId,DistrictId,Name,Latitude,Longitude,IsActive)
SELECT NEWID(),d.DistrictId,c.Name,c.Latitude,c.Longitude,1
FROM @Centers c JOIN dbo.Districts d ON d.IsActive=1 AND (d.Name=c.District OR d.Name=c.Alias)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Locations l WITH (UPDLOCK,HOLDLOCK) WHERE l.Latitude=c.Latitude AND l.Longitude=c.Longitude);
IF EXISTS (SELECT 1 FROM @Centers c WHERE NOT EXISTS (SELECT 1 FROM dbo.Locations l JOIN dbo.Districts d ON l.DistrictId=d.DistrictId WHERE l.IsActive=1 AND d.IsActive=1 AND (d.Name=c.District OR d.Name=c.Alias) AND l.Latitude=c.Latitude AND l.Longitude=c.Longitude))
    THROW 50003, 'An existing anchor conflicts with a district or is inactive. Review catalogue before proceeding.', 1;
COMMIT TRANSACTION;
SELECT COUNT(*) AS DistrictCentersReady FROM @Centers;
