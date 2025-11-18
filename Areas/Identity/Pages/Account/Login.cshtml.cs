// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;

namespace TransportHub.Areas.Identity.Pages.Account
{
    public class LoginModel : PageModel
    {
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly ILogger<LoginModel> _logger;

        // Dictionary to store failed login attempts
        private static readonly ConcurrentDictionary<string, (int Attempts, DateTime LastAttempt)> _failedLogins = new();
        private const int MaxAttempts = 5;
        private const int LockoutMinutes = 2;

        public LoginModel(SignInManager<IdentityUser> signInManager, ILogger<LoginModel> logger)
        {
            _signInManager = signInManager;
            _logger = logger;
        }

        [BindProperty]
        public InputModel Input { get; set; }

        public IList<AuthenticationScheme> ExternalLogins { get; set; }

        public string ReturnUrl { get; set; }

        [TempData]
        public string ErrorMessage { get; set; }

        public class InputModel
        {
            [Required]
            [EmailAddress]
            public string Email { get; set; }

            [Required]
            [DataType(DataType.Password)]
            public string Password { get; set; }

            [Display(Name = "Remember me?")]
            public bool RememberMe { get; set; }
        }

        public async Task OnGetAsync(string returnUrl = null)
        {
            if (!string.IsNullOrEmpty(ErrorMessage))
            {
                ModelState.AddModelError(string.Empty, ErrorMessage);
            }

            returnUrl ??= Url.Content("~/");

            // Clear the existing external cookie to ensure a clean login process
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            ReturnUrl = returnUrl;
        }

        public async Task<IActionResult> OnPostAsync(string returnUrl = null)
        {
            returnUrl ??= Url.Content("~/");

            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            if (ModelState.IsValid)
            {
                // Check if user is in cooldown period
                var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                var key = $"{ipAddress}_{Input.Email}";

                if (_failedLogins.TryGetValue(key, out var loginInfo))
                {
                    if (loginInfo.Attempts >= MaxAttempts)
                    {
                        var timeSinceLastAttempt = DateTime.UtcNow - loginInfo.LastAttempt;
                        if (timeSinceLastAttempt < TimeSpan.FromMinutes(LockoutMinutes))
                        {
                            var remainingTime = TimeSpan.FromMinutes(LockoutMinutes) - timeSinceLastAttempt;
                            ModelState.AddModelError(string.Empty, $"Account is temporarily locked. Please try again in {remainingTime.Minutes} minutes and {remainingTime.Seconds} seconds.");
                            return Page();
                        }
                        else
                        {
                            // Reset attempts after cooldown period
                            _failedLogins.TryRemove(key, out _);
                        }
                    }
                }

                // Regular user login
                var result = await _signInManager.PasswordSignInAsync(Input.Email, Input.Password, Input.RememberMe, lockoutOnFailure: false);

                if (result.Succeeded)
                {
                    _logger.LogInformation("User logged in.");
                    // Reset failed attempts on successful login
                    _failedLogins.TryRemove(key, out _);
                    return LocalRedirect(returnUrl);
                }
                if (result.RequiresTwoFactor)
                {
                    return RedirectToPage("./LoginWith2fa", new { ReturnUrl = returnUrl, RememberMe = Input.RememberMe });
                }
                if (result.IsLockedOut)
                {
                    _logger.LogWarning("User account locked out.");
                    return RedirectToPage("./Lockout");
                }
                else
                {
                    // Track failed login attempt
                    _failedLogins.AddOrUpdate(
                        key,
                        (1, DateTime.UtcNow),
                        (_, existing) => (existing.Attempts + 1, DateTime.UtcNow)
                    );

                    var attempts = _failedLogins.TryGetValue(key, out var currentInfo) ? currentInfo.Attempts : 0;
                    var remainingAttempts = MaxAttempts - attempts;

                    if (remainingAttempts > 0)
                    {
                        ModelState.AddModelError(string.Empty, $"Invalid login attempt. You have {remainingAttempts} attempts remaining before a {LockoutMinutes}-minute lockout.");
                    }
                    else
                    {
                        ModelState.AddModelError(string.Empty, $"Too many failed attempts. Please try again in {LockoutMinutes} minutes.");
                    }
                    return Page();
                }
            }

            // If we got this far, something failed, redisplay form
            return Page();
        }

    }
}
