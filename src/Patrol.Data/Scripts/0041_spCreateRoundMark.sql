-- Marks a round as made (RF-22, RN-03). One mark per round; the location is stored as delivered by the browser,
-- without validating it (RN-09). The server time is the time of the mark. Returns 1 if the mark was stored.
CREATE OR ALTER PROCEDURE dbo.spCreateRoundMark
    @RoundId           int,
    @SupervisorId      int,
    @CapturedAtUtc     datetime2(0),
    @DelayMinutes      int,
    @LocationAvailable bit,
    @Latitude          decimal(9, 6),
    @Longitude         decimal(9, 6),
    @AccuracyMeters    decimal(8, 1)
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO dbo.RoundMarks (RoundId, SupervisorId, CapturedAtUtc, DelayMinutes, LocationAvailable, Latitude, Longitude, AccuracyMeters)
    SELECT r.Id, @SupervisorId, @CapturedAtUtc, @DelayMinutes, @LocationAvailable,
           CASE WHEN @LocationAvailable = 1 THEN @Latitude END,
           CASE WHEN @LocationAvailable = 1 THEN @Longitude END,
           CASE WHEN @LocationAvailable = 1 THEN @AccuracyMeters END
    FROM dbo.Rounds AS r
    JOIN dbo.WeeklySchedules AS w ON w.Id = r.WeeklyScheduleId
    WHERE r.Id = @RoundId AND w.SupervisorId = @SupervisorId AND w.Status = 'Published'
      AND NOT EXISTS (SELECT 1 FROM dbo.RoundMarks AS m WHERE m.RoundId = r.Id);
    SELECT @@ROWCOUNT;
END;
