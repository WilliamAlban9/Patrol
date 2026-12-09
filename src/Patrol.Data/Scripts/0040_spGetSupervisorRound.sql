-- One round, only if it belongs to the published schedule of the supervisor (RF-22).
CREATE OR ALTER PROCEDURE dbo.spGetSupervisorRound
    @RoundId      int,
    @SupervisorId int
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
    WHERE r.Id = @RoundId AND w.SupervisorId = @SupervisorId AND w.Status = 'Published';
END;
