-- Client list for the administrator (RF-06), with optional filters by supervisor and zone.
CREATE OR ALTER PROCEDURE dbo.spGetClients
    @SupervisorId    int = NULL,
    @ZoneId          int = NULL,
    @IncludeInactive bit = 0
AS
BEGIN
    SET NOCOUNT ON;
    SELECT c.Id, c.Name, z.Name AS ZoneName, ISNULL(u.FullName, N'Sin supervisor') AS SupervisorName,
           p.Name AS PropertyTypeName, CAST(c.RiskLevel AS int) AS RiskLevel,
           CAST(c.ContractedRoundsPerWeek AS int) AS ContractedRoundsPerWeek, c.IsActive
    FROM dbo.Clients AS c
    JOIN dbo.Zones AS z ON z.Id = c.ZoneId
    JOIN dbo.PropertyTypes AS p ON p.Id = c.PropertyTypeId
    LEFT JOIN dbo.Users AS u ON u.Id = z.SupervisorId
    WHERE (@SupervisorId IS NULL OR z.SupervisorId = @SupervisorId)
      AND (@ZoneId IS NULL OR c.ZoneId = @ZoneId)
      AND (@IncludeInactive = 1 OR c.IsActive = 1)
    ORDER BY z.Name, c.Name;
END;
