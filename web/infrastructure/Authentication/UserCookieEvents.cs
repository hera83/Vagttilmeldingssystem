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

    // "Husk mig" (step 31): en vedvarende cookie holder i LoginCookie.RememberMeDuration i stedet for de 8 timer i ExpireTimeSpan.
    // Handleren har sat IssuedUtc (med sit eget ur) og ExpiresUtc, før den kalder SigningIn, og bruger ExpiresUtc som cookiens udløb.
    public override Task SigningIn(CookieSigningInContext context)
    {
        if (context.Properties.IsPersistent && context.Properties.IssuedUtc is { } issuedUtc)
        {
            context.Properties.ExpiresUtc = issuedUtc.Add(LoginCookie.RememberMeDuration);
        }

        return base.SigningIn(context);
    }

    // Ved fornyelse beholder handleren cookiens levetid (ExpiresUtc - IssuedUtc) og regner den fra nu.
    // Med "Husk mig" fornyes cookien, når den er et døgn gammel (standarden venter til halvdelen af levetiden er gået),
    // så de 400 dage regnes fra seneste brug. Uden "Husk mig" gælder standarden: fornyes efter 4 af de 8 timer.
    public override Task CheckSlidingExpiration(CookieSlidingExpirationContext context)
    {
        var properties = context.Properties;
        if (properties.IsPersistent && properties.IssuedUtc is { } issuedUtc)
        {
            // Cookies fra før step 31 (8 timer), fra step 31 (180 dage) eller med en anden levetid får den nuværende ved næste brug.
            var expiresUtc = issuedUtc.Add(LoginCookie.RememberMeDuration);
            if (properties.ExpiresUtc != expiresUtc)
            {
                properties.ExpiresUtc = expiresUtc;
                context.ShouldRenew = true;
            }

            if (context.ElapsedTime >= LoginCookie.RememberMeRenewAfter)
            {
                context.ShouldRenew = true;
            }
        }

        return base.CheckSlidingExpiration(context);
    }
}
