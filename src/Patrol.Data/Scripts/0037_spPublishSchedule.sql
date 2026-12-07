-- Publishes a draft (RF-17): creates one round per pair selected by the draw and locks the schedule. A strict draft
-- is published directly; an elastic one only if it was approved. Returns 1 if it was published.
CREATE OR ALTER PROCEDURE dbo.spPublishSchedule
    @Id     int,
    @UserId int
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;

    IF NOT EXISTS (SELECT 1 FROM dbo.WeeklySchedules WITH (UPDLOCK, HOLDLOCK)
                   WHERE Id = @Id AND Status = 'Draft' AND (IsElastic = 0 OR ElasticApprovedByUserId IS NOT NULL))
    BEGIN
        ROLLBACK TRANSACTION;
        SELECT 0;
        RETURN;
    END;

    INSERT INTO dbo.Rounds (WeeklyScheduleId, ScheduleSlotId, ClientId, ShiftDate)
    SELECT ss.WeeklyScheduleId, cp.ScheduleSlotId, cp.ClientId, ss.ShiftDate
    FROM dbo.CoverageProbabilities AS cp
    JOIN dbo.ScheduleSlots AS ss ON ss.Id = cp.ScheduleSlotId
    WHERE ss.WeeklyScheduleId = @Id AND cp.IsSelected = 1;

    UPDATE dbo.WeeklySchedules
    SET Status = 'Published', PublishedByUserId = @UserId, PublishedAtUtc = SYSUTCDATETIME()
    WHERE Id = @Id;

    COMMIT TRANSACTION;
    SELECT 1;
END;
