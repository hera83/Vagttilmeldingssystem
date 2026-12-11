using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using web.Data;
using web.Data.Models;
using web.Infrastructure.Notifications;
using web.Managers.Notifications.Interfaces;
using web.Managers.Registration.Dtos;
using web.Managers.Registration.Interfaces;
using web.Repositories.Groups.Dtos;
using web.Repositories.Groups.Interfaces;
using web.Repositories.Profiles.Dtos;
using web.Repositories.Profiles.Interfaces;
using web.Repositories.Users.Dtos;
using web.Repositories.Users.Interfaces;
using web.Tests.Infrastructure;

namespace web.Tests;

/// <summary>Opret bruger på login-siden (step 25): åbn/luk under Brugere, formularen, oprettelsen, værnene og velkomstmailen (step 26).</summary>
public class RegistrationTests : IClassFixture<WebAppFactory>
{
    private const string Password = "Hemmelig-123";

    private readonly WebAppFactory _factory;

    public RegistrationTests(WebAppFactory factory) => _factory = factory;

    private Task<RegistrationStatusDto> SetOpenAsync(bool open) =>
        _factory.WithServiceAsync<IRegistrationManager, RegistrationStatusDto>(m => m.SetOpenAsync(open));

    private Task<UserDto?> FindUserAsync(string email) =>
        _factory.WithServiceAsync<IUserRepository, UserDto?>(r => r.GetByUserNameAsync(email));

    private static readonly KeyValuePair<string, string>[] NoFields = [];

    private Task<int> SendDueAsync() => _factory.WithServiceAsync<INotificationManager, int>(m => m.SendDueAsync());

    private Task<List<Notification>> WelcomeQueueForAsync(Guid userId) =>
        _factory.WithServiceAsync<WebDbContext, List<Notification>>(db => db.Notifications.AsNoTracking()
            .Where(x => x.UserId == userId && x.Kind == NotificationKinds.Welcome).ToListAsync());

    private static string NewEmail() => $"reg-{Guid.NewGuid():N}@test.local";

    /// <summary>Børnenes navne i Form: det første barn ved den første gruppe osv.</summary>
    private static readonly string[] Children = ["Frederik Hansen", "Ida Hansen", "Karl Hansen"];

    /// <summary>
    /// En udfyldt Opret bruger-formular: e-mail, adgangskode og profilen fra ProfileTests med de angivne grupper og et barn
    /// ved hver (<see cref="Children"/> i samme rækkefølge).
    /// </summary>
    private static List<KeyValuePair<string, string>> Form(string email, IEnumerable<Guid> groupIds, string password = Password, string? confirm = null)
    {
        List<KeyValuePair<string, string>> fields =
        [
            new("Email", email),
            new("Password", password),
            new("ConfirmPassword", confirm ?? password)
        ];
        fields.AddRange(ProfileTests.ProfileFieldsOnly());
        fields.AddRange(groupIds.SelectMany((id, i) => ProfileTests.Group(id, Children[i])));
        return fields;
    }

    private async Task<HttpClient> AdminAsync()
    {
        var admin = _factory.CreateBrowser();
        await admin.LoginAsync(WebAppFactory.AdminUserName, WebAppFactory.AdminPassword);
        return admin;
    }

    [Fact]
    public async Task LukketSomStandard_IngenKnap_SidenErLukket_OgAdminSerAdvarselUdenGrupper()
    {
        // Egen app, så ingen anden test har åbnet eller oprettet grupper.
        using var factory = new WebAppFactory();
        using var anonymous = factory.CreateBrowser();

        var login = await anonymous.GetHtmlAsync("/Account/Login");
        Assert.DoesNotContain("href=\"/Account/Register\"", login);
        Assert.Contains("Kontakt klassens administrator", login);
        Assert.Contains("Det er ikke muligt at oprette en bruger lige nu", await anonymous.GetHtmlAsync("/Account/Register"));

        using var admin = factory.CreateBrowser();
        await admin.LoginAsync(WebAppFactory.AdminUserName, WebAppFactory.AdminPassword);
        var users = await admin.GetHtmlAsync("/Users");
        Assert.Contains("Lukket", users);
        Assert.Contains("Åbn for oprettelse", users);
        Assert.Contains("Kun administratorer kan oprette brugere.", users);
        Assert.Contains("Der er ingen grupper endnu, så ingen kan oprette sig.", users);
    }

