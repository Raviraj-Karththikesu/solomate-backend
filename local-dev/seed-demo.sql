SET QUOTED_IDENTIFIER ON;
-- SoloMate LOCAL demo data (Sri Lanka catalogue + ready-to-use accounts). Idempotent: safe to re-run.
-- setup.ps1 runs this for you. Manual run:
--   sqlcmd -S "(localdb)\MSSQLLocalDB" -E -I -x -d SoloMate_Local -i local-dev\seed-demo.sql
-- LOCAL DEVELOPMENT ONLY. Never run it against a shared, staging or production database.
SET NOCOUNT ON;
SET XACT_ABORT ON;

-- ---------------------------------------------------------------------------------------------
-- Part 1: interests, districts and attractions for the Trip Planning / Profile pickers.
BEGIN TRAN;

DECLARE @interests TABLE (Name nvarchar(200));
INSERT @interests VALUES (N'Culture'), (N'History'), (N'Beaches'), (N'Nature'), (N'Hiking'), (N'Wildlife'), (N'Food'), (N'Adventure');

INSERT Interests (InterestId, Name, IsActive)
SELECT NEWID(), i.Name, 1 FROM @interests i
WHERE NOT EXISTS (SELECT 1 FROM Interests x WHERE x.Name = i.Name);
UPDATE Interests SET IsActive = 1 WHERE Name IN (SELECT Name FROM @interests);
UPDATE Interests SET IsActive = 0 WHERE Name NOT IN (SELECT Name FROM @interests);

