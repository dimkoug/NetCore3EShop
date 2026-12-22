using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace ShopProject.MVC.Areas.Identity.Pages.Account
{
    /// <summary>The link itself is only in the email; here it would let anyone confirm any address.</summary>
    [AllowAnonymous]
    public class RegisterConfirmationModel : PageModel
    {
    }
}
