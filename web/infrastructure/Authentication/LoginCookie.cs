using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using web.Repositories.Users.Dtos;

namespace web.Infrastructure.Authentication;

/// <summary>
/// Login-cookien og dens levetid (step 31 og 32).
/// Uden "Husk mig": sessionscookie, som forsvinder, når browseren lukkes, og udløber efter <see cref="IdleTimeout"/> uden brug.
/// Med "Husk mig": vedvarende cookie, som holder i <see cref="RememberMeDuration"/> efter seneste brug (se <see cref="UserCookieEvents"/>),
/// så brugeren i praksis er logget ind, indtil der logges ud.
/// Log ud, ny adgangskode, deaktivering, ændret e-mail og anonymisering virker stadig med det samme (security stamp i UserCookieEvents).
/// </summary>
public static class LoginCookie
{
    public const string Name = "web.auth";

    /// <summary>Uden "Husk mig": logget ud efter så lang tid uden brug (CookieAuthenticationOptions.ExpireTimeSpan).</summary>
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromHours(8);

    /// <summary>
    /// Med "Husk mig": logget ud efter så lang tid uden brug (step 32: "glem aldrig login, med mindre man logger ud").
    /// 400 dage er det længste, browserne tillader: Chrome og Edge forkorter en senere udløbsdato til 400 dage (RFC 6265bis).
    /// Sæt den ikke højere, så server og browser er enige om udløbet. Cookien fornyes ved brug (<see cref="RememberMeRenewAfter"/>),
    /// så kun den, der ikke har brugt systemet på enheden i over 400 dage, skal logge ind igen.
    /// </summary>
    public static readonly TimeSpan RememberMeDuration = TimeSpan.FromDays(400);

    /// <summary>Med "Husk mig" fornyes cookien, når den er så gammel, så de 400 dage regnes fra seneste brug og ikke fra login.</summary>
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
