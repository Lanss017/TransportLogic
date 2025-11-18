using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Authentication;

namespace TransportHub.Controllers
{
    public class AccountController : Controller
    {
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly ILogger<AccountController> _logger;

        public AccountController(
            SignInManager<IdentityUser> signInManager,
            ILogger<AccountController> logger)
        {
            _signInManager = signInManager;
            _logger = logger;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            // Get current user info for logging
            var user = await _signInManager.UserManager.GetUserAsync(User);
            if (user != null)
            {
                _logger.LogInformation($"User {user.UserName} logged out.");
            }

            // Sign out
            await _signInManager.SignOutAsync();

            // Clear any session data
            HttpContext.Session.Clear();

            // Clear all authentication cookies
            await HttpContext.SignOutAsync();

            // Redirect to home page
            return RedirectToAction("Index", "Home");
        }
    }
}