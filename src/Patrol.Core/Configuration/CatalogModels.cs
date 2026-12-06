namespace Patrol.Core.Configuration;

/// <summary>Zone with its supervisor (RF-05).</summary>
public sealed record ZoneItem(int Id, string Name, int? SupervisorId, string? SupervisorName, bool IsActive);

/// <summary>Property type, used for the vulnerability profile of a client.</summary>
public sealed record PropertyTypeItem(int Id, string Name, bool IsActive);

/// <summary>Data of the company that installs the system (RF-04) and the parameters of the capacity formula.</summary>
public sealed record CompanySettings(
    string Name,
    string TimeZoneId,
    decimal MinLatitude,
    decimal MaxLatitude,
    decimal MinLongitude,
    decimal MaxLongitude,
    decimal AverageStayMinutes,
    decimal AverageTravelMinutes);
