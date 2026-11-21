using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using web.Repositories.Users.Interfaces;

namespace web.Infrastructure.Authentication;

public class UserCookieEvents(IUserRepository userRepository) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var userId = context.Principal is null ? null : UserPrincipalFactory.GetUserId(context.Principal);
        var stamp = context.Principal?.FindFirstValue(UserClaimTypes.SecurityStamp);
        var user = userId is null ? null : await userRepository.GetByIdAsync(userId.Value, context.HttpContext.RequestAborted);

        if (user is null || !user.IsActive || user.SecurityStamp.ToString() != stamp)
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return;
        }

        // Navn og administratorrolle ændres uden ny security stamp (profilen gemmes, eller administratoren retter brugeren).
        // Cookien laves om ud fra databasen, så "Velkommen, …" og menuen viser det nye navn med det samme,
        // og en fjernet admin-rettighed virker fra næste request.
        var principal = context.Principal!;
        if (principal.FindFirstValue(UserClaimTypes.DisplayName) != user.DisplayName
            || principal.IsInRole(UserClaimTypes.AdminRole) != user.IsAdmin)
        {
            context.ReplacePrincipal(UserPrincipalFactory.Create(user));
            context.ShouldRenew = true;
        }
    }
}