    [Fact]
    public async Task AdminAabnerOgLukker_MedKnappenPaaBrugere()
    {
        await SetOpenAsync(false);
        using var admin = await AdminAsync();

        var opened = await admin.PostFormAsync("/Users", "/Users/Registration?open=true", NoFields);
        Assert.Equal(HttpStatusCode.Redirect, opened.StatusCode);
        Assert.Equal("/Users", opened.Headers.Location?.OriginalString);
        var users = await admin.GetHtmlAsync("/Users");
        Assert.Contains("Åben", users);
        Assert.Contains("Luk for oprettelse", users);
        Assert.Contains("Åbnet ", users);
        Assert.True(await _factory.WithServiceAsync<IRegistrationManager, bool>(m => m.IsOpenAsync()));

        var closed = await admin.PostFormAsync("/Users", "/Users/Registration?open=false", NoFields);
        Assert.Equal(HttpStatusCode.Redirect, closed.StatusCode);
        Assert.False(await _factory.WithServiceAsync<IRegistrationManager, bool>(m => m.IsOpenAsync()));
        Assert.Contains("Åbn for oprettelse", await admin.GetHtmlAsync("/Users"));
    }

    [Fact]
    public async Task AlmindeligBruger_KanIkkeAabne()
    {
        await SetOpenAsync(false);
        var user = await _factory.CreateUserAsync(NewEmail());
        using var parent = _factory.CreateBrowser();
        await parent.LoginAsync(user.UserName, WebAppFactory.UserPassword);

        var response = await parent.PostFormAsync("/Profile", "/Users/Registration?open=true", NoFields);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", response.Headers.Location?.PathAndQuery);
        Assert.False(await _factory.WithServiceAsync<IRegistrationManager, bool>(m => m.IsOpenAsync()));
    }

    [Fact]
    public async Task LoginSiden_ViserOpretBruger_KunNaarDerErAabent()
    {
        using var anonymous = _factory.CreateBrowser();

        await SetOpenAsync(true);
        var open = await anonymous.GetHtmlAsync("/Account/Login");
        Assert.Contains("href=\"/Account/Register\"", open);
        Assert.DoesNotContain("Kontakt klassens administrator", open);

        await SetOpenAsync(false);
        var closed = await anonymous.GetHtmlAsync("/Account/Login");
        Assert.DoesNotContain("href=\"/Account/Register\"", closed);
        Assert.Contains("Kontakt klassens administrator", closed);
    }

    [Fact]
    public async Task Formularen_HarProfilfelterneOgGrupperne_MenIkkeAdministrator()
    {
        await SetOpenAsync(true);
        var group = await _factory.GetOrCreateGroupAsync("Reg 4B");
        using var anonymous = _factory.CreateBrowser();

        var html = await anonymous.GetHtmlAsync("/Account/Register");
        foreach (var text in new[] { "E-mail", "Gentag adgangskode", "Fulde navn", "Adresse", "Telefonnummer", "Trøjestørrelse", "Barnets navn", "Grupper", group.Name })
        {
            Assert.Contains(text, html);
        }

        Assert.DoesNotContain("IsAdmin", html);
        Assert.DoesNotContain("medlem", html);

        // Billetterne er fjernet, og størrelserne går fra S til 5XL (step 33).
        Assert.DoesNotContain("Væskebilletter", html);
        Assert.DoesNotContain("Tivolibilletter", html);
        Assert.Contains("<option value=\"5XL\">5XL</option>", html);
        Assert.DoesNotContain("<option value=\"XS\">", html);
    }

