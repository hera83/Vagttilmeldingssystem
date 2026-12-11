using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using web.Infrastructure.Authentication;
using web.Tests.Infrastructure;

namespace web.Tests;

/// <summary>
/// "Husk mig" (step 31 og 32): med "Husk mig" holder login-cookien 400 dage (browsernes maksimum) efter seneste brug, også når
/// appen eller browseren lukkes, så brugeren i praksis er logget ind, indtil der logges ud.
/// Uden "Husk mig" er den en sessionscookie, der udløber efter 8 timer uden brug. Uret styres med <see cref="ClockWebAppFactory"/>.
/// Testene i klassen deler uret og kører efter hinanden; hver test logger ind på det aktuelle tidspunkt og regner derfra.
/// </summary>
public partial class RememberMeTests : IClassFixture<ClockWebAppFactory>
{
    // Cookiens expires har kun hele sekunder.
    private static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(1);

    private readonly ClockWebAppFactory _factory;

    public RememberMeTests(ClockWebAppFactory factory) => _factory = factory;

    [GeneratedRegex("expires=([^;]+)", RegexOptions.IgnoreCase)]
    private static partial Regex ExpiresRegex();

    [Fact]
    public async Task HuskMig_GiverCookie_DerHolderI400Dage()
    {
        var email = await CreateUserAsync();

        var (browser, login) = await LoginAsync(email, rememberMe: true);
        using var _ = browser;

        Assert.Equal(TimeSpan.FromDays(400), LoginCookie.RememberMeDuration);
        AssertExpiresIn(login, LoginCookie.RememberMeDuration);
        Assert.Contains("httponly", AuthCookie(login)!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UdenHuskMig_ErSessionscookie_SomUdloeberEfter8TimerUdenBrug()
    {
        var email = await CreateUserAsync();

        var (browser, login) = await LoginAsync(email, rememberMe: false);
        using var _ = browser;

        // Sessionscookie: ingen expires, så browseren sletter den, når den lukkes.
        Assert.Null(Expires(AuthCookie(login)!));

        // Inden for de 8 timer er brugeren logget ind, og cookien fornyes (efter halvdelen af tiden).
        _factory.Clock.Advance(TimeSpan.FromHours(7));
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/MyShifts")).StatusCode);

        _factory.Clock.Advance(TimeSpan.FromHours(9));
        await AssertLoggedOutAsync(browser);
    }

    [Fact]
    public async Task HuskMig_FornyesVedBrug_OgHolder400DageFraSenesteBrug()
    {
        var email = await CreateUserAsync();
        var (browser, _) = await LoginAsync(email, rememberMe: true);
        using var __ = browser;

        // Lige efter login fornyes cookien ikke ved hvert klik.
        var first = await browser.GetAsync("/MyShifts");
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Null(AuthCookie(first));

        // Efter et døgn fornyes den, så de 400 dage regnes fra nu.
        _factory.Clock.Advance(TimeSpan.FromDays(2));
        var renewed = await browser.GetAsync("/MyShifts");
        Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
        AssertExpiresIn(renewed, LoginCookie.RememberMeDuration);

        // 399 dage uden brug: stadig logget ind (401 dage efter login), og cookien fornyes igen.
        _factory.Clock.Advance(TimeSpan.FromDays(399));
        var later = await browser.GetAsync("/MyShifts");
        Assert.Equal(HttpStatusCode.OK, later.StatusCode);
        AssertExpiresIn(later, LoginCookie.RememberMeDuration);

        // Mere end 400 dage uden brug: logget ud (browseren ville også have slettet cookien).
        _factory.Clock.Advance(TimeSpan.FromDays(401));
        await AssertLoggedOutAsync(browser);
    }

    [Fact]
    public async Task HuskMig_BrugtEnGangOmAaret_ErStadigLoggetIndEfterTreAar()
    {
        var email = await CreateUserAsync();
        var (browser, _) = await LoginAsync(email, rememberMe: true);
        using var __ = browser;

        for (var year = 1; year <= 3; year++)
        {
            _factory.Clock.Advance(TimeSpan.FromDays(365));
            var response = await browser.GetAsync("/MyShifts");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            AssertExpiresIn(response, LoginCookie.RememberMeDuration);
        }
    }

    [Fact]
    public async Task HuskMig_LogUdVirkerStadig()
    {
        var email = await CreateUserAsync();
        var (browser, _) = await LoginAsync(email, rememberMe: true);
        using var __ = browser;

        var logout = await browser.PostFormAsync("/MyShifts", "/Account/Logout");
        Assert.Equal(HttpStatusCode.Redirect, logout.StatusCode);

        await AssertLoggedOutAsync(browser);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SkiftAdgangskode_BeholderValgetIHuskMig(bool rememberMe)
    {
        var email = await CreateUserAsync();
        var (browser, _) = await LoginAsync(email, rememberMe);
        using var __ = browser;

        var response = await browser.PostFormAsync("/Account/ChangePassword", "/Account/ChangePassword",
            ("CurrentPassword", WebAppFactory.UserPassword), ("NewPassword", "Ny-Kode-123"), ("ConfirmPassword", "Ny-Kode-123"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        if (rememberMe)
        {
            AssertExpiresIn(response, LoginCookie.RememberMeDuration);
            _factory.Clock.Advance(TimeSpan.FromDays(30));
            Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/MyShifts")).StatusCode);
        }
        else
        {
            Assert.Null(Expires(AuthCookie(response)!));
            Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/MyShifts")).StatusCode);
        }
    }

    [Fact]
    public async Task AdministratorRetterEgenEmail_BeholderHuskMig()
    {
        var email = $"admin-husk-{Guid.NewGuid():N}@test.local";
        var admin = await _factory.CreateUserAsync(email, isAdmin: true, displayName: "Husk Admin");
        var (browser, _) = await LoginAsync(email, rememberMe: true);
        using var __ = browser;

        var newEmail = $"admin-ny-{Guid.NewGuid():N}@test.local";
        var response = await browser.PostFormAsync($"/Users/Edit/{admin.Id}", $"/Users/Edit/{admin.Id}",
            ("UserName", newEmail), ("DisplayName", "Husk Admin"), ("IsAdmin", "true"), ("IsActive", "true"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        AssertExpiresIn(response, LoginCookie.RememberMeDuration);
        _factory.Clock.Advance(TimeSpan.FromDays(30));
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/Users")).StatusCode);
    }

    // Cookies med "Husk mig" fra før step 31 (8 timer) og fra step 31 (180 dage) får den nuværende levetid ved næste brug.
    [Theory]
    [InlineData(8)]
    [InlineData(180 * 24)]
    public async Task HuskMigFraFoer_FaarDenNyeLevetidVedNaesteBrug(int oldLifetimeHours)
    {
        var email = await CreateUserAsync();
        var user = (await _factory.WithServiceAsync<web.Repositories.Users.Interfaces.IUserRepository, web.Repositories.Users.Dtos.UserDto?>(
            r => r.ValidateCredentialsAsync(email, WebAppFactory.UserPassword)))!;

        // En vedvarende cookie med den gamle levetid.
        var now = _factory.Clock.GetUtcNow();
        var options = _factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var ticket = new AuthenticationTicket(UserPrincipalFactory.Create(user),
            new AuthenticationProperties { IsPersistent = true, IssuedUtc = now, ExpiresUtc = now.AddHours(oldLifetimeHours) },
            CookieAuthenticationDefaults.AuthenticationScheme);
        var oldCookie = options.TicketDataFormat.Protect(ticket);

        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        _factory.Clock.Advance(TimeSpan.FromHours(1));
        using var request = new HttpRequestMessage(HttpMethod.Get, "/MyShifts");
        request.Headers.Add("Cookie", $"{LoginCookie.Name}={oldCookie}");
        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        AssertExpiresIn(response, LoginCookie.RememberMeDuration);
    }

    [Fact]
    public async Task LoginSiden_MarkererHuskMigTilAppen_KunVedFoersteVisning()
    {
        using var browser = _factory.CreateBrowser();

        var page = await browser.GetHtmlAsync("/Account/Login");
        // Samme input, uanset rækkefølgen af attributterne (tag helperen skriver egne attributter før name).
        Assert.Matches("<input(?=[^>]*name=\"RememberMe\")(?=[^>]*data-check-when-installed)[^>]*>", page);

        // Vises siden igen efter en fejl, bevares brugerens eget valg (ingen markering).
        var failed = await browser.PostFormAsync("/Account/Login", "/Account/Login",
            ("UserName", "findes-ikke@test.local"), ("Password", "forkert-kode"), ("RememberMe", "false"));
        Assert.Equal(HttpStatusCode.OK, failed.StatusCode);
        Assert.DoesNotContain("data-check-when-installed", await failed.Content.ReadAsStringAsync());

        var script = await browser.GetAsync("/js/pwa.js");
        Assert.Contains("data-check-when-installed", await script.Content.ReadAsStringAsync());
    }

    private async Task<string> CreateUserAsync()
    {
        var email = $"husk-{Guid.NewGuid():N}@test.local";
        await _factory.CreateUserAsync(email);
        return email;
    }

    private async Task<(HttpClient Browser, HttpResponseMessage Login)> LoginAsync(string email, bool rememberMe)
    {
        var browser = _factory.CreateBrowser();
        var login = await browser.PostFormAsync("/Account/Login", "/Account/Login",
            ("UserName", email), ("Password", WebAppFactory.UserPassword), ("RememberMe", rememberMe ? "true" : "false"));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        return (browser, login);
    }

    private static async Task AssertLoggedOutAsync(HttpClient browser)
    {
        var response = await browser.GetAsync("/MyShifts");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location?.OriginalString);
    }

    private static string? AuthCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var cookies)
            ? cookies.FirstOrDefault(cookie => cookie.StartsWith(LoginCookie.Name + "=", StringComparison.Ordinal))
            : null;

    private static DateTimeOffset? Expires(string cookie)
    {
        var match = ExpiresRegex().Match(cookie);
        return match.Success ? DateTimeOffset.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : null;
    }

    private void AssertExpiresIn(HttpResponseMessage response, TimeSpan expected)
    {
        var cookie = AuthCookie(response);
        Assert.NotNull(cookie);
        var expires = Expires(cookie);
        Assert.NotNull(expires);
        var wanted = _factory.Clock.GetUtcNow() + expected;
        Assert.True((expires.Value - wanted).Duration() < Tolerance, $"Cookien udløber {expires:O}, forventet omkring {wanted:O}.");
    }
}
