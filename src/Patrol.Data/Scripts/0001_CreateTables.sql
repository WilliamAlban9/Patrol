-- 0001 - Core tables of the MVP.
-- Conventions: English names, plural PascalCase tables, int identity keys, soft delete through IsActive.
-- Times of the schedule are local to the company time zone (CompanySettings.TimeZoneId);
-- event timestamps are stored in UTC and carry the "Utc" suffix.

-- One row per installation (one company per installation).
CREATE TABLE dbo.CompanySettings
(
    Id            tinyint       NOT NULL CONSTRAINT PK_CompanySettings PRIMARY KEY CONSTRAINT CK_CompanySettings_SingleRow CHECK (Id = 1),
    Name          nvarchar(150) NOT NULL,
    TimeZoneId    nvarchar(64)  NOT NULL,            -- IANA or Windows id, e.g. "America/Guayaquil"
    MinLatitude   decimal(9, 6) NOT NULL,
    MaxLatitude   decimal(9, 6) NOT NULL,
    MinLongitude  decimal(9, 6) NOT NULL,
    MaxLongitude  decimal(9, 6) NOT NULL,
    UpdatedAtUtc  datetime2(0)  NOT NULL CONSTRAINT DF_CompanySettings_UpdatedAtUtc DEFAULT SYSUTCDATETIME(),
    CONSTRAINT CK_CompanySettings_Bounds CHECK (MinLatitude < MaxLatitude AND MinLongitude < MaxLongitude)
);

CREATE TABLE dbo.Users
(
    Id              int           NOT NULL IDENTITY CONSTRAINT PK_Users PRIMARY KEY,
    UserName        nvarchar(50)  NOT NULL CONSTRAINT UQ_Users_UserName UNIQUE,
    FullName        nvarchar(150) NOT NULL,
    IdentityNumber  nvarchar(20)  NULL,
    Phone           nvarchar(20)  NULL,
    Email           nvarchar(150) NULL,
    Role            varchar(20)   NOT NULL CONSTRAINT CK_Users_Role CHECK (Role IN ('Admin', 'Supervisor')),
    PasswordHash    varchar(100)  NOT NULL,          -- BCrypt
    IsActive        bit           NOT NULL CONSTRAINT DF_Users_IsActive DEFAULT 1,
    CreatedAtUtc    datetime2(0)  NOT NULL CONSTRAINT DF_Users_CreatedAtUtc DEFAULT SYSUTCDATETIME()
);

CREATE TABLE dbo.PropertyTypes
(
    Id        int           NOT NULL IDENTITY CONSTRAINT PK_PropertyTypes PRIMARY KEY,
    Name      nvarchar(80)  NOT NULL CONSTRAINT UQ_PropertyTypes_Name UNIQUE,
    IsActive  bit           NOT NULL CONSTRAINT DF_PropertyTypes_IsActive DEFAULT 1
);

-- A zone belongs to one supervisor; a supervisor may have several zones.
-- Work pattern: shifts of ShiftHours starting at ShiftStartTime; a rotation of ShiftsOn service shifts
-- followed by ShiftsOff rest shifts, counted from RotationAnchorDate (a known service shift).
-- 24 x 24 = ShiftHours 24, ShiftsOn 1, ShiftsOff 1. Every day = ShiftsOn 1, ShiftsOff 0.
CREATE TABLE dbo.Zones
(
    Id                  int           NOT NULL IDENTITY CONSTRAINT PK_Zones PRIMARY KEY,
    Name                nvarchar(100) NOT NULL CONSTRAINT UQ_Zones_Name UNIQUE,
    Description         nvarchar(300) NULL,
    SupervisorId        int           NULL CONSTRAINT FK_Zones_Users REFERENCES dbo.Users (Id),
    ShiftStartTime      time(0)       NOT NULL CONSTRAINT DF_Zones_ShiftStartTime DEFAULT '08:00',
    ShiftHours          tinyint       NOT NULL CONSTRAINT DF_Zones_ShiftHours DEFAULT 24,
    RotationAnchorDate  date          NOT NULL,
    ShiftsOn            tinyint       NOT NULL CONSTRAINT DF_Zones_ShiftsOn DEFAULT 1,
    ShiftsOff           tinyint       NOT NULL CONSTRAINT DF_Zones_ShiftsOff DEFAULT 1,
    IsActive            bit           NOT NULL CONSTRAINT DF_Zones_IsActive DEFAULT 1,
    CONSTRAINT CK_Zones_ShiftHours CHECK (ShiftHours BETWEEN 1 AND 24),
    CONSTRAINT CK_Zones_Rotation CHECK (ShiftsOn >= 1)
);