    [Fact]
    public async Task Oprettelse_MedFlereGrupper_GiverKompletProfil_OgBrugerenKanLoggeInd()
    {
        await SetOpenAsync(true);
        var groupA = await _factory.GetOrCreateGroupAsync("Reg 6A");
        var groupB = await _factory.GetOrCreateGroupAsync("Reg 9B");
        var email = NewEmail();
        using var browser = _factory.CreateBrowser();

        var response = await browser.PostFormAsync("/Account/Register", "/Account/Register", Form(email, [groupA.Id, groupB.Id]));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/Login", response.Headers.Location?.OriginalString);

        // Login-siden: beskeden, e-mailen udfyldt og henvisningen til appen. E-mailen er ikke i URL'en.
        var login = await browser.GetHtmlAsync("/Account/Login");
        Assert.Contains("Din bruger er oprettet.", login);
        Assert.Contains("Installér appen?", login);
        Assert.Contains($"value=\"{email}\"", login);
        Assert.Contains("href=\"/Home/Install\"", login);

        var user = await FindUserAsync(email);
        Assert.NotNull(user);
        Assert.False(user.IsAdmin);
        Assert.True(user.IsActive);
        Assert.Equal("Mette Hansen", user.DisplayName);

        var profile = await _factory.WithServiceAsync<IProfileRepository, ProfileDto?>(r => r.GetByUserIdAsync(user.Id));
        Assert.NotNull(profile);
        Assert.True(profile.IsComplete);

        // Barnets navn står ved hver gruppe (step 27).
        var groups = await _factory.WithServiceAsync<IGroupRepository, List<UserGroupDto>>(r => r.GetMembershipsForUserAsync(user.Id));
        Assert.Equal(["Frederik Hansen (Reg 6A)", "Ida Hansen (Reg 9B)"], groups.Select(x => $"{x.ChildName} ({x.GroupName})").Order().ToList());

        // Log ind med det samme: forsiden beder ikke om at udfylde profilen.
        var loggedIn = await browser.PostFormAsync("/Account/Login", "/Account/Login", ("UserName", email), ("Password", Password));
        Assert.Equal(HttpStatusCode.Redirect, loggedIn.StatusCode);
        Assert.DoesNotContain("Udfyld din profil.", await browser.GetHtmlAsync("/"));
    }

    [Fact]
    public async Task Oprettelse_SenderVelkomstmail_MedEmailBoernOgLinks_UdenAdgangskode()
    {
        await SetOpenAsync(true);
        var groupB = await _factory.GetOrCreateGroupAsync("Velkomst 9B");
        var groupA = await _factory.GetOrCreateGroupAsync("Velkomst 6A");
        var email = NewEmail();
        using var browser = _factory.CreateBrowser();

        var response = await browser.PostFormAsync("/Account/Register", "/Account/Register", Form(email, [groupB.Id, groupA.Id]));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var user = (await FindUserAsync(email))!;

        // Lagt i køen under oprettelsen og sendt af køen bagefter (workeren er slået fra i testene).
        var queued = Assert.Single(await WelcomeQueueForAsync(user.Id));
        Assert.Equal(NotificationChannel.Email, queued.Channel);
        Assert.Equal(NotificationStatus.Pending, queued.Status);
        await SendDueAsync();

        var mail = Assert.Single(_factory.Mail.SentTo(email));
        Assert.Equal("Velkommen til Vagttilmelding", mail.Subject);
        Assert.StartsWith("Hej Mette Hansen", mail.TextBody);
        Assert.Contains($"Du logger ind med din e-mail: {email}", mail.TextBody);
        Assert.Contains("Dine børn: Ida Hansen (Velkomst 6A), Frederik Hansen (Velkomst 9B)", mail.TextBody);
        Assert.Contains($"Log ind her:\n{WebAppFactory.BaseUrl}/Account/Login", mail.TextBody);
        Assert.Contains($"{WebAppFactory.BaseUrl}/Home/Install", mail.TextBody);
        Assert.Contains("Har du ikke selv oprettet brugeren, så svar på denne mail", mail.TextBody);
        Assert.Contains($"href=\"{WebAppFactory.BaseUrl}/Account/Login\"", mail.HtmlBody);
        Assert.Contains(">Log ind</a>", mail.HtmlBody);
        Assert.DoesNotContain(Password, mail.TextBody);
        Assert.DoesNotContain(Password, mail.HtmlBody);
        Assert.Equal(NotificationStatus.Sent, Assert.Single(await WelcomeQueueForAsync(user.Id)).Status);

        // Kun én velkomstmail, også hvis køen kører igen.
        await SendDueAsync();
        Assert.Single(_factory.Mail.SentTo(email));
    }

