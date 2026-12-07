namespace Patrol.Core.Schedules;

/// <summary>Work pattern of a supervisor as stored (SupervisorShiftPatterns).</summary>
public sealed record ShiftPatternRow(TimeSpan ShiftStartTime, int ShiftHours, DateTime RotationAnchorDate, int ShiftsOn, int ShiftsOff);

/// <summary>A company slot used by a supervisor, with the minutes reserved for fixed-hour rounds and alarms.</summary>
public sealed record SupervisorSlotRow(int TimeSlotId, TimeSpan StartTime, TimeSpan EndTime, int ReservedMinutes);

/// <summary>Active client of the supervisor's active zones, with contracted rounds.</summary>
public sealed record SchedulableClient(int Id, string Code, string Name, int PropertyTypeId, int RiskLevel, int ContractedRoundsPerWeek);

/// <summary>Vulnerability weight of a property type on a day of the week (1 = Monday) and slot.</summary>
public sealed record VulnerabilityRow(int PropertyTypeId, int DayOfWeek, int TimeSlotId, decimal Weight);

/// <summary>Everything the model needs from the database for one supervisor.</summary>
public sealed record SchedulingInputs(
    ShiftPatternRow? Pattern,
    IReadOnlyList<SupervisorSlotRow> Slots,
    IReadOnlyList<SchedulableClient> Clients,
    IReadOnlyList<VulnerabilityRow> Vulnerability);

/// <summary>Copy of a client that entered the model, with the rounds drawn for the week.</summary>
public sealed record DraftClient(int ClientId, int PropertyTypeId, int RiskLevel, int ContractedRounds, int ScheduledRounds);

/// <summary>Concrete slot of the week used by the model. SlotIndex links it with its coverage rows.</summary>
public sealed record DraftSlot(int SlotIndex, DateTime ShiftDate, int TimeSlotId, DateTime StartsAt, DateTime EndsAt, int Capacity);

/// <summary>Probability of a (client, slot) pair and whether the draw selected it.</summary>
public sealed record DraftCoverage(int SlotIndex, int ClientId, double Probability, bool IsSelected);

/// <summary>A generated schedule before it is saved as a draft.</summary>
public sealed record ScheduleDraft(
    int SupervisorId,
    DateTime WeekStartDate,
    bool IsElastic,
    decimal DeficitTotal,
    string? Diagnostic,
    double MaxAttackerUtility,
    long RandomSeed,
    int SolveMilliseconds,
    int LexStages,
    double Tolerance,
    int GeneratedByUserId,
    IReadOnlyList<DraftClient> Clients,
    IReadOnlyList<DraftSlot> Slots,
    IReadOnlyList<DraftCoverage> Coverage);

/// <summary>State of the schedule of each supervisor for a given week (null fields: not generated yet).</summary>
public sealed record WeekScheduleStatus(
    int SupervisorId,
    string SupervisorName,
    int? ScheduleId,
    string? Status,
    bool? IsElastic,
    decimal? DeficitTotal,
    double? MaxAttackerUtility,
    int? LexStages,
    int? SolveMilliseconds,
    DateTime? GeneratedAtUtc);

/// <summary>Values of the Status column.</summary>
public static class ScheduleStatus
{
    public const string Draft = "Draft";
    public const string Published = "Published";
}

/// <summary>Header of a saved schedule with the names of the users involved.</summary>
public sealed record ScheduleHeader(
    int Id,
    int SupervisorId,
    string SupervisorName,
    DateTime WeekStartDate,
    string Status,
    bool IsElastic,
    decimal DeficitTotal,
    string? Diagnostic,
    double? MaxAttackerUtility,
    long RandomSeed,
    int? SolveMilliseconds,
    int? LexStages,
    double? Tolerance,
    DateTime GeneratedAtUtc,
    string GeneratedByName,
    DateTime? ElasticApprovedAtUtc,
    string? ElasticApprovedByName,
    DateTime? PublishedAtUtc,
    string? PublishedByName);

/// <summary>Concrete slot of a saved schedule.</summary>
public sealed record ScheduleSlotView(int ScheduleSlotId, DateTime ShiftDate, int TimeSlotId, string SlotName, DateTime StartsAt, DateTime EndsAt, int Capacity);

/// <summary>Round selected by the draw, with the client data shown in the grid.</summary>
public sealed record ScheduledRoundView(int ScheduleSlotId, int ClientId, string ClientCode, string ClientName, int RiskLevel);

/// <summary>Client copy of a saved schedule, with contracted and scheduled rounds.</summary>
public sealed record ScheduleClientView(int ClientId, string Code, string Name, string PropertyTypeName, int RiskLevel, int ContractedRounds, int ScheduledRounds);

/// <summary>Everything the detail page shows.</summary>
public sealed record ScheduleView(
    ScheduleHeader Header,
    IReadOnlyList<ScheduleSlotView> Slots,
    IReadOnlyList<ScheduledRoundView> Rounds,
    IReadOnlyList<ScheduleClientView> Clients);
