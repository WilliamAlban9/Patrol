using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Patrol.Web.Pages.Account;

public class LoginModel : PageModel
{
    [BindProperty]
    public LoginInput Input { get; set; } = new();

    public string? ReturnUrl { get; private set; }

    public void OnGet(string? returnUrl = null) => ReturnUrl = returnUrl;

    public IActionResult OnPost(string? returnUrl = null)
    {
        ReturnUrl = returnUrl;
        if (!ModelState.IsValid)
        {
            return Page();
        }

        // User validation against the database (RF-01) is added in iteration 1.
        ModelState.AddModelError(string.Empty, "El inicio de sesión todavía no está disponible.");
        return Page();
    }

    public sealed class LoginInput
    {
        [Required(ErrorMessage = "Ingrese su usuario.")]
        public string UserName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ingrese su contraseña.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
    }
}
