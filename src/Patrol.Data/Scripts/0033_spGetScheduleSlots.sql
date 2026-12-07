-- Concrete slots of a weekly schedule, in time order.
CREATE OR ALTER PROCEDURE dbo.spGetScheduleSlots
    @WeeklyScheduleId int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ss.Id AS ScheduleSlotId, CAST(ss.ShiftDate AS datetime2(0)) AS ShiftDate, ss.TimeSlotId, t.Name AS SlotName,
           ss.StartsAt, ss.EndsAt, CAST(ss.Capacity AS int) AS Capacity
    FROM dbo.ScheduleSlots AS ss
    JOIN dbo.TimeSlots AS t ON t.Id = ss.TimeSlotId
    WHERE ss.WeeklyScheduleId = @WeeklyScheduleId
    ORDER BY ss.StartsAt;
END;
