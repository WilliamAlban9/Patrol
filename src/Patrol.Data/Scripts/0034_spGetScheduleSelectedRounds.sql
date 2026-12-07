-- Pairs selected by the draw of a weekly schedule, with the client code, name and risk used by the model.
CREATE OR ALTER PROCEDURE dbo.spGetScheduleSelectedRounds
    @WeeklyScheduleId int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT cp.ScheduleSlotId, cp.ClientId, c.Code AS ClientCode, c.Name AS ClientName, CAST(sc.RiskLevel AS int) AS RiskLevel
    FROM dbo.CoverageProbabilities AS cp
    JOIN dbo.ScheduleSlots AS ss ON ss.Id = cp.ScheduleSlotId
    JOIN dbo.Clients AS c ON c.Id = cp.ClientId
    JOIN dbo.ScheduleClients AS sc ON sc.WeeklyScheduleId = ss.WeeklyScheduleId AND sc.ClientId = cp.ClientId
    WHERE ss.WeeklyScheduleId = @WeeklyScheduleId AND cp.IsSelected = 1
    ORDER BY ss.StartsAt, sc.RiskLevel DESC, c.Code;
END;
