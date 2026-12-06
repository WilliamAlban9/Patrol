using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Patrol.Core.Clients;
using Patrol.Core.Configuration;

namespace Patrol.Web.Pages.Admin.Clients;

public class EditModel(ClientService clientService, ICatalogRepository catalog) : PageModel
{
    [BindProperty]
    public ClientInput Input { get; set; } = new();

    public ClientFormLists Lists { get; private set; } = null!;

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var client = await clientService.GetAsync(id);
        if (client is null)
        {
            return NotFound();
        }

        Lists = await ClientFormLists.LoadAsync(catalog);
        Input = ClientInput.From(client);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int id)
    {
        Lists = await ClientFormLists.LoadAsync(catalog);
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await clientService.UpdateAsync(id, Input.ToData());
        if (!result.IsSuccess)
        {
            if (result.Error == ClientService.NotFound)
            {
                return NotFound();
            }

            ModelState.AddModelError(string.Empty, result.Error!.Message);
            return Page();
        }

        TempData["Message"] = $"Cliente {Input.Name.Trim()} actualizado.";
        return RedirectToPage("Index");
    }
}
