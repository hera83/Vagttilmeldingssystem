using System.Net;
using web.Repositories.Profiles.Dtos;
using web.Repositories.Profiles.Interfaces;
using web.Repositories.Users.Interfaces;
using web.Tests.Infrastructure;

namespace web.Tests;

public class UsersTests : IClassFixture<WebAppFactory>
{
    private readonly WebAppFactory _factory;

    public UsersTests(WebAppFactory factory) => _factory = factory;

    private async Task<HttpClient> AdminAsync()
    {
        var client = _factory.CreateBrowser();
        await client.LoginAsync(WebAppFactory.AdminUserName, WebAppFactory.AdminPassword);
        return client;
    }

    [Fact]
    public async Task Admin_OpretterBruger_SomKanLoggeInd()
    {
        using var admin = await AdminAsync();
        var email = $"ny-{Guid.NewGuid():N}@test.local";
        var response = await admin.PostFormAsync("/Users/Create", "/Users/Create",
            ("UserName", email), ("DisplayName", "Ny Forælder"), ("Password", "En-God-Adgangskode-1"), ("IsAdmin", "false"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        using var user = _factory.CreateBrowser();
        await user.LoginAsync(email, "En-God-Adgangskode-1");
        Assert.Contains("Ny Forælder", await user.GetHtmlAsync("/"));
    }

    [Fact]
    public async Task Opret_MedUgyldigEmailEllerKortAdgangskode_Afvises()
    {
        using var admin = await AdminAsync();
        var response = await admin.PostFormAsync("/Users/Create", "/Users/Create",
            ("UserName", "ikke-en-email"), ("DisplayName", "X"), ("Password", "kort"));
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Skriv en gyldig e-mailadresse.", html);
        Assert.Contains("Adgangskoden skal være mindst 6 tegn.", html);
    }

    [Fact]
    public async Task Opret_MedEksisterendeEmail_Afvises()
    {
        var existing = await _factory.CreateUserAsync($"dublet-{Guid.NewGuid():N}@test.local");
        using var admin = await AdminAsync();
        var response = await admin.PostFormAsync("/Users/Create", "/Users/Create",
            ("UserName", existing.UserName.ToUpperInvariant()), ("DisplayName", "X"), ("Password", "En-God-Adgangskode-1"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Der findes allerede en bruger med denne e-mail.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Admin_KanIkkeSletteSigSelv()
    {
        using var admin = await AdminAsync();
        var adminId = (await _factory.WithServiceAsync<IUserRepository, List<web.Repositories.Users.Dtos.UserDto>>(r => r.GetAllAsync()))
            .Single(u => u.UserName == WebAppFactory.AdminUserName).Id;
        var token = await admin.GetAntiforgeryTokenAsync("/Users");
        var response = await admin.PostAsync($"/Users/Delete/{adminId}",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Admin_KanIkkeFjerneSinEgenAdminRettighed()
    {
        using var admin = await AdminAsync();
        var adminId = (await _factory.WithServiceAsync<IUserRepository, List<web.Repositories.Users.Dtos.UserDto>>(r => r.GetAllAsync()))
            .Single(u => u.UserName == WebAppFactory.AdminUserName).Id;
        var response = await admin.PostFormAsync($"/Users/Edit/{adminId}", $"/Users/Edit/{adminId}",
            ("DisplayName", "Admin"), ("IsAdmin", "false"), ("IsActive", "true"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Du kan ikke deaktivere dig selv", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SkiftAdgangskode_LoggerAndreSessionerUd()
    {
        var email = $"skift-{Guid.NewGuid():N}@test.local";
        await _factory.CreateUserAsync(email);
        using var first = _factory.CreateBrowser();
        await first.LoginAsync(email, WebAppFactory.UserPassword);
        using var second = _factory.CreateBrowser();
        await second.LoginAsync(email, WebAppFactory.UserPassword);

        var response = await first.PostFormAsync("/Account/ChangePassword", "/Account/ChangePassword",
            ("CurrentPassword", WebAppFactory.UserPassword), ("NewPassword", "Helt-Ny-Adgangskode-9"), ("ConfirmPassword", "Helt-Ny-Adgangskode-9"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        // Den første session er logget ind igen med den nye stamp, den anden er afvist.
        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync("/")).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await second.GetAsync("/")).StatusCode);
    }

    [Theory]
    [InlineData("abcdef", true)]
    [InlineData("123456", true)]
    [InlineData("abcde", false)]
    public async Task Opret_AdgangskodeSkalKunVaereMindst6Tegn(string password, bool accepted)
    {
        using var admin = await AdminAsync();
        var email = $"seks-{Guid.NewGuid():N}@test.local";
        var response = await admin.PostFormAsync("/Users/Create", "/Users/Create",
            ("UserName", email), ("DisplayName", "Seks Tegn"), ("Password", password), ("IsAdmin", "false"));

        if (!accepted)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Adgangskoden skal være mindst 6 tegn.", await response.Content.ReadAsStringAsync());
            return;
        }

        // Ingen krav om store og små bogstaver, tal eller tegn.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        using var user = _factory.CreateBrowser();
        await user.LoginAsync(email, password);
        Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/")).StatusCode);
    }

    [Fact]
    public async Task SkiftAdgangskode_6Tegn_Virker_5Afvises()
    {
        var email = $"skift6-{Guid.NewGuid():N}@test.local";
        await _factory.CreateUserAsync(email);
        using var browser = _factory.CreateBrowser();
        await browser.LoginAsync(email, WebAppFactory.UserPassword);

        var tooShort = await browser.PostFormAsync("/Account/ChangePassword", "/Account/ChangePassword",
            ("CurrentPassword", WebAppFactory.UserPassword), ("NewPassword", "abcde"), ("ConfirmPassword", "abcde"));
        Assert.Equal(HttpStatusCode.OK, tooShort.StatusCode);
        Assert.Contains("Adgangskoden skal være mindst 6 tegn.", await tooShort.Content.ReadAsStringAsync());
        Assert.Contains("mindst 6 tegn", await browser.GetHtmlAsync("/Account/ChangePassword"));

        var response = await browser.PostFormAsync("/Account/ChangePassword", "/Account/ChangePassword",
            ("CurrentPassword", WebAppFactory.UserPassword), ("NewPassword", "abcdef"), ("ConfirmPassword", "abcdef"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        using var fresh = _factory.CreateBrowser();
        await fresh.LoginAsync(email, "abcdef");
    }

    [Fact]
    public async Task Admin_RetterNavn_ProfilOgMenuFaarSammeNavn()
    {
        var user = await _factory.CreateUserAsync($"navn-{Guid.NewGuid():N}@test.local", displayName: "Mette Hansen");
        using var browser = _factory.CreateBrowser();
        await browser.LoginAsync(user.UserName, WebAppFactory.UserPassword);
        Assert.Equal(HttpStatusCode.Redirect, (await browser.PostFormAsync("/Profile", "/Profile", ProfileTests.ValidProfile(await _factory.TestGroupIdAsync()))).StatusCode);

        using var admin = await AdminAsync();
        var response = await admin.PostFormAsync($"/Users/Edit/{user.Id}", $"/Users/Edit/{user.Id}",
            ("UserName", user.UserName), ("DisplayName", "Mette B. Hansen"), ("IsAdmin", "false"), ("IsActive", "true"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var profile = await _factory.WithServiceAsync<IProfileRepository, ProfileDto?>(r => r.GetByUserIdAsync(user.Id));
        Assert.Equal("Mette B. Hansen", profile!.FullName);

        // Brugeren er stadig logget ind, og forsiden og menuen viser det nye navn uden nyt login.
        Assert.Contains("Velkommen, Mette B. Hansen", await browser.GetHtmlAsync("/"));
        Assert.Contains("value=\"Mette B. Hansen\"", await browser.GetHtmlAsync("/Profile"));
    }

    [Fact]
    public async Task Admin_RetterNavnPaaBrugerUdenProfil_OpretterIngenProfil()
    {
        var user = await _factory.CreateUserAsync($"udenprofil-{Guid.NewGuid():N}@test.local", displayName: "Bo Berg");
        using var admin = await AdminAsync();
        var response = await admin.PostFormAsync($"/Users/Edit/{user.Id}", $"/Users/Edit/{user.Id}",
            ("UserName", user.UserName), ("DisplayName", "Bo Bergstrøm"), ("IsAdmin", "false"), ("IsActive", "true"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Null(await _factory.WithServiceAsync<IProfileRepository, ProfileDto?>(r => r.GetByUserIdAsync(user.Id)));

        // Min profil viser det nye navn fra kontoen.
        using var browser = _factory.CreateBrowser();
        await browser.LoginAsync(user.UserName, WebAppFactory.UserPassword);
        Assert.Contains("value=\"Bo Bergstrøm\"", await browser.GetHtmlAsync("/Profile"));
    }

    [Fact]
    public async Task Admin_FjernerAdminRettighed_VirkerMedDetSamme()
    {
        var other = await _factory.CreateUserAsync($"admin2-{Guid.NewGuid():N}@test.local", isAdmin: true, displayName: "Anden Admin");
        using var otherBrowser = _factory.CreateBrowser();
        await otherBrowser.LoginAsync(other.UserName, WebAppFactory.UserPassword);
        Assert.Equal(HttpStatusCode.OK, (await otherBrowser.GetAsync("/Users")).StatusCode);

        using var admin = await AdminAsync();
        var response = await admin.PostFormAsync($"/Users/Edit/{other.Id}", $"/Users/Edit/{other.Id}",
            ("UserName", other.UserName), ("DisplayName", "Anden Admin"), ("IsAdmin", "false"), ("IsActive", "true"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        // Cookien laves om ud fra databasen ved næste request, så rollen er væk uden nyt login.
        var denied = await otherBrowser.GetAsync("/Users");
        Assert.Equal(HttpStatusCode.Redirect, denied.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", denied.Headers.Location?.PathAndQuery);
        Assert.Equal(HttpStatusCode.OK, (await otherBrowser.GetAsync("/")).StatusCode);
    }
}
