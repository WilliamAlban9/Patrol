-- Explicit approval of an elastic draft by the administrator (RF-16, RN-08). Returns 1 if it was approved.
CREATE OR ALTER PROCEDURE dbo.spApproveElasticSchedule
    @Id     int,
    @UserId int
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.WeeklySchedules
    SET ElasticApprovedByUserId = @UserId, ElasticApprovedAtUtc = SYSUTCDATETIME()
    WHERE Id = @Id AND Status = 'Draft' AND IsElastic = 1;
    SELECT @@ROWCOUNT;
END;
