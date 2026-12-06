using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Patrol.Core.Clients;
using Patrol.Core.Configuration;

namespace Patrol.Web.Pages.Admin.Clients;

public class CreateModel(ClientService clientService, ICatalogRepository catalog) : PageModel
{
    [BindProperty]
    public ClientInput Input { get; set; } = new();

    public ClientFormLists Lists { get; private set; } = null!;

    public async Task OnGetAsync() => Lists = await ClientFormLists.LoadAsync(catalog);

    public async Task<IActionResult> OnPostAsync()
    {
        Lists = await ClientFormLists.LoadAsync(catalog);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await clientService.CreateAsync(Input.ToData());
        if (!result.IsSuccess)
        {
            ModelState.AddModelError(string.Empty, result.Error!.Message);
            return Page();
        }

        TempData["Message"] = $"Cliente {Input.Name.Trim()} registrado.";
        return RedirectToPage("Index");
    }
}