DECLARE @places TABLE (District nvarchar(200), Name nvarchar(400), Descr nvarchar(4000), Lat decimal(9,6), Lng decimal(9,6), Minutes int, Hours nvarchar(1000), Tags nvarchar(200));
INSERT @places VALUES
(N'Colombo', N'Galle Face Green', N'Colombo''s seafront promenade, popular at sunset for street food and kite flying.', 6.927100, 79.843800, 90, N'Open all day', N'Food,Beaches'),
(N'Colombo', N'Gangaramaya Temple', N'A mixed-architecture Buddhist temple and museum beside Beira Lake.', 6.916700, 79.855300, 60, N'06:00-22:00', N'Culture,History'),
(N'Colombo', N'Colombo National Museum', N'Sri Lanka''s largest museum, with the Kandyan throne and royal regalia.', 6.911500, 79.860700, 120, N'09:00-17:00 (closed Fri)', N'History,Culture'),
(N'Colombo', N'Mount Lavinia Beach', N'A golden beach south of the city, good for a relaxed evening.', 6.830000, 79.863000, 120, N'Open all day', N'Beaches,Food'),
(N'Kandy', N'Temple of the Sacred Tooth Relic', N'The Buddhist temple holding the relic of the tooth of the Buddha, a UNESCO site.', 7.293600, 80.641300, 90, N'05:30-20:00', N'Culture,History'),
(N'Kandy', N'Royal Botanic Gardens, Peradeniya', N'147 acres of orchids, palms and spice gardens beside the Mahaweli river.', 7.269700, 80.596300, 150, N'07:30-17:00', N'Nature'),
(N'Kandy', N'Kandy Lake', N'A scenic artificial lake in the middle of the hill capital.', 7.293100, 80.639500, 60, N'Open all day', N'Nature,Culture'),
(N'Kandy', N'Bahirawakanda Buddha Statue', N'A huge white Buddha with panoramic views over Kandy.', 7.297500, 80.628000, 60, N'06:00-19:00', N'Culture'),
(N'Galle', N'Galle Fort', N'A 16th-century Dutch fort with cafes, shops and ramparts on the sea.', 6.026800, 80.217000, 180, N'Open all day', N'History,Culture,Food'),
(N'Galle', N'Unawatuna Beach', N'A calm horseshoe bay popular for swimming and snorkelling.', 6.010000, 80.250000, 180, N'Open all day', N'Beaches'),
(N'Galle', N'Jungle Beach', N'A quiet cove reached by a short forest walk.', 6.020000, 80.260000, 120, N'Open all day', N'Beaches,Nature'),
(N'Galle', N'Japanese Peace Pagoda', N'A white stupa on a hill with views of Rumassala bay.', 6.017000, 80.245000, 60, N'06:00-18:00', N'Culture'),
(N'Nuwara Eliya', N'Gregory Lake', N'A lake in the hill country town with boat and pony rides.', 6.965000, 80.770000, 90, N'Open all day', N'Nature'),
(N'Nuwara Eliya', N'Horton Plains and World''s End', N'A high plateau trail ending at a 870 m cliff.', 6.803000, 80.801000, 240, N'06:00-16:00', N'Hiking,Nature,Wildlife'),
(N'Nuwara Eliya', N'Pedro Tea Estate', N'A working tea estate with factory tours and tastings.', 6.956000, 80.786000, 90, N'08:30-16:30', N'Food,Culture'),
(N'Nuwara Eliya', N'Hakgala Botanical Garden', N'A cool-climate garden at the foot of the Hakgala rock.', 6.927500, 80.823000, 120, N'07:30-17:00', N'Nature'),
(N'Matale', N'Sigiriya Rock Fortress', N'The 5th-century rock fortress and palace, a UNESCO World Heritage Site.', 7.957000, 80.760300, 240, N'07:00-17:30', N'History,Hiking,Adventure'),
(N'Matale', N'Dambulla Cave Temple', N'Five cave shrines with ancient Buddha statues and murals.', 7.856600, 80.649000, 120, N'07:00-19:00', N'Culture,History'),
(N'Matale', N'Pidurangala Rock', N'A sunrise hike with a classic view of Sigiriya.', 7.965000, 80.759000, 150, N'05:30-18:00', N'Hiking,Adventure,Nature'),
(N'Anuradhapura', N'Sri Maha Bodhi', N'The sacred fig tree grown from a branch of the Buddha''s bodhi tree.', 8.345000, 80.396000, 60, N'Open all day', N'Culture,History'),
(N'Anuradhapura', N'Ruwanwelisaya Stupa', N'A great white stupa from the 2nd century BC.', 8.351000, 80.396500, 60, N'Open all day', N'History,Culture'),
(N'Anuradhapura', N'Mihintale', N'The mountain where Buddhism is said to have reached Sri Lanka.', 8.350000, 80.510000, 150, N'06:00-18:00', N'History,Hiking'),
(N'Badulla', N'Nine Arch Bridge', N'A colonial-era railway viaduct in the jungle near Ella.', 6.876000, 81.060000, 60, N'Open all day', N'Nature,Adventure'),
(N'Badulla', N'Little Adam''s Peak', N'An easy hike above Ella with tea-estate views.', 6.867000, 81.047000, 120, N'Open all day', N'Hiking,Nature'),
(N'Badulla', N'Ella Rock', N'A challenging hike with sweeping views over the Ella gap.', 6.866000, 81.048000, 240, N'Open all day', N'Hiking,Adventure'),
(N'Trincomalee', N'Nilaveli Beach', N'A long white-sand beach, the gateway to Pigeon Island.', 8.700000, 81.180000, 180, N'Open all day', N'Beaches,Nature'),
(N'Trincomalee', N'Koneswaram Temple', N'A hilltop Hindu temple overlooking the bay.', 8.581000, 81.237000, 90, N'05:00-20:00', N'Culture,History'),
(N'Jaffna', N'Nallur Kandaswamy Temple', N'The most important Hindu temple in the north.', 9.674000, 80.030000, 90, N'04:30-18:00', N'Culture'),
(N'Jaffna', N'Jaffna Fort', N'A Portuguese-Dutch star fort by the lagoon.', 9.666700, 80.012500, 90, N'08:00-17:00', N'History'),
(N'Matara', N'Mirissa Beach', N'A palm-fringed beach with surf, cafes and sunsets.', 5.948000, 80.460000, 180, N'Open all day', N'Beaches,Food'),
(N'Matara', N'Mirissa Whale Watching', N'Boat trips from Mirissa harbour to see blue whales and dolphins.', 5.945000, 80.459000, 240, N'06:00-12:00 (Nov-Apr)', N'Wildlife,Adventure');