CREATE TABLE dbo.Clients
(
    Id                       int           NOT NULL IDENTITY CONSTRAINT PK_Clients PRIMARY KEY,
    ZoneId                   int           NOT NULL CONSTRAINT FK_Clients_Zones REFERENCES dbo.Zones (Id),
    PropertyTypeId           int           NOT NULL CONSTRAINT FK_Clients_PropertyTypes REFERENCES dbo.PropertyTypes (Id),
    Name                     nvarchar(150) NOT NULL,
    Address                  nvarchar(300) NOT NULL,
    ContactName              nvarchar(150) NULL,
    Phone                    nvarchar(20)  NULL,
    Latitude                 decimal(9, 6) NOT NULL,
    Longitude                decimal(9, 6) NOT NULL,
    RiskLevel                tinyint       NOT NULL CONSTRAINT CK_Clients_RiskLevel CHECK (RiskLevel BETWEEN 1 AND 5),
    ContractedRoundsPerWeek  tinyint       NOT NULL CONSTRAINT CK_Clients_ContractedRounds CHECK (ContractedRoundsPerWeek <= 7),
    IsActive                 bit           NOT NULL CONSTRAINT DF_Clients_IsActive DEFAULT 1,
    CreatedAtUtc             datetime2(0)  NOT NULL CONSTRAINT DF_Clients_CreatedAtUtc DEFAULT SYSUTCDATETIME()
);
CREATE INDEX IX_Clients_ZoneId ON dbo.Clients (ZoneId) INCLUDE (IsActive, ContractedRoundsPerWeek);

-- Time slots are defined once for the company, as offsets inside a shift (EndTime may cross midnight).
CREATE TABLE dbo.TimeSlots
(
    Id         int          NOT NULL IDENTITY CONSTRAINT PK_TimeSlots PRIMARY KEY,
    Name       nvarchar(50) NOT NULL,
    StartTime  time(0)      NOT NULL,
    EndTime    time(0)      NOT NULL,
    SortOrder  tinyint      NOT NULL CONSTRAINT UQ_TimeSlots_SortOrder UNIQUE,
    IsActive   bit          NOT NULL CONSTRAINT DF_TimeSlots_IsActive DEFAULT 1,
    CONSTRAINT CK_TimeSlots_Range CHECK (StartTime <> EndTime)
);

-- Rounds one supervisor can make in a slot of a service shift. 0 = the zone does not use that slot.
-- The time of fixed-hour rounds (outside the model) is discounted here by the administrator.
CREATE TABLE dbo.ZoneTimeSlotCapacities
(
    ZoneId      int      NOT NULL CONSTRAINT FK_ZoneTimeSlotCapacities_Zones REFERENCES dbo.Zones (Id),
    TimeSlotId  int      NOT NULL CONSTRAINT FK_ZoneTimeSlotCapacities_TimeSlots REFERENCES dbo.TimeSlots (Id),
    Capacity    smallint NOT NULL CONSTRAINT CK_ZoneTimeSlotCapacities_Capacity CHECK (Capacity >= 0),
    CONSTRAINT PK_ZoneTimeSlotCapacities PRIMARY KEY (ZoneId, TimeSlotId)
);

-- Vulnerability weight per property type, day of week (ISO: 1 = Monday) of the shift and time slot.
CREATE TABLE dbo.VulnerabilityProfiles
(
    PropertyTypeId  int          NOT NULL CONSTRAINT FK_VulnerabilityProfiles_PropertyTypes REFERENCES dbo.PropertyTypes (Id),
    DayOfWeek       tinyint      NOT NULL CONSTRAINT CK_VulnerabilityProfiles_DayOfWeek CHECK (DayOfWeek BETWEEN 1 AND 7),
    TimeSlotId      int          NOT NULL CONSTRAINT FK_VulnerabilityProfiles_TimeSlots REFERENCES dbo.TimeSlots (Id),
    Weight          decimal(4, 3) NOT NULL CONSTRAINT CK_VulnerabilityProfiles_Weight CHECK (Weight BETWEEN 0 AND 1),
    CONSTRAINT PK_VulnerabilityProfiles PRIMARY KEY (PropertyTypeId, DayOfWeek, TimeSlotId)
);

