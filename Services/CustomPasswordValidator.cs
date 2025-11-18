using Microsoft.AspNetCore.Identity;
using System.Threading.Tasks;

public class CustomPasswordValidator : IPasswordValidator<IdentityUser>
{
    public Task<IdentityResult> ValidateAsync(UserManager<IdentityUser> manager, IdentityUser user, string password)
    {
        // Add custom validation logic here
        if (string.IsNullOrWhiteSpace(password) || password.Length < 8)
        {
            return Task.FromResult(IdentityResult.Failed(new IdentityError { Description = "Password must be at least 8 characters long." }));
        }

        return Task.FromResult(IdentityResult.Success);
    }
} 