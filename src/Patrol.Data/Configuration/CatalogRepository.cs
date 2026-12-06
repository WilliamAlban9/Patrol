using Patrol.Core.Configuration;

namespace Patrol.Data.Configuration;

/// <summary>Configuration lists through stored procedures (scripts 0016 to 0018).</summary>
public sealed class CatalogRepository(StoredProcedureExecutor executor) : ICatalogRepository
{
    public Task<IReadOnlyList<ZoneItem>> GetZonesAsync() => executor.QueryAsync<ZoneItem>("dbo.spGetZones");

    public Task<IReadOnlyList<PropertyTypeItem>> GetPropertyTypesAsync() =>
        executor.QueryAsync<PropertyTypeItem>("dbo.spGetPropertyTypes");

    public Task<CompanySettings?> GetCompanySettingsAsync() =>
        executor.QuerySingleOrDefaultAsync<CompanySettings>("dbo.spGetCompanySettings");
}
