-- Copy of the clients that entered a weekly schedule, with contracted and scheduled rounds.
CREATE OR ALTER PROCEDURE dbo.spGetScheduleClients
    @WeeklyScheduleId int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT sc.ClientId, c.Code, c.Name, p.Name AS PropertyTypeName, CAST(sc.RiskLevel AS int) AS RiskLevel,
           CAST(sc.ContractedRounds AS int) AS ContractedRounds, CAST(sc.ScheduledRounds AS int) AS ScheduledRounds
    FROM dbo.ScheduleClients AS sc
    JOIN dbo.Clients AS c ON c.Id = sc.ClientId
    JOIN dbo.PropertyTypes AS p ON p.Id = sc.PropertyTypeId
    WHERE sc.WeeklyScheduleId = @WeeklyScheduleId
    ORDER BY sc.RiskLevel DESC, c.Code;
END;
