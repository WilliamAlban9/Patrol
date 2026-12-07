-- Table types used to save a whole draft schedule in one call (clients, slots and coverage).
IF TYPE_ID(N'dbo.ScheduleClientRows') IS NULL
    CREATE TYPE dbo.ScheduleClientRows AS TABLE
    (
        ClientId          int     NOT NULL PRIMARY KEY,
        PropertyTypeId    int     NOT NULL,
        RiskLevel         tinyint NOT NULL,
        ContractedRounds  tinyint NOT NULL,
        ScheduledRounds   tinyint NOT NULL
    );
GO

IF TYPE_ID(N'dbo.ScheduleSlotRows') IS NULL
    CREATE TYPE dbo.ScheduleSlotRows AS TABLE
    (
        SlotIndex   int          NOT NULL PRIMARY KEY,
        ShiftDate   date         NOT NULL,
        TimeSlotId  int          NOT NULL,
        StartsAt    datetime2(0) NOT NULL,
        EndsAt      datetime2(0) NOT NULL,
        Capacity    smallint     NOT NULL
    );
GO

IF TYPE_ID(N'dbo.CoverageRows') IS NULL
    CREATE TYPE dbo.CoverageRows AS TABLE
    (
        SlotIndex    int   NOT NULL,
        ClientId     int   NOT NULL,
        Probability  float NOT NULL,
        IsSelected   bit   NOT NULL,
        PRIMARY KEY (SlotIndex, ClientId)
    );
GO
