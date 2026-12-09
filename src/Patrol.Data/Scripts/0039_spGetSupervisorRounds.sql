-- Rounds of the published schedule of a supervisor for a week, with their mark if any (RF-20, RF-21).
-- The filter by supervisor is here and not in the page: a supervisor only ever receives his or her own rounds.
CREATE OR ALTER PROCEDURE dbo.spGetSupervisorRounds
    @SupervisorId  int,
    @WeekStartDate date
AS
BEGIN
    SET NOCOUNT ON;
    SELECT r.Id AS RoundId, CAST(r.ShiftDate AS datetime2(0)) AS ShiftDate, t.Name AS SlotName, ss.StartsAt, ss.EndsAt,
           c.Code AS ClientCode, c.Name AS ClientName, c.Address, CAST(sc.RiskLevel AS int) AS RiskLevel,
           m.MarkedAtUtc, m.DelayMinutes, m.LocationAvailable
    FROM dbo.Rounds AS r
    JOIN dbo.WeeklySchedules AS w ON w.Id = r.WeeklyScheduleId
    JOIN dbo.ScheduleSlots AS ss ON ss.Id = r.ScheduleSlotId
    JOIN dbo.TimeSlots AS t ON t.Id = ss.TimeSlotId
    JOIN dbo.Clients AS c ON c.Id = r.ClientId
    JOIN dbo.ScheduleClients AS sc ON sc.WeeklyScheduleId = w.Id AND sc.ClientId = r.ClientId
    LEFT JOIN dbo.RoundMarks AS m ON m.RoundId = r.Id
    WHERE w.SupervisorId = @SupervisorId AND w.WeekStartDate = @WeekStartDate AND w.Status = 'Published'
    ORDER BY ss.StartsAt;
END;
