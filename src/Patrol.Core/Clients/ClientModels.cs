namespace Patrol.Core.Clients;

/// <summary>Row of the client list.</summary>
public sealed record ClientListItem(
    int Id,
    string Name,
    string ZoneName,
    string SupervisorName,
    string PropertyTypeName,
    int RiskLevel,
    int ContractedRoundsPerWeek,
    bool IsActive);

/// <summary>Client as stored, for the edit page.</summary>
public sealed record ClientDetails(
    int Id,
    int ZoneId,
    int PropertyTypeId,
    string Name,
    string Address,
    string? ContactName,
    string? Phone,
    decimal Latitude,
    decimal Longitude,
    int RiskLevel,
    int ContractedRoundsPerWeek,
    bool IsActive);

/// <summary>Data entered by the administrator to create or edit a client (RF-06, RF-08, RF-09).</summary>
public sealed record ClientData(
    int ZoneId,
    int PropertyTypeId,
    string Name,
    string Address,
    string? ContactName,
    string? Phone,
    decimal Latitude,
    decimal Longitude,
    int RiskLevel,
    int ContractedRoundsPerWeek,
    bool IsActive);

/// <summary>Optional filters of the client list.</summary>
public sealed record ClientFilter(int? SupervisorId, int? ZoneId, bool IncludeInactive);
