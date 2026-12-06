using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Patrol.Core.Clients;
using Patrol.Core.Configuration;

namespace Patrol.Web.Pages.Admin.Clients;

public class IndexModel(ClientService clientService, ICatalogRepository catalog) : PageModel
{
    [BindProperty(SupportsGet = true)]
    public int? SupervisorId { get; set; }

    [BindProperty(SupportsGet = true)]
    public int? ZoneId { get; set; }

    [BindProperty(SupportsGet = true)]
    public bool IncludeInactive { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }

    [TempData]
    public string? Message { get; set; }

    public IReadOnlyList<ClientListItem> Clients { get; private set; } = [];

    public IReadOnlyList<SelectListItem> Supervisors { get; private set; } = [];

    public IReadOnlyList<SelectListItem> Zones { get; private set; } = [];

    public async Task OnGetAsync()
    {
        var zones = await catalog.GetZonesAsync();
        Supervisors = zones.Where(z => z.SupervisorId is not null)
            .DistinctBy(z => z.SupervisorId)
            .OrderBy(z => z.SupervisorName)
            .Select(z => new SelectListItem(z.SupervisorName, z.SupervisorId.ToString()))
            .ToList();
        Zones = zones.Select(z => new SelectListItem(z.Name, z.Id.ToString())).ToList();
        Clients = await clientService.ListAsync(new ClientFilter(SupervisorId, ZoneId, IncludeInactive, Search));
    }
}
