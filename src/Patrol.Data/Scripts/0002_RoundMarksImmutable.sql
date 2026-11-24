-- 0002 - RN-01: round marks are never edited or deleted.
-- The only change allowed is removing the photo after the retention period (RN-04).
CREATE OR ALTER TRIGGER dbo.TR_RoundMarks_PreventDelete
ON dbo.RoundMarks
INSTEAD OF DELETE
AS
BEGIN
    SET NOCOUNT ON;
    THROW 50001, 'Round marks cannot be deleted (RN-01).', 1;
END
GO

CREATE OR ALTER TRIGGER dbo.TR_RoundMarks_PreventUpdate
ON dbo.RoundMarks
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF UPDATE(RoundId) OR UPDATE(SupervisorId) OR UPDATE(MarkedAtUtc) OR UPDATE(CapturedAtUtc) OR UPDATE(DelayMinutes)
       OR UPDATE(LocationAvailable) OR UPDATE(Latitude) OR UPDATE(Longitude) OR UPDATE(AccuracyMeters)
    BEGIN
        THROW 50002, 'Round marks cannot be edited (RN-01).', 1;
    END
END
GO
