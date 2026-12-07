-- Clients that enter the schedule of a supervisor: active, in active zones of the supervisor and with rounds (RF-08).
CREATE OR ALTER PROCEDURE dbo.spGetSupervisorClients
    @SupervisorId int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT c.Id, c.Name, c.PropertyTypeId, CAST(c.RiskLevel AS int) AS RiskLevel,
           CAST(c.ContractedRoundsPerWeek AS int) AS ContractedRoundsPerWeek
    FROM dbo.Clients AS c
    JOIN dbo.Zones AS z ON z.Id = c.ZoneId
    WHERE z.SupervisorId = @SupervisorId AND z.IsActive = 1 AND c.IsActive = 1 AND c.ContractedRoundsPerWeek > 0
    ORDER BY c.Id;
END;