-- One weekly schedule per zone and week (Monday to Sunday). Regenerating a draft replaces its children.
CREATE TABLE dbo.WeeklySchedules
(
    Id                    int            NOT NULL IDENTITY CONSTRAINT PK_WeeklySchedules PRIMARY KEY,
    ZoneId                int            NOT NULL CONSTRAINT FK_WeeklySchedules_Zones REFERENCES dbo.Zones (Id),
    WeekStartDate         date           NOT NULL,          -- Monday
    Status                varchar(20)    NOT NULL CONSTRAINT CK_WeeklySchedules_Status CHECK (Status IN ('Draft', 'Published')),
    IsElastic             bit            NOT NULL CONSTRAINT DF_WeeklySchedules_IsElastic DEFAULT 0,
    Diagnostic            nvarchar(max)  NULL,              -- cause of infeasibility, if any
    MaxAttackerUtility    float          NULL,              -- value of the linear program
    RandomSeed            bigint         NOT NULL,          -- makes the draw reproducible
    SolveMilliseconds     int            NULL,
    GeneratedByUserId     int            NOT NULL CONSTRAINT FK_WeeklySchedules_GeneratedBy REFERENCES dbo.Users (Id),
    GeneratedAtUtc        datetime2(0)   NOT NULL,
    ElasticApprovedByUserId int          NULL CONSTRAINT FK_WeeklySchedules_ElasticApprovedBy REFERENCES dbo.Users (Id),
    ElasticApprovedAtUtc  datetime2(0)   NULL,
    PublishedByUserId     int            NULL CONSTRAINT FK_WeeklySchedules_PublishedBy REFERENCES dbo.Users (Id),
    PublishedAtUtc        datetime2(0)   NULL,
    CONSTRAINT UQ_WeeklySchedules_ZoneWeek UNIQUE (ZoneId, WeekStartDate),
    CONSTRAINT CK_WeeklySchedules_Published CHECK (Status = 'Draft' OR (PublishedByUserId IS NOT NULL AND PublishedAtUtc IS NOT NULL)),
    CONSTRAINT CK_WeeklySchedules_ElasticApproval CHECK (Status = 'Draft' OR IsElastic = 0 OR ElasticApprovedByUserId IS NOT NULL)
);

-- Snapshot of the clients that entered the model, so later edits do not change a generated schedule.
-- ScheduledRounds < ContractedRounds only in an elastic schedule (the deficit shown to the administrator).
CREATE TABLE dbo.ScheduleClients
(
    WeeklyScheduleId  int     NOT NULL CONSTRAINT FK_ScheduleClients_WeeklySchedules REFERENCES dbo.WeeklySchedules (Id) ON DELETE CASCADE,
    ClientId          int     NOT NULL CONSTRAINT FK_ScheduleClients_Clients REFERENCES dbo.Clients (Id),
    PropertyTypeId    int     NOT NULL CONSTRAINT FK_ScheduleClients_PropertyTypes REFERENCES dbo.PropertyTypes (Id),
    RiskLevel         tinyint NOT NULL,
    ContractedRounds  tinyint NOT NULL,
    ScheduledRounds   tinyint NOT NULL,
    CONSTRAINT PK_ScheduleClients PRIMARY KEY (WeeklyScheduleId, ClientId),
    CONSTRAINT CK_ScheduleClients_Rounds CHECK (ScheduledRounds <= ContractedRounds)
);

-- Concrete slots of the week (a time slot on a given shift date), with the capacity used by the model.
-- Capacity is 0 on the rest shifts of the zone's supervisor.
CREATE TABLE dbo.ScheduleSlots
(
    Id                int          NOT NULL IDENTITY CONSTRAINT PK_ScheduleSlots PRIMARY KEY,
    WeeklyScheduleId  int          NOT NULL CONSTRAINT FK_ScheduleSlots_WeeklySchedules REFERENCES dbo.WeeklySchedules (Id) ON DELETE CASCADE,
    ShiftDate         date         NOT NULL,          -- date on which the shift starts (RN-02)
    TimeSlotId        int          NOT NULL CONSTRAINT FK_ScheduleSlots_TimeSlots REFERENCES dbo.TimeSlots (Id),
    StartsAt          datetime2(0) NOT NULL,          -- local time
    EndsAt            datetime2(0) NOT NULL,          -- local time
    Capacity          smallint     NOT NULL CONSTRAINT CK_ScheduleSlots_Capacity CHECK (Capacity >= 0),
    CONSTRAINT UQ_ScheduleSlots UNIQUE (WeeklyScheduleId, ShiftDate, TimeSlotId),
    CONSTRAINT CK_ScheduleSlots_Range CHECK (StartsAt < EndsAt)
);

