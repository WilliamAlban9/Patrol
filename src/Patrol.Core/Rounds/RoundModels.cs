namespace Patrol.Core.Rounds;

/// <summary>Round of a published schedule as the supervisor sees it, with its mark if it has one.</summary>
public sealed record SupervisorRound(
    int RoundId,
    DateTime ShiftDate,
    string SlotName,
    DateTime StartsAt,
    DateTime EndsAt,
    string ClientCode,
    string ClientName,
    string Address,
    int RiskLevel,
    DateTime? MarkedAtUtc,
    int? DelayMinutes,
    bool? LocationAvailable)
{
    public bool IsMarked => MarkedAtUtc is not null;
}

/// <summary>Location delivered by the browser when marking, stored without validating it against the client.</summary>
public sealed record MarkLocation(bool Available, decimal? Latitude, decimal? Longitude, decimal? AccuracyMeters, DateTime? CapturedAtUtc)
{
    public static MarkLocation Unavailable { get; } = new(false, null, null, null, null);
}

/// <summary>What the supervisor sees: the shift in progress (if on duty) and the pending rounds of earlier shifts.</summary>
public sealed record SupervisorShiftView(
    DateTime Now,
    DateTime? ShiftStartsAt,
    DateTime? ShiftEndsAt,
    IReadOnlyList<SupervisorRound> Pending,
    IReadOnlyList<SupervisorRound> Current)
{
    public bool OnDuty => ShiftStartsAt is not null;
}
