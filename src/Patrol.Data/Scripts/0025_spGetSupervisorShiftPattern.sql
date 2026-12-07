-- Work pattern of a supervisor (RF-05), input of the weekly schedule.
CREATE OR ALTER PROCEDURE dbo.spGetSupervisorShiftPattern
    @SupervisorId int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ShiftStartTime, CAST(ShiftHours AS int) AS ShiftHours, CAST(RotationAnchorDate AS datetime2(0)) AS RotationAnchorDate,
           CAST(ShiftsOn AS int) AS ShiftsOn, CAST(ShiftsOff AS int) AS ShiftsOff
    FROM dbo.SupervisorShiftPatterns
    WHERE SupervisorId = @SupervisorId;
END;
