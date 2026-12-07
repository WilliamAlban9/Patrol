-- Active company slots used by a supervisor, with the minutes reserved outside the model (RF-10).
CREATE OR ALTER PROCEDURE dbo.spGetSupervisorTimeSlots
    @SupervisorId int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT t.Id AS TimeSlotId, t.StartTime, t.EndTime, CAST(s.ReservedMinutes AS int) AS ReservedMinutes
    FROM dbo.SupervisorTimeSlots AS s
    JOIN dbo.TimeSlots AS t ON t.Id = s.TimeSlotId
    WHERE s.SupervisorId = @SupervisorId AND t.IsActive = 1
    ORDER BY t.SortOrder;
END;