-- Output of the model: coverage probability of each (client, slot) pair and whether the draw selected it.
CREATE TABLE dbo.CoverageProbabilities
(
    ScheduleSlotId  int   NOT NULL CONSTRAINT FK_CoverageProbabilities_ScheduleSlots REFERENCES dbo.ScheduleSlots (Id) ON DELETE CASCADE,
    ClientId        int   NOT NULL CONSTRAINT FK_CoverageProbabilities_Clients REFERENCES dbo.Clients (Id),
    Probability     float NOT NULL CONSTRAINT CK_CoverageProbabilities_Probability CHECK (Probability BETWEEN 0 AND 1),
    IsSelected      bit   NOT NULL CONSTRAINT DF_CoverageProbabilities_IsSelected DEFAULT 0,
    CONSTRAINT PK_CoverageProbabilities PRIMARY KEY (ScheduleSlotId, ClientId)
);

-- Rounds generated when the schedule is published (RF-17).
-- Status is not stored: it is derived from the mark, its delay and the end of the week (RN-11).
CREATE TABLE dbo.Rounds
(
    Id                int          NOT NULL IDENTITY CONSTRAINT PK_Rounds PRIMARY KEY,
    WeeklyScheduleId  int          NOT NULL CONSTRAINT FK_Rounds_WeeklySchedules REFERENCES dbo.WeeklySchedules (Id),
    ScheduleSlotId    int          NOT NULL CONSTRAINT FK_Rounds_ScheduleSlots REFERENCES dbo.ScheduleSlots (Id),
    ClientId          int          NOT NULL CONSTRAINT FK_Rounds_Clients REFERENCES dbo.Clients (Id),
    ShiftDate         date         NOT NULL,
    CONSTRAINT UQ_Rounds_SlotClient UNIQUE (ScheduleSlotId, ClientId)
);
CREATE INDEX IX_Rounds_ShiftDate ON dbo.Rounds (ShiftDate) INCLUDE (ClientId, ScheduleSlotId);

-- The mark of a round. One per round (RN-03); never edited or deleted (RN-01, enforced in 0002).
-- Location is stored as delivered by the browser, without validation (RN-09).
CREATE TABLE dbo.RoundMarks
(
    Id                 int           NOT NULL IDENTITY CONSTRAINT PK_RoundMarks PRIMARY KEY,
    RoundId            int           NOT NULL CONSTRAINT FK_RoundMarks_Rounds REFERENCES dbo.Rounds (Id)
                                     CONSTRAINT UQ_RoundMarks_RoundId UNIQUE,
    SupervisorId       int           NOT NULL CONSTRAINT FK_RoundMarks_Users REFERENCES dbo.Users (Id),
    MarkedAtUtc        datetime2(0)  NOT NULL CONSTRAINT DF_RoundMarks_MarkedAtUtc DEFAULT SYSUTCDATETIME(),  -- server time
    CapturedAtUtc      datetime2(0)  NULL,           -- device time reported by the browser; informative only
    DelayMinutes       int           NOT NULL CONSTRAINT CK_RoundMarks_Delay CHECK (DelayMinutes >= 0),
    LocationAvailable  bit           NOT NULL,
    Latitude           decimal(9, 6) NULL,
    Longitude          decimal(9, 6) NULL,
    AccuracyMeters     decimal(8, 1) NULL,
    PhotoPath          nvarchar(260) NULL,
    PhotoDeletedAtUtc  datetime2(0)  NULL,           -- photo retention of 12 months (RN-04)
    CONSTRAINT CK_RoundMarks_Location CHECK (
        (LocationAvailable = 1 AND Latitude IS NOT NULL AND Longitude IS NOT NULL)
        OR (LocationAvailable = 0 AND Latitude IS NULL AND Longitude IS NULL AND AccuracyMeters IS NULL))
);
