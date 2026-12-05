-- Sample configuration data for development and demonstration. It is NOT a migration: run it by hand in
-- SQL Server Management Studio on the development database, after creating the supervisors sup1 and sup2 from the
-- web application. It can be run again: it only adds what is missing and resets the supervisor configuration.
-- Every value is an illustrative assumption until the company measures it (stay and travel times, vulnerability).

SET XACT_ABORT ON;
SET NOCOUNT ON;
BEGIN TRANSACTION;

DECLARE @Sup1 int = (SELECT Id FROM dbo.Users WHERE UserName = N'sup1' AND Role = 'Supervisor');
DECLARE @Sup2 int = (SELECT Id FROM dbo.Users WHERE UserName = N'sup2' AND Role = 'Supervisor');
IF @Sup1 IS NULL OR @Sup2 IS NULL
    THROW 50100, 'Create the supervisors sup1 and sup2 from the web application before running this script.', 1;

-- 1. Company: time zone, coordinate bounds (north of Quito to Ibarra) and the parameters of the capacity formula:
--    stay 2 minutes (reported by the company) and travel 10 minutes (assumption, still to be measured).
MERGE dbo.CompanySettings AS target
USING (SELECT 1 AS Id) AS source ON target.Id = source.Id
WHEN MATCHED THEN UPDATE SET
    Name = N'Empresa de ejemplo', TimeZoneId = N'America/Guayaquil',
    MinLatitude = -0.400000, MaxLatitude = 0.400000, MinLongitude = -78.700000, MaxLongitude = -78.000000,
    AverageStayMinutes = 2, AverageTravelMinutes = 10, UpdatedAtUtc = SYSUTCDATETIME()
WHEN NOT MATCHED THEN INSERT (Id, Name, TimeZoneId, MinLatitude, MaxLatitude, MinLongitude, MaxLongitude,
                              AverageStayMinutes, AverageTravelMinutes)
    VALUES (1, N'Empresa de ejemplo', N'America/Guayaquil', -0.400000, 0.400000, -78.700000, -78.000000, 2, 10);

-- 2. Property types.
INSERT INTO dbo.PropertyTypes (Name)
SELECT v.Name
FROM (VALUES (N'Vivienda'), (N'Local comercial'), (N'Bodega o industria'), (N'Oficina')) AS v (Name)
WHERE NOT EXISTS (SELECT 1 FROM dbo.PropertyTypes AS p WHERE p.Name = v.Name);

-- 3. Company slots: 24 slots of one hour, in shift order from 08:00 to 08:00.
WITH hours AS (SELECT TOP (24) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1 AS n FROM sys.all_objects)
INSERT INTO dbo.TimeSlots (Name, StartTime, EndTime, SortOrder)
SELECT FORMAT(DATEADD(HOUR, 8 + n, CAST('00:00' AS datetime)), 'HH:mm') + N'-'
           + FORMAT(DATEADD(HOUR, 9 + n, CAST('00:00' AS datetime)), 'HH:mm'),
       CAST(DATEADD(HOUR, 8 + n, CAST('00:00' AS datetime)) AS time(0)),
       CAST(DATEADD(HOUR, 9 + n, CAST('00:00' AS datetime)) AS time(0)),
       n + 1
FROM hours
WHERE NOT EXISTS (SELECT 1 FROM dbo.TimeSlots);

-- 4. Vulnerability by property type, day of the week (1 = Monday ... 7 = Sunday) and slot. Illustrative profiles:
--    housing is exposed while empty (working hours); shops, warehouses and offices while closed (night), and
--    warehouses and offices also during the weekend. Every weight is above 0.
DELETE FROM dbo.VulnerabilityProfiles;

WITH days AS (SELECT TOP (7) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS d FROM sys.all_objects),
     grid AS
     (
         SELECT p.Id AS PropertyTypeId, p.Name, days.d AS DayOfWeek, s.Id AS TimeSlotId,
                DATEPART(HOUR, s.StartTime) AS h
         FROM dbo.PropertyTypes AS p
         CROSS JOIN days
         CROSS JOIN dbo.TimeSlots AS s
         WHERE p.Name IN (N'Vivienda', N'Local comercial', N'Bodega o industria', N'Oficina')
     )
