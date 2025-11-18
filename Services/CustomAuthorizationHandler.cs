using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;

namespace TransportHub.Services
{
    public class RoleBasedRedirectRequirement : IAuthorizationRequirement { }

    public class CustomAuthorizationHandler : AuthorizationHandler<RoleBasedRedirectRequirement>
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

        protected override async Task HandleRequirementAsync(
            AuthorizationHandlerContext context,
            RoleBasedRedirectRequirement requirement)
        {
            if (_httpContextAccessor.HttpContext == null)
            {
                context.Succeed(requirement);
                return;
            }

            var user = await _userManager.GetUserAsync(_httpContextAccessor.HttpContext.User);
            if (user == null)
            {
                context.Succeed(requirement);
                return;
            }

            var roles = await _userManager.GetRolesAsync(user);

            if (roles.Contains("Driver"))
            {
                _httpContextAccessor.HttpContext.Response.Redirect("/DriverPanel");
            }
            else if (roles.Contains("Admin"))
            {
                _httpContextAccessor.HttpContext.Response.Redirect("/Admin");
            }
            else
            {
                _httpContextAccessor.HttpContext.Response.Redirect("/");
            }

            context.Succeed(requirement);
        }
    }
}
