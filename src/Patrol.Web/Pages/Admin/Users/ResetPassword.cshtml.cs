using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Patrol.Core.Users;

namespace Patrol.Web.Pages.Admin.Users;

public class ResetPasswordModel(UserService userService) : PageModel
{
    [BindProperty]
    public ResetInput Input { get; set; } = new();

    public string UserName { get; private set; } = string.Empty;

    public string FullName { get; private set; } = string.Empty;

    public async Task<IActionResult> OnGetAsync(int id) => await LoadAsync(id) ? Page() : NotFound();

    public async Task<IActionResult> OnPostAsync(int id)
    {
        if (!await LoadAsync(id))
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var result = await userService.ResetPasswordAsync(id, Input.NewPassword);
        if (!result.IsSuccess)
        {
            ModelState.AddModelError(string.Empty, result.Error!.Message);
            return Page();
        }

        TempData["Message"] = $"Contraseña de {UserName} restablecida.";
        return RedirectToPage("Index");
    }

    private async Task<bool> LoadAsync(int id)
    {
        var user = await userService.GetAsync(id);
        if (user is null)
        {
            return false;
        }

        UserName = user.UserName;
        FullName = user.FullName;
        return true;
    }

    public sealed class ResetInput
    {
        [Required(ErrorMessage = "Ingrese la nueva contraseña.")]
        [MinLength(SignInService.MinimumPasswordLength, ErrorMessage = "La contraseña debe tener al menos 8 caracteres.")]
        [DataType(DataType.Password)]
        public string NewPassword { get; set; } = string.Empty;

        [Required(ErrorMessage = "Repita la contraseña.")]
        [Compare(nameof(NewPassword), ErrorMessage = "Las contraseñas no coinciden.")]
        [DataType(DataType.Password)]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