    [Fact]
    public async Task VelkomstmailMedEtBarn_BrugerEntal()
    {
        await SetOpenAsync(true);
        var email = NewEmail();
        using var browser = _factory.CreateBrowser();

        await browser.PostFormAsync("/Account/Register", "/Account/Register", Form(email, [await _factory.TestGroupIdAsync()]));
        await SendDueAsync();

        var mail = Assert.Single(_factory.Mail.SentTo(email));
        Assert.Contains($"Dit barn: Frederik Hansen ({TestData.TestGroupName})", mail.TextBody);
        Assert.DoesNotContain("Dine børn", mail.TextBody);
    }

    [Fact]
    public async Task UdenMailOpsaetning_OprettesBrugerenAlligevel_OgVelkomstmailenSpringesOver()
    {
        await SetOpenAsync(true);
        var email = NewEmail();
        _factory.Mail.Configured = false;
        try
        {
            using var browser = _factory.CreateBrowser();
            var response = await browser.PostFormAsync("/Account/Register", "/Account/Register", Form(email, [await _factory.TestGroupIdAsync()]));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("Din bruger er oprettet.", await browser.GetHtmlAsync("/Account/Login"));

            await SendDueAsync();
            var user = (await FindUserAsync(email))!;
            Assert.Equal(NotificationStatus.Skipped, Assert.Single(await WelcomeQueueForAsync(user.Id)).Status);
            Assert.Empty(_factory.Mail.SentTo(email));
        }
        finally
        {
            _factory.Mail.Configured = true;
        }
    }

