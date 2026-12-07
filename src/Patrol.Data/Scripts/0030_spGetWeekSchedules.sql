-- Every active supervisor with the state of his or her schedule for a week (null if not generated yet).
CREATE OR ALTER PROCEDURE dbo.spGetWeekSchedules
    @WeekStartDate date
AS
BEGIN
    SET NOCOUNT ON;
    SELECT u.Id AS SupervisorId, u.FullName AS SupervisorName, w.Id AS ScheduleId, w.Status, w.IsElastic,
           w.DeficitTotal, w.MaxAttackerUtility, w.LexStages, w.SolveMilliseconds, w.GeneratedAtUtc
    FROM dbo.Users AS u
    LEFT JOIN dbo.WeeklySchedules AS w ON w.SupervisorId = u.Id AND w.WeekStartDate = @WeekStartDate
    WHERE u.Role = 'Supervisor' AND u.IsActive = 1
    ORDER BY u.FullName;
END;
