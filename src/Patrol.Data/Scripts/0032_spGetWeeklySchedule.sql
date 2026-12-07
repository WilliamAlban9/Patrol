-- Header of a weekly schedule with the names of the users who generated, approved and published it (RF-16).
CREATE OR ALTER PROCEDURE dbo.spGetWeeklySchedule
    @Id int
AS
BEGIN
    SET NOCOUNT ON;
    SELECT w.Id, w.SupervisorId, s.FullName AS SupervisorName, CAST(w.WeekStartDate AS datetime2(0)) AS WeekStartDate,
           w.Status, w.IsElastic, w.DeficitTotal, w.Diagnostic, w.MaxAttackerUtility, w.RandomSeed, w.SolveMilliseconds,
           w.LexStages, w.Tolerance, w.GeneratedAtUtc, g.FullName AS GeneratedByName,
           w.ElasticApprovedAtUtc, a.FullName AS ElasticApprovedByName, w.PublishedAtUtc, p.FullName AS PublishedByName
    FROM dbo.WeeklySchedules AS w
    JOIN dbo.Users AS s ON s.Id = w.SupervisorId
    JOIN dbo.Users AS g ON g.Id = w.GeneratedByUserId
    LEFT JOIN dbo.Users AS a ON a.Id = w.ElasticApprovedByUserId
    LEFT JOIN dbo.Users AS p ON p.Id = w.PublishedByUserId
    WHERE w.Id = @Id;
END;