    [Fact]
    public async Task AdministratorensOprettelse_GiverIngenVelkomstmail()
    {
        var email = NewEmail();
        using var admin = await AdminAsync();
        var response = await admin.PostFormAsync("/Users/Create", "/Users/Create",
            ("UserName", email), ("DisplayName", "Ida Invitation"), ("SendInvitation", "true"), ("SendInvitation", "false"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await SendDueAsync();

        var user = (await FindUserAsync(email))!;
        Assert.Empty(await WelcomeQueueForAsync(user.Id));
        Assert.Equal("Du er inviteret til Vagttilmelding", Assert.Single(_factory.Mail.SentTo(email)).Subject);
    }

    [Fact]
    public async Task DubletEmail_Afvises_UdenForskelPaaStoreOgSmaaBogstaver()
    {
        await SetOpenAsync(true);
        var existing = await _factory.CreateUserAsync(NewEmail());
        using var browser = _factory.CreateBrowser();

        var response = await browser.PostFormAsync("/Account/Register", "/Account/Register", Form(existing.UserName.ToUpperInvariant(), [await _factory.TestGroupIdAsync()]));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Der findes allerede en bruger med denne e-mail. Log ind, eller brug Glemt adgangskode.", html);
        Assert.DoesNotContain(Password, html);
        Assert.Equal(existing.DisplayName, (await FindUserAsync(existing.UserName))!.DisplayName);

        // Den eksisterende bruger får ingen velkomstmail.
        Assert.Empty(await WelcomeQueueForAsync(existing.Id));
    }

    [Fact]
    public async Task UdenGruppe_Afvises_OgIntetOprettes()
    {
        await SetOpenAsync(true);
        var email = NewEmail();
        using var browser = _factory.CreateBrowser();

        var response = await browser.PostFormAsync("/Account/Register", "/Account/Register", Form(email, []));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Vælg mindst én gruppe.", await response.Content.ReadAsStringAsync());
        Assert.Null(await FindUserAsync(email));
    }

    [Fact]
    public async Task UkendtGruppe_Afvises_OgIntetOprettes()
    {
        await SetOpenAsync(true);
        var email = NewEmail();
        using var browser = _factory.CreateBrowser();

        var response = await browser.PostFormAsync("/Account/Register", "/Account/Register", Form(email, [Guid.NewGuid()]));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("De valgte grupper findes ikke længere. Vælg mindst én gruppe.", await response.Content.ReadAsStringAsync());
        Assert.Null(await FindUserAsync(email));
    }

    [Theory]
    [InlineData(Password, "Noget-andet-123", "De to adgangskoder er ikke ens.")]
    [InlineData("abc", "abc", "Adgangskoden skal være mindst 6 tegn.")]
    public async Task UgyldigAdgangskode_Afvises_OgFelterneToemmes(string password, string confirm, string message)
    {
        await SetOpenAsync(true);
        var email = NewEmail();
        using var browser = _factory.CreateBrowser();

        var response = await browser.PostFormAsync("/Account/Register", "/Account/Register", Form(email, [await _factory.TestGroupIdAsync()], password, confirm));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains(message, html);
        Assert.DoesNotContain($"value=\"{password}\"", html);
        Assert.Contains($"value=\"{email}\"", html);
        Assert.Null(await FindUserAsync(email));
    }

    [Fact]
    public async Task Lukket_GetOgPost_OpretterIntet()
    {
        await SetOpenAsync(false);
        var email = NewEmail();
        using var browser = _factory.CreateBrowser();

        Assert.Contains("Det er ikke muligt at oprette en bruger lige nu", await browser.GetHtmlAsync("/Account/Register"));

        // POST direkte (med et gyldigt anti-forgery-token fra login-siden).
        var response = await browser.PostFormAsync("/Account/Login", "/Account/Register", Form(email, [await _factory.TestGroupIdAsync()]));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Det er ikke muligt at oprette en bruger lige nu", await response.Content.ReadAsStringAsync());
        Assert.Null(await FindUserAsync(email));

        // Manageren tjekker også selv.
        var groupId = await _factory.TestGroupIdAsync();
        var result = await _factory.WithServiceAsync<IRegistrationManager, RegisterResultDto>(m => m.RegisterAsync(new RegisterUserDto
        {
            UserName = email,
            Password = Password,
            Profile = new SaveProfileDto { FullName = "Lukket Forælder", Address = "Vej 1", Phone = "12345678", ShirtSize = "M" },
            Groups = [new SetUserGroupDto { GroupId = groupId, ChildName = "Barn" }]
        }));
        Assert.Equal(RegisterStatus.Closed, result.Status);
        Assert.Null(await FindUserAsync(email));
    }

    [Fact]
    public async Task LukketMensFormularenErAaben_OpretterIntet()
    {
        await SetOpenAsync(true);
        var email = NewEmail();
        using var browser = _factory.CreateBrowser();
        var token = await browser.GetAntiforgeryTokenAsync("/Account/Register");

        await SetOpenAsync(false);
        var fields = Form(email, [await _factory.TestGroupIdAsync()]);
        fields.Add(new("__RequestVerificationToken", token));
        var response = await browser.PostAsync("/Account/Register", new FormUrlEncodedContent(fields));

        Assert.Contains("Det er ikke muligt at oprette en bruger lige nu", await response.Content.ReadAsStringAsync());
        Assert.Null(await FindUserAsync(email));
    }

    [Fact]
    public async Task IsAdminIFormularen_Ignoreres()
    {
        await SetOpenAsync(true);
        var email = NewEmail();
        using var browser = _factory.CreateBrowser();
        var fields = Form(email, [await _factory.TestGroupIdAsync()]);
        fields.Add(new("IsAdmin", "true"));
        fields.Add(new("IsActive", "false"));

        var response = await browser.PostFormAsync("/Account/Register", "/Account/Register", fields);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var user = await FindUserAsync(email);
        Assert.NotNull(user);
        Assert.False(user.IsAdmin);
        Assert.True(user.IsActive);
    }

    [Fact]
    public async Task IndloggetBruger_SendesTilForsiden()
    {
        await SetOpenAsync(true);
        var user = await _factory.CreateUserAsync(NewEmail());
        using var browser = _factory.CreateBrowser();
        await browser.LoginAsync(user.UserName, WebAppFactory.UserPassword);

        var response = await browser.GetAsync("/Account/Register");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
    }
}
