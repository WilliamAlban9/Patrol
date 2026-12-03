-- 0003 - Scheduling by supervisor, capacity parameters, deficit and account lockout.
-- The linear program is solved per supervisor with all their zones together, because the zones share the
-- supervisor's capacity. The work pattern and the slots in use move from the zones to the supervisor, and the
-- capacity of a slot is computed as floor((slot minutes - reserved minutes) / (average stay + average travel)).

-- 1. Work pattern of each supervisor (moved from Zones).
CREATE TABLE dbo.SupervisorShiftPatterns
(
    SupervisorId        int      NOT NULL CONSTRAINT PK_SupervisorShiftPatterns PRIMARY KEY
                                 CONSTRAINT FK_SupervisorShiftPatterns_Users REFERENCES dbo.Users (Id),
    ShiftStartTime      time(0)  NOT NULL CONSTRAINT DF_SupervisorShiftPatterns_ShiftStartTime DEFAULT '08:00',
    ShiftHours          tinyint  NOT NULL CONSTRAINT DF_SupervisorShiftPatterns_ShiftHours DEFAULT 24,
    RotationAnchorDate  date     NOT NULL,          -- a known service shift of the supervisor
    ShiftsOn            tinyint  NOT NULL CONSTRAINT DF_SupervisorShiftPatterns_ShiftsOn DEFAULT 1,
    ShiftsOff           tinyint  NOT NULL CONSTRAINT DF_SupervisorShiftPatterns_ShiftsOff DEFAULT 1,
    CONSTRAINT CK_SupervisorShiftPatterns_ShiftHours CHECK (ShiftHours BETWEEN 1 AND 24),
    CONSTRAINT CK_SupervisorShiftPatterns_Rotation CHECK (ShiftsOn >= 1)
);
GO

-- Keep the pattern of the first zone of each supervisor, if any data exists.
INSERT INTO dbo.SupervisorShiftPatterns (SupervisorId, ShiftStartTime, ShiftHours, RotationAnchorDate, ShiftsOn, ShiftsOff)
SELECT SupervisorId, ShiftStartTime, ShiftHours, RotationAnchorDate, ShiftsOn, ShiftsOff
FROM
(
    SELECT z.*, ROW_NUMBER() OVER (PARTITION BY z.SupervisorId ORDER BY z.Id) AS Position
    FROM dbo.Zones AS z
    WHERE z.SupervisorId IS NOT NULL
) AS firstZone
WHERE firstZone.Position = 1;
GO

ALTER TABLE dbo.Zones DROP CONSTRAINT
    DF_Zones_ShiftStartTime, DF_Zones_ShiftHours, DF_Zones_ShiftsOn, DF_Zones_ShiftsOff,
    CK_Zones_ShiftHours, CK_Zones_Rotation;
ALTER TABLE dbo.Zones DROP COLUMN ShiftStartTime, ShiftHours, RotationAnchorDate, ShiftsOn, ShiftsOff;
GO

-- 2. Slots used by each supervisor, with the minutes reserved for fixed-hour rounds and alarms.
-- A slot without a row is not used by the supervisor (capacity 0); rest shifts also have capacity 0.
CREATE TABLE dbo.SupervisorTimeSlots
(
    SupervisorId     int      NOT NULL CONSTRAINT FK_SupervisorTimeSlots_Users REFERENCES dbo.Users (Id),
    TimeSlotId       int      NOT NULL CONSTRAINT FK_SupervisorTimeSlots_TimeSlots REFERENCES dbo.TimeSlots (Id),
    ReservedMinutes  smallint NOT NULL CONSTRAINT DF_SupervisorTimeSlots_ReservedMinutes DEFAULT 0
                              CONSTRAINT CK_SupervisorTimeSlots_ReservedMinutes CHECK (ReservedMinutes >= 0),
    CONSTRAINT PK_SupervisorTimeSlots PRIMARY KEY (SupervisorId, TimeSlotId)
);
GO

DROP TABLE dbo.ZoneTimeSlotCapacities;
GO

-- 3. Parameters of the capacity formula. Declared assumptions until the company measures them:
-- average stay of 1 to 2 minutes (reported by the company); average travel still unknown.
ALTER TABLE dbo.CompanySettings ADD
    AverageStayMinutes   decimal(5, 1) NOT NULL CONSTRAINT DF_CompanySettings_AverageStayMinutes DEFAULT 2,
    AverageTravelMinutes decimal(5, 1) NOT NULL CONSTRAINT DF_CompanySettings_AverageTravelMinutes DEFAULT 10;
GO

ALTER TABLE dbo.CompanySettings ADD CONSTRAINT CK_CompanySettings_VisitMinutes
    CHECK (AverageStayMinutes >= 0 AND AverageTravelMinutes >= 0 AND AverageStayMinutes + AverageTravelMinutes > 0);
GO

-- 4. One weekly schedule per supervisor and week. The week is seven shifts starting on Monday at the start time
-- of the shift. The schedule stores the minimum total deficit (0 = strict schedule) and how it was solved.
IF EXISTS (SELECT 1 FROM dbo.WeeklySchedules)
    THROW 50010, 'WeeklySchedules must be empty before moving schedules from zones to supervisors.', 1;
GO

ALTER TABLE dbo.WeeklySchedules DROP CONSTRAINT UQ_WeeklySchedules_ZoneWeek, FK_WeeklySchedules_Zones;
ALTER TABLE dbo.WeeklySchedules DROP COLUMN ZoneId;
GO

ALTER TABLE dbo.WeeklySchedules ADD
    SupervisorId  int           NOT NULL CONSTRAINT FK_WeeklySchedules_Supervisor REFERENCES dbo.Users (Id),
    DeficitTotal  decimal(9, 4) NOT NULL CONSTRAINT DF_WeeklySchedules_DeficitTotal DEFAULT 0
                                CONSTRAINT CK_WeeklySchedules_DeficitTotal CHECK (DeficitTotal >= 0),
    LexStages     int           NULL,       -- linear programs of the lexicographic minimax
    Tolerance     float         NULL;       -- numerical tolerance used by the solver
GO

ALTER TABLE dbo.WeeklySchedules ADD CONSTRAINT UQ_WeeklySchedules_SupervisorWeek UNIQUE (SupervisorId, WeekStartDate);
GO

-- 5. Account lockout: 15 minutes after 5 failed sign-in attempts in a row.
ALTER TABLE dbo.Users ADD
    FailedLoginCount  tinyint      NOT NULL CONSTRAINT DF_Users_FailedLoginCount DEFAULT 0,
    LockoutEndUtc     datetime2(0) NULL;
GO
