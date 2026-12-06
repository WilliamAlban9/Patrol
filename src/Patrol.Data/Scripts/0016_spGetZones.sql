-- Zones with their supervisor (RF-05), for lists and filters.
CREATE OR ALTER PROCEDURE dbo.spGetZones
AS
BEGIN
    SET NOCOUNT ON;
    SELECT z.Id, z.Name, z.SupervisorId, u.FullName AS SupervisorName, z.IsActive
    FROM dbo.Zones AS z
    LEFT JOIN dbo.Users AS u ON u.Id = z.SupervisorId
    ORDER BY z.Name;
END;