INSERT Districts (DistrictId, Name, IsActive)
SELECT NEWID(), d.District, 1 FROM (SELECT DISTINCT District FROM @places) d
WHERE NOT EXISTS (SELECT 1 FROM Districts x WHERE x.Name = d.District);
UPDATE Districts SET IsActive = 1 WHERE Name IN (SELECT District FROM @places);
UPDATE Districts SET IsActive = 0 WHERE Name NOT IN (SELECT District FROM @places);

INSERT Attractions (AttractionId, DistrictId, Name, Description, Latitude, Longitude, DefaultVisitMinutes, HoursSource, IsActive)
SELECT NEWID(), d.DistrictId, p.Name, p.Descr, p.Lat, p.Lng, p.Minutes, p.Hours, 1
FROM @places p JOIN Districts d ON d.Name = p.District
WHERE NOT EXISTS (SELECT 1 FROM Attractions a WHERE a.Name = p.Name AND a.DistrictId = d.DistrictId);
UPDATE a SET IsActive = 1
FROM Attractions a JOIN Districts d ON d.DistrictId = a.DistrictId JOIN @places p ON p.Name = a.Name AND p.District = d.Name;
UPDATE a SET IsActive = 0
FROM Attractions a WHERE NOT EXISTS (SELECT 1 FROM Districts d JOIN @places p ON p.District = d.Name WHERE d.DistrictId = a.DistrictId AND p.Name = a.Name);

INSERT AttractionInterests (AttractionId, InterestId)
SELECT a.AttractionId, i.InterestId
FROM @places p
JOIN Districts d ON d.Name = p.District
JOIN Attractions a ON a.Name = p.Name AND a.DistrictId = d.DistrictId
CROSS APPLY STRING_SPLIT(p.Tags, ',') t
JOIN Interests i ON i.Name = LTRIM(RTRIM(t.value))
WHERE NOT EXISTS (SELECT 1 FROM AttractionInterests ai WHERE ai.AttractionId = a.AttractionId AND ai.InterestId = i.InterestId);
COMMIT;

-- ---------------------------------------------------------------------------------------------
-- Part 2: public route locations. A trip's start/destination must be the exact coordinates of an
-- active catalogue location, so the app's starting points (TripAnchor.all in solomate-flutter) are seeded.
BEGIN TRAN;
DECLARE @anchors TABLE (District nvarchar(200), Name nvarchar(400), Lat decimal(9,6), Lng decimal(9,6));
INSERT @anchors VALUES
(N'Colombo', N'Colombo Fort', 6.934400, 79.850300),
(N'Kandy', N'Kandy city', 7.290600, 80.633700),
(N'Galle', N'Galle Fort', 6.026800, 80.217000),
(N'Nuwara Eliya', N'Nuwara Eliya', 6.949700, 80.789100),
(N'Badulla', N'Ella', 6.866700, 81.046600),
(N'Anuradhapura', N'Anuradhapura', 8.311400, 80.403700),
(N'Matale', N'Sigiriya', 7.957000, 80.760300),
(N'Trincomalee', N'Trincomalee', 8.587400, 81.215200),
(N'Jaffna', N'Jaffna', 9.661500, 80.025500),
(N'Matara', N'Mirissa', 5.948000, 80.459000);

INSERT Locations (LocationId, DistrictId, Name, Latitude, Longitude, IsActive)
SELECT NEWID(), d.DistrictId, a.Name, a.Lat, a.Lng, 1
FROM @anchors a JOIN Districts d ON d.Name = a.District AND d.IsActive = 1
WHERE NOT EXISTS (SELECT 1 FROM Locations l WHERE l.DistrictId = d.DistrictId AND l.Latitude = a.Lat AND l.Longitude = a.Lng);
COMMIT;

