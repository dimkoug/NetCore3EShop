using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Encodings.Web;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using ShopProject.Application.Common;
using ShopProject.Application.Customers;
using ShopProject.MVC.Services;

namespace ShopProject.MVC.Areas.Identity.Pages.Account.Manage
{
    public partial class EmailModel : PageModel
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly IEmailSender _emailSender;
        private readonly RequestLimits _limits;

        public EmailModel(
            UserManager<IdentityUser> userManager,
            SignInManager<IdentityUser> signInManager,
            IEmailSender emailSender,
            RequestLimits limits)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _emailSender = emailSender;
            _limits = limits;
        }

        public string Username { get; set; }

        public string Email { get; set; }

        public bool IsEmailConfirmed { get; set; }

        [TempData]
        public string StatusMessage { get; set; }

        [BindProperty]
        public InputModel Input { get; set; }

        public class InputModel
        {
            [Required]
            [EmailAddress]
            [Display(Name = "New email")]
            public string NewEmail { get; set; }

            [DataType(DataType.Password)]
            [Display(Name = "Current password")]
            public string Password { get; set; }
        }

        private async Task LoadAsync(IdentityUser user)
        {
            var email = await _userManager.GetEmailAsync(user);
            Email = email;

            Input = new InputModel
            {
                NewEmail = email,
            };

            IsEmailConfirmed = await _userManager.IsEmailConfirmedAsync(user);
        }

        public async Task<IActionResult> OnGetAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            await LoadAsync(user);
            return Page();
        }

        public async Task<IActionResult> OnPostChangeEmailAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            if (!ModelState.IsValid)
            {
                await LoadAsync(user);
                return Page();
            }

            var email = await _userManager.GetEmailAsync(user);
            if (Input.NewEmail != email)
            {
                // With the address goes the account, so a browser that was left signed in must not be enough.
                if (await _userManager.HasPasswordAsync(user)
                    && !(await _signInManager.CheckPasswordSignInAsync(user, Input.Password ?? "", lockoutOnFailure: true)).Succeeded)
                {
                    ModelState.AddModelError(string.Empty, "Incorrect password.");
                    await LoadAsync(user);
                    return Page();
                }

                if (!_limits.AllowAccountEmail(Input.NewEmail, HttpContext.Connection.RemoteIpAddress))
                {
                    StatusMessage = "Error: too many emails were sent to this address. Try again in an hour.";
                    return RedirectToPage();
                }

                var userId = await _userManager.GetUserIdAsync(user);
                var code = await _userManager.GenerateChangeEmailTokenAsync(user, Input.NewEmail);
                code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
                var callbackUrl = this.EmailLink("/Account/ConfirmEmailChange", new { userId = userId, email = Input.NewEmail, code = code });
                await _emailSender.SendAsync(AccountEmails.Confirm(Input.NewEmail, callbackUrl));

                StatusMessage = "Confirmation link to change email sent. Please check your email.";
                return RedirectToPage();
            }

            StatusMessage = "Your email is unchanged.";
            return RedirectToPage();
        }

        public async Task<IActionResult> OnPostSendVerificationEmailAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return NotFound($"Unable to load user with ID '{_userManager.GetUserId(User)}'.");
            }

            if (!ModelState.IsValid)
            {
                await LoadAsync(user);
                return Page();
            }

            var userId = await _userManager.GetUserIdAsync(user);
            var email = await _userManager.GetEmailAsync(user);
            if (!_limits.AllowAccountEmail(email, HttpContext.Connection.RemoteIpAddress))
            {
                StatusMessage = "Error: too many emails were sent to this address. Try again in an hour.";
                return RedirectToPage();
            }

            var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
            var callbackUrl = this.EmailLink("/Account/ConfirmEmail", new { area = "Identity", userId = userId, code = code });
            await _emailSender.SendAsync(AccountEmails.Confirm(email, callbackUrl));

            StatusMessage = "Verification email sent. Please check your email.";
            return RedirectToPage();
        }
    }
}
