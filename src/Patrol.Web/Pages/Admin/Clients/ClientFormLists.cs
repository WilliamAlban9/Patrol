using Microsoft.AspNetCore.Mvc.Rendering;
using Patrol.Core.Configuration;

namespace Patrol.Web.Pages.Admin.Clients;

/// <summary>Options of the client form: active zones (with their supervisor) and active property types.</summary>
public sealed class ClientFormLists
{
    public IReadOnlyList<SelectListItem> Zones { get; private init; } = [];

    public IReadOnlyList<SelectListItem> PropertyTypes { get; private init; } = [];

    public static async Task<ClientFormLists> LoadAsync(ICatalogRepository catalog)
    {
        var zones = await catalog.GetZonesAsync();
        var types = await catalog.GetPropertyTypesAsync();
        return new ClientFormLists
        {
            Zones = zones.Where(z => z.IsActive)
                .Select(z => new SelectListItem($"{z.Name} ({z.SupervisorName ?? "sin supervisor"})", z.Id.ToString()))
                .ToList(),
            PropertyTypes = types.Where(t => t.IsActive)
                .Select(t => new SelectListItem(t.Name, t.Id.ToString()))
                .ToList(),
        };
    }
}
