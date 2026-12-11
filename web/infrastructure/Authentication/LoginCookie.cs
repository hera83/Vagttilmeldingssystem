using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using web.Repositories.Users.Dtos;

namespace web.Infrastructure.Authentication;

/// <summary>
/// Login-cookien og dens levetid (step 31).
/// Uden "Husk mig": sessionscookie, som forsvinder, når browseren lukkes, og udløber efter <see cref="IdleTimeout"/> uden brug.
/// Med "Husk mig": vedvarende cookie, som holder i <see cref="RememberMeDuration"/> efter seneste brug (se <see cref="UserCookieEvents"/>).
/// Log ud, ny adgangskode, deaktivering og anonymisering virker stadig med det samme (security stamp i UserCookieEvents).
/// </summary>
public static class LoginCookie
{
    public const string Name = "web.auth";

    /// <summary>Uden "Husk mig": logget ud efter så lang tid uden brug (CookieAuthenticationOptions.ExpireTimeSpan).</summary>
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromHours(8);

    /// <summary>Med "Husk mig": logget ud efter så lang tid uden brug. Systemet bruges i perioder, så der kan gå måneder imellem.</summary>
    public static readonly TimeSpan RememberMeDuration = TimeSpan.FromDays(180);

    /// <summary>Med "Husk mig" fornyes cookien, når den er så gammel, så de 180 dage regnes fra seneste brug og ikke fra login.</summary>
    public static readonly TimeSpan RememberMeRenewAfter = TimeSpan.FromDays(1);

    public static Task SignInAsync(HttpContext httpContext, UserDto user, bool rememberMe) =>
        httpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, UserPrincipalFactory.Create(user),
            new AuthenticationProperties { IsPersistent = rememberMe });

    /// <summary>
    /// Logger ind igen med en ny cookie (fx efter en ny security stamp) og beholder "Husk mig" fra den nuværende cookie.
    /// Uden det bliver cookien en sessionscookie, og brugeren skal logge ind igen, næste gang appen åbnes.
    /// </summary>
    public static async Task RenewAsync(HttpContext httpContext, UserDto user)
    {
        // Resultatet fra UseAuthentication i samme request (gemt af handleren), altså cookien før ændringen.
        var current = await httpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        await SignInAsync(httpContext, user, current.Properties?.IsPersistent == true);
    }
}