-- ---------------------------------------------------------------------------------------------
-- Part 3: ready-to-use demo accounts, already email-verified.
-- PUBLIC DEMO PASSWORD for every account below:  Demo@12345
-- (PBKDF2-SHA256 hash in the backend's own format; it only exists in local demo databases.)
-- Existing accounts with the same email are left untouched.
BEGIN TRAN;
DECLARE @hash nvarchar(max) = N'v1$pbkdf2-sha256$600000$NIH5e/Bh2a581iK3z+PZqg==$PgNbrLA0hBwlkehlzd386fS4fcBMyG5qoxx7QbQbhfc=';

DECLARE @accounts TABLE (Name nvarchar(150), Email nvarchar(256), Role nvarchar(50), Country nchar(2), City nvarchar(100), Bio nvarchar(500), Tags nvarchar(200));
INSERT @accounts VALUES
(N'SoloMate Admin',  N'admin@solomate.test',          N'SystemAdministrator', NULL, NULL, NULL, NULL),
(N'Lanka Tours Demo',N'provider@solomate.test',       N'ServiceProvider',     NULL, NULL, NULL, NULL),
(N'Team Traveler',   N'traveler@solomate.test',       N'Traveler', N'LK', N'Colombo',    N'Team test account.',                                   N'Culture,Food,Nature'),
(N'Aisha Perera',    N'demo.aisha@example.test',      N'Traveler', N'LK', N'Colombo',    N'Local who loves food trails and temple mornings.',     N'Food,Culture,History'),
(N'Kasun Fernando',  N'demo.kasun@example.test',      N'Traveler', N'LK', N'Kandy',      N'Weekend hiker, always up for a sunrise climb.',        N'Hiking,Nature,Adventure'),
(N'Maria Lopez',     N'demo.maria@example.test',      N'Traveler', N'ES', N'Madrid',     N'Solo traveller exploring Sri Lanka for three weeks.',  N'Beaches,Culture,Food'),
(N'Liam Walker',     N'demo.liam@example.test',       N'Traveler', N'GB', N'Manchester', N'Photographer chasing wildlife and railway journeys.',  N'Wildlife,Nature,Adventure'),
(N'Nimali Silva',    N'demo.nimali@example.test',     N'Traveler', N'LK', N'Galle',      N'Ex-guide who knows every corner of the south coast.',  N'History,Beaches,Culture');

INSERT Users (UserId, FullName, Email, PasswordHash, Role, IsEmailVerified, IsActive, CreatedAt, UpdatedAt)
SELECT NEWID(), a.Name, a.Email, @hash, a.Role, 1, 1, SYSUTCDATETIME(), SYSUTCDATETIME()
FROM @accounts a WHERE NOT EXISTS (SELECT 1 FROM Users u WHERE u.Email = a.Email);

-- Traveler profiles, discovery and interests so Connect Me / HelpMe have people to find.
INSERT Profiles (UserId, DisplayName, CountryCode, City, Bio, CreatedAtUtc, UpdatedAtUtc)
SELECT u.UserId, a.Name, a.Country, a.City, a.Bio, SYSUTCDATETIME(), SYSUTCDATETIME()
FROM @accounts a JOIN Users u ON u.Email = a.Email
WHERE a.Role = N'Traveler' AND NOT EXISTS (SELECT 1 FROM Profiles p WHERE p.UserId = u.UserId);

INSERT DiscoveryPreferences (UserId, DiscoveryEnabled, ShowOnlineStatus, NearMeEnabled, UpdatedAtUtc)
SELECT u.UserId, 1, 1, 0, SYSUTCDATETIME()
FROM @accounts a JOIN Users u ON u.Email = a.Email
WHERE a.Role = N'Traveler' AND NOT EXISTS (SELECT 1 FROM DiscoveryPreferences x WHERE x.UserId = u.UserId);

INSERT UserInterests (UserId, InterestId)
SELECT u.UserId, i.InterestId
FROM @accounts a
JOIN Users u ON u.Email = a.Email
CROSS APPLY STRING_SPLIT(a.Tags, ',') t
JOIN Interests i ON i.Name = LTRIM(RTRIM(t.value)) AND i.IsActive = 1
WHERE a.Role = N'Traveler' AND NOT EXISTS (SELECT 1 FROM UserInterests ui WHERE ui.UserId = u.UserId AND ui.InterestId = i.InterestId);
COMMIT;

SELECT (SELECT COUNT(*) FROM Districts WHERE IsActive = 1) AS Districts,
       (SELECT COUNT(*) FROM Attractions WHERE IsActive = 1) AS Attractions,
       (SELECT COUNT(*) FROM Interests WHERE IsActive = 1) AS Interests,
       (SELECT COUNT(*) FROM Users WHERE Email LIKE N'%@solomate.test' OR Email LIKE N'demo.%@example.test') AS DemoAccounts;
