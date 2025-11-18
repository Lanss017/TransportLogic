using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;

namespace TransportHub.Services
{
    public class CustomAuthorizationHandler : IAuthorizationHandler
    {
        private readonly UserManager<IdentityUser> _userManager;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public CustomAuthorizationHandler(
            UserManager<IdentityUser> userManager,
            IHttpContextAccessor httpContextAccessor)
        {
            _userManager = userManager;
            _httpContextAccessor = httpContextAccessor;
        }

        public async Task HandleAsync(AuthorizationHandlerContext context)
        {
            if (_httpContextAccessor.HttpContext == null || !_httpContextAccessor.HttpContext.User.Identity.IsAuthenticated)
            {
                foreach (var requirement in context.Requirements)
                {
                    context.Succeed(requirement);
                }
                return;
            }

            var user = await _userManager.GetUserAsync(_httpContextAccessor.HttpContext.User);
            if (user == null)
            {
                foreach (var requirement in context.Requirements)
                {
                    context.Succeed(requirement);
                }
                return;
            }

            var roles = await _userManager.GetRolesAsync(user);
            var currentPath = _httpContextAccessor.HttpContext.Request.Path.Value?.ToLower();
            
            // Only redirect if we're at the root path
            if (currentPath == "/" || string.IsNullOrEmpty(currentPath))
            {
                if (roles.Contains("Driver"))
                {
                    _httpContextAccessor.HttpContext.Response.Redirect("/DriverPanel");
                }
                else if (roles.Contains("Admin"))
                {
                    _httpContextAccessor.HttpContext.Response.Redirect("/Admin");
                }
            }

            foreach (var requirement in context.Requirements)
            {
                context.Succeed(requirement);
            }
        }
    }
}