INSERT INTO dbo.VulnerabilityProfiles (PropertyTypeId, DayOfWeek, TimeSlotId, Weight)
SELECT PropertyTypeId, DayOfWeek, TimeSlotId,
       CASE Name
           WHEN N'Vivienda' THEN
               CASE WHEN h BETWEEN 8 AND 17 THEN 0.9 WHEN h BETWEEN 18 AND 21 THEN 0.5 ELSE 0.3 END
           WHEN N'Local comercial' THEN
               CASE WHEN h >= 22 OR h < 6 THEN 0.9 WHEN h >= 19 OR h < 8 THEN 0.6 WHEN h < 10 THEN 0.4 ELSE 0.2 END
           WHEN N'Bodega o industria' THEN
               CASE WHEN h >= 22 OR h < 6 THEN 1.0 WHEN DayOfWeek >= 6 THEN 0.8
                    WHEN h >= 18 OR h < 8 THEN 0.7 ELSE 0.3 END
           ELSE -- Oficina
               CASE WHEN h >= 22 OR h < 6 THEN 0.8 WHEN DayOfWeek >= 6 THEN 0.8
                    WHEN h >= 18 OR h < 8 THEN 0.6 ELSE 0.2 END
       END
FROM grid;

-- 5. Zones of each supervisor (sectors of the case study).
INSERT INTO dbo.Zones (Name, Description, SupervisorId)
SELECT v.Name, v.Description, v.SupervisorId
FROM (VALUES (N'San Antonio 1', N'Sector de ejemplo', @Sup1),
             (N'La Pampa', N'Sector de ejemplo', @Sup1),
             (N'Quito', N'Sector de ejemplo', @Sup1),
             (N'San Antonio 2', N'Sector de ejemplo', @Sup2),
             (N'Pomasqui', N'Sector de ejemplo', @Sup2),
             (N'Calderón e Ibarra', N'Sector de ejemplo', @Sup2)) AS v (Name, Description, SupervisorId)
WHERE NOT EXISTS (SELECT 1 FROM dbo.Zones AS z WHERE z.Name = v.Name);

-- 6. Work pattern 24 x 24 from 08:00. sup1 is on duty on Monday 7 December 2026 and sup2 on the next day, so they
--    alternate and each one has 3 or 4 service shifts per week.
DELETE FROM dbo.SupervisorShiftPatterns WHERE SupervisorId IN (@Sup1, @Sup2);
INSERT INTO dbo.SupervisorShiftPatterns (SupervisorId, ShiftStartTime, ShiftHours, RotationAnchorDate, ShiftsOn, ShiftsOff)
VALUES (@Sup1, '08:00', 24, '2026-12-07', 1, 1),
       (@Sup2, '08:00', 24, '2026-12-08', 1, 1);

-- 7. Slots used by each supervisor: all of them. The slots that start at 01:00 and 04:00 keep 20 minutes for
--    fixed-hour rounds, which are outside the model: capacity ⌊(60 − 20) / (2 + 10)⌋ = 3 instead of 5.
DELETE FROM dbo.SupervisorTimeSlots WHERE SupervisorId IN (@Sup1, @Sup2);
INSERT INTO dbo.SupervisorTimeSlots (SupervisorId, TimeSlotId, ReservedMinutes)
SELECT u.Id, s.Id, CASE WHEN DATEPART(HOUR, s.StartTime) IN (1, 4) THEN 20 ELSE 0 END
FROM dbo.TimeSlots AS s
CROSS JOIN (VALUES (@Sup1), (@Sup2)) AS u (Id);

COMMIT TRANSACTION;

SELECT
    (SELECT COUNT(*) FROM dbo.PropertyTypes) AS PropertyTypes,
    (SELECT COUNT(*) FROM dbo.TimeSlots) AS TimeSlots,
    (SELECT COUNT(*) FROM dbo.VulnerabilityProfiles) AS VulnerabilityProfiles,
    (SELECT COUNT(*) FROM dbo.Zones) AS Zones,
    (SELECT COUNT(*) FROM dbo.SupervisorShiftPatterns) AS ShiftPatterns,
    (SELECT COUNT(*) FROM dbo.SupervisorTimeSlots) AS SupervisorTimeSlots;
