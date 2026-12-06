namespace Patrol.Core.Configuration;

/// <summary>Read access to the configuration used by clients and schedules. Implemented in Patrol.Data.</summary>
public interface ICatalogRepository
{
    Task<IReadOnlyList<ZoneItem>> GetZonesAsync();

    Task<IReadOnlyList<PropertyTypeItem>> GetPropertyTypesAsync();

    Task<CompanySettings?> GetCompanySettingsAsync();
}
