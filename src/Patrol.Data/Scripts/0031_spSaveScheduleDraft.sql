-- Saves a generated schedule as a draft (RF-13 to RF-16). A previous draft of the same supervisor and week is
-- replaced with its slots, probabilities and client copy; a published schedule is never replaced.
CREATE OR ALTER PROCEDURE dbo.spSaveScheduleDraft
    @SupervisorId       int,
    @WeekStartDate      date,
    @IsElastic          bit,
    @DeficitTotal       decimal(9, 4),
    @Diagnostic         nvarchar(max),
    @MaxAttackerUtility float,
    @RandomSeed         bigint,
    @SolveMilliseconds  int,
    @LexStages          int,
    @Tolerance          float,
    @GeneratedByUserId  int,
    @Clients            dbo.ScheduleClientRows READONLY,
    @Slots              dbo.ScheduleSlotRows READONLY,
    @Coverage           dbo.CoverageRows READONLY
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRANSACTION;

    DECLARE @Id int, @Status varchar(20);
    SELECT @Id = Id, @Status = Status
    FROM dbo.WeeklySchedules WITH (UPDLOCK, HOLDLOCK)
    WHERE SupervisorId = @SupervisorId AND WeekStartDate = @WeekStartDate;

    IF @Status = 'Published'
        THROW 50020, 'A published schedule cannot be regenerated.', 1;

    IF @Id IS NULL
    BEGIN
        INSERT INTO dbo.WeeklySchedules (SupervisorId, WeekStartDate, Status, IsElastic, DeficitTotal, Diagnostic,
                                         MaxAttackerUtility, RandomSeed, SolveMilliseconds, LexStages, Tolerance,
                                         GeneratedByUserId, GeneratedAtUtc)
        VALUES (@SupervisorId, @WeekStartDate, 'Draft', @IsElastic, @DeficitTotal, @Diagnostic, @MaxAttackerUtility,
                @RandomSeed, @SolveMilliseconds, @LexStages, @Tolerance, @GeneratedByUserId, SYSUTCDATETIME());
        SET @Id = CAST(SCOPE_IDENTITY() AS int);
    END
    ELSE
    BEGIN
        DELETE FROM dbo.ScheduleClients WHERE WeeklyScheduleId = @Id;
        DELETE FROM dbo.ScheduleSlots WHERE WeeklyScheduleId = @Id;   -- probabilities are deleted in cascade
        UPDATE dbo.WeeklySchedules
        SET IsElastic = @IsElastic, DeficitTotal = @DeficitTotal, Diagnostic = @Diagnostic,
            MaxAttackerUtility = @MaxAttackerUtility, RandomSeed = @RandomSeed, SolveMilliseconds = @SolveMilliseconds,
            LexStages = @LexStages, Tolerance = @Tolerance, GeneratedByUserId = @GeneratedByUserId,
            GeneratedAtUtc = SYSUTCDATETIME(), ElasticApprovedByUserId = NULL, ElasticApprovedAtUtc = NULL
        WHERE Id = @Id;
    END;

    INSERT INTO dbo.ScheduleClients (WeeklyScheduleId, ClientId, PropertyTypeId, RiskLevel, ContractedRounds, ScheduledRounds)
    SELECT @Id, ClientId, PropertyTypeId, RiskLevel, ContractedRounds, ScheduledRounds
    FROM @Clients;

    INSERT INTO dbo.ScheduleSlots (WeeklyScheduleId, ShiftDate, TimeSlotId, StartsAt, EndsAt, Capacity)
    SELECT @Id, ShiftDate, TimeSlotId, StartsAt, EndsAt, Capacity
    FROM @Slots;

    INSERT INTO dbo.CoverageProbabilities (ScheduleSlotId, ClientId, Probability, IsSelected)
    SELECT ss.Id, c.ClientId, c.Probability, c.IsSelected
    FROM @Coverage AS c
    JOIN @Slots AS s ON s.SlotIndex = c.SlotIndex
    JOIN dbo.ScheduleSlots AS ss
        ON ss.WeeklyScheduleId = @Id AND ss.ShiftDate = s.ShiftDate AND ss.TimeSlotId = s.TimeSlotId;

    COMMIT TRANSACTION;
    SELECT @Id;
END;
