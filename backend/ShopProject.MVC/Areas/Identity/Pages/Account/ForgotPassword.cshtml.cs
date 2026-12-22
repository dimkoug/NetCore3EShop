using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text.Encodings.Web;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using ShopProject.Application.Common;
using ShopProject.Application.Customers;
using ShopProject.MVC.Services;

namespace ShopProject.MVC.Areas.Identity.Pages.Account
{
    [AllowAnonymous]
    public class ForgotPasswordModel : PageModel
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IEmailSender _emailSender;
        private readonly RequestLimits _limits;

        public ForgotPasswordModel(UserManager<IdentityUser> userManager, IEmailSender emailSender, RequestLimits limits)
        {
            _userManager = userManager;
            _emailSender = emailSender;
            _limits = limits;
        }

        [BindProperty]
        public InputModel Input { get; set; }

        public class InputModel
        {
            [Required]
            [EmailAddress]
            public string Email { get; set; }
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (ModelState.IsValid)
            {
                var user = await _userManager.FindByEmailAsync(Input.Email);
                if (user == null || !_limits.AllowAccountEmail(Input.Email, HttpContext.Connection.RemoteIpAddress))
                {
                    // Don't reveal that the user does not exist, or was sent enough emails
                    return RedirectToPage("./ForgotPasswordConfirmation");
                }

                // Also for unconfirmed addresses: only their owner can read the email.
                var code = await _userManager.GeneratePasswordResetTokenAsync(user);
                code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
                var callbackUrl = this.EmailLink("/Account/ResetPassword", new { area = "Identity", code });

                await _emailSender.SendAsync(AccountEmails.ResetPassword(Input.Email, callbackUrl));

                return RedirectToPage("./ForgotPasswordConfirmation");
            }

            return Page();
        }
    }
}
