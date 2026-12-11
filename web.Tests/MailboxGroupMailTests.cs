using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using web.Data;
using web.Data.Models;
using web.Infrastructure.Notifications;
using web.Managers.Notifications.Interfaces;
using web.Repositories.Groups.Interfaces;
using web.Repositories.Profiles.Interfaces;
using web.Repositories.Users.Dtos;
using web.Repositories.Users.Interfaces;
using web.Services.Mail;
using web.Services.Mail.Dtos.Mailbox;
using web.Tests.Infrastructure;

namespace web.Tests;

/// <summary>
/// Step 30 (K29): Indbakke kan skrive til en gruppe eller alle brugere. Hver aktive modtager får sin egen mail via køen,
/// teksten sendes, som den er skrevet, og én kopi med modtagerne gemmes i Sendt.
/// </summary>
public class MailboxGroupMailTests : IClassFixture<WebAppFactory>
{
    private readonly WebAppFactory _factory;

    public MailboxGroupMailTests(WebAppFactory factory) => _factory = factory;

    private FakeMailService Mail => _factory.Mail;

    private Task<T> With<T>(Func<IServiceProvider, Task<T>> action) => _factory.WithServiceAsync<IServiceProvider, T>(action);

    private Task<int> SendDueAsync() => With(sp => sp.GetRequiredService<INotificationManager>().SendDueAsync());

    private async Task<HttpClient> AdminAsync()
    {
        var admin = _factory.CreateBrowser();
        await admin.LoginAsync(WebAppFactory.AdminUserName, WebAppFactory.AdminPassword);
        return admin;
    }

    private Task<UserDto> UserAsync(string displayName) =>
        _factory.CreateUserAsync($"gruppemail-{Guid.NewGuid():N}@test.local", displayName: displayName);

    private async Task<Guid> GroupAsync(string name, params Guid[] userIds)
    {
        var group = await _factory.GetOrCreateGroupAsync(name);
        if (userIds.Length > 0)
        {
            await With(sp => sp.GetRequiredService<IGroupRepository>().AddMembersAsync(group.Id, userIds));
        }

        return group.Id;
    }

    private Task<UserDto?> DeactivateAsync(UserDto user) =>
        With(sp => sp.GetRequiredService<IUserRepository>().UpdateAsync(user.Id,
            new UpdateUserDto { DisplayName = user.DisplayName, IsAdmin = user.IsAdmin, IsActive = false }));

    private Task<List<Notification>> QueuedAsync(string subject) =>
        With(sp => sp.GetRequiredService<WebDbContext>().Notifications.AsNoTracking()
            .Where(x => x.Kind == NotificationKinds.MailboxMessage && x.Title == subject).ToListAsync());

    private static Task<HttpResponseMessage> ComposeAsync(HttpClient admin, params (string Key, string Value)[] fields) =>
        admin.PostFormAsync("/Mailbox/Compose", "/Mailbox/Compose", fields);

    private static string Marker() => Guid.NewGuid().ToString("N")[..8];

    /// <summary>Det første element af typen med attributten, fx &lt;input … id="RecipientType_Group" …&gt;.</summary>
    private static string Tag(string html, string element, string attribute)
    {
        var match = System.Text.RegularExpressions.Regex.Match(html, $"<{element}\\b[^>]*{System.Text.RegularExpressions.Regex.Escape(attribute)}[^>]*>");
        Assert.True(match.Success, $"<{element} {attribute}> findes ikke.");
        return match.Value;
    }

    [Fact]
    public async Task Formularen_HarDeTreValg_GrupperMedAntalAktive_OgGruppeFraLink()
    {
        var marker = Marker();
        var anna = await UserAsync("Anna Aktiv");
        var bo = await UserAsync("Bo Aktiv");
        var carl = await UserAsync("Carl Deaktiveret");
        var groupId = await GroupAsync($"6A-{marker}", anna.Id, bo.Id, carl.Id);
        await DeactivateAsync(carl);
        using var admin = await AdminAsync();

        var form = await admin.GetHtmlAsync("/Mailbox/Compose");
        Assert.Contains("Hvem skal have mailen?", form);
        Assert.Contains("<strong>En person</strong>", form);
        Assert.Contains("<strong>En gruppe</strong>", form);
        Assert.Contains("<strong>Alle brugere</strong>", form);
        Assert.Contains($"6A-{marker} (2 brugere)", form);
        Assert.Contains("checked", Tag(form, "input", "id=\"RecipientType_Person\""));
        Assert.DoesNotContain("checked", Tag(form, "input", "id=\"RecipientType_Group\""));

        var fromGroup = await admin.GetHtmlAsync($"/Mailbox/Compose?groupId={groupId}");
        Assert.Contains("checked", Tag(fromGroup, "input", "id=\"RecipientType_Group\""));
        var option = Tag(fromGroup, "option", $"value=\"{groupId}\"");
        Assert.Contains("selected", option);
        Assert.Contains("data-count=\"2\"", option);
        Assert.Contains($"data-name=\"6A-{marker}\"", option);

        // Genvejen fra gruppens medlemsside.
        var members = await admin.GetHtmlAsync($"/Groups/Members/{groupId}");
        Assert.Contains($"href=\"/Mailbox/Compose?groupId={groupId}\"", members);
        Assert.Contains("Skriv til gruppen", members);
    }

    [Fact]
    public async Task Gruppe_EnMailPrAktivModtager_OgsaaUdenEmailBeskeder_TekstenUaendret()
    {
        var marker = Marker();
        var anna = await UserAsync("Anna Gruppe");
        var bo = await UserAsync("Bo Uden Beskeder");
        var carl = await UserAsync("Carl Deaktiveret");
        var outsider = await UserAsync("Dorte Udenfor");
        var groupName = $"6B-{marker}";
        var groupId = await GroupAsync(groupName, anna.Id, bo.Id, carl.Id);
        await DeactivateAsync(carl);
        await With(async sp =>
        {
            await sp.GetRequiredService<IProfileRepository>().SetEmailNotificationsAsync(bo.Id, false);
            return true;
        });
        var subject = $"Skolefesten {marker}";
        const string body = "Kære forældre i 6B\r\n\r\nHusk kager til festen på fredag.\r\n\r\nVenlig hilsen\r\nSkolen";
        using var admin = await AdminAsync();

        var response = await ComposeAsync(admin, ("RecipientType", "Group"), ("GroupId", groupId.ToString()),
            ("ToAddress", "ikke-en-adresse"), ("Subject", subject), ("Body", body));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Mailbox?folder=sent", response.Headers.Location?.OriginalString);
        Assert.Contains($"Mailen sendes til 2 brugere i gruppen {groupName}. Hver modtager får sin egen mail.",
            await admin.GetHtmlAsync("/Mailbox?folder=sent"));

        // Én besked pr. aktiv modtager i køen, kun e-mail.
        var queued = await QueuedAsync(subject);
        Assert.Equal(2, queued.Count);
        Assert.Equal(new[] { anna.Id, bo.Id }.Order(), queued.Select(x => x.UserId).Order());
        Assert.All(queued, x => Assert.Equal(NotificationChannel.Email, x.Channel));
        Assert.DoesNotContain(Mail.Sent, x => x.Subject == subject);

        await SendDueAsync();

        var sent = Mail.Sent.Where(x => x.Subject == subject).ToList();
        Assert.Equal(2, sent.Count);
        Assert.Equal(new[] { anna.UserName, bo.UserName }.Order(StringComparer.Ordinal), sent.Select(x => x.ToAddress).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(Mail.SentTo(carl.UserName), x => x.Subject == subject);
        Assert.DoesNotContain(Mail.SentTo(outsider.UserName), x => x.Subject == subject);
        foreach (var mail in sent)
        {
            // Teksten er præcis den skrevne: ingen ekstra hilsen og ingen knap.
            Assert.Equal(body, mail.TextBody);
            Assert.DoesNotContain("Hej ", mail.TextBody);
            Assert.DoesNotContain("Åbn Vagttilmelding", mail.HtmlBody);
            Assert.Contains("Husk kager til festen på fredag.", mail.HtmlBody);
        }

        // Teksten ligger ikke i køen, når mailene er sendt (kopien ligger i postkassens Sendt).
        Assert.All(await QueuedAsync(subject), x =>
        {
            Assert.Equal(NotificationStatus.Sent, x.Status);
            Assert.Equal(string.Empty, x.Body);
        });
    }

    [Fact]
    public async Task Gruppe_KopiISendt_MedModtagerne()
    {
        var marker = Marker();
        var anna = await UserAsync("Anna Kopi");
        var bo = await UserAsync("Bo Kopi");
        var groupName = $"7A-{marker}";
        var groupId = await GroupAsync(groupName, anna.Id, bo.Id);
        var subject = $"Kopi {marker}";
        using var admin = await AdminAsync();

        await ComposeAsync(admin, ("RecipientType", "Group"), ("GroupId", groupId.ToString()), ("Subject", subject), ("Body", "Hej alle"));

        var copy = Assert.Single(Mail.MessagesIn(MailFolder.Sent), x => x.Subject == subject);
        var to = Assert.Single(copy.To);
        Assert.Equal($"Gruppen {groupName} (2 modtagere)", to.Name);
        Assert.Equal(FakeMailService.SystemAddress, to.Address);
        Assert.Equal(new[] { anna.UserName, bo.UserName }.Order(), copy.Bcc.Select(x => x.Address).Order());

        var list = await admin.GetHtmlAsync("/Mailbox?folder=sent");
        Assert.Contains($"Gruppen {groupName} (2 modtagere)", list);

        var read = await admin.GetHtmlAsync($"/Mailbox/Read/{copy.Uid}?folder=sent");
        Assert.Contains($"Gruppen {groupName} (2 modtagere)", read);
        Assert.DoesNotContain($"(2 modtagere) &lt;{FakeMailService.SystemAddress}&gt;", read);
        Assert.Contains("Vis modtagerne (2)", read);
        Assert.Contains($"Anna Kopi &lt;{anna.UserName}&gt;", read);
        Assert.Contains($"Bo Kopi &lt;{bo.UserName}&gt;", read);
    }

    [Fact]
    public async Task AlleBrugere_GaarTilAlleAktive_OgsaaAdministratorer()
    {
        var marker = Marker();
        var anna = await UserAsync("Anna Alle");
        var carl = await UserAsync("Carl Alle Deaktiveret");
        await DeactivateAsync(carl);
        var active = await With(async sp => (await sp.GetRequiredService<IUserRepository>().GetAllAsync()).Where(x => x.IsActive).ToList());
        var subject = $"Til alle {marker}";
        using var admin = await AdminAsync();

        Assert.Contains($"Alle {active.Count} brugere med adgang, også administratorer.", await admin.GetHtmlAsync("/Mailbox/Compose"));

        var response = await ComposeAsync(admin, ("RecipientType", "All"), ("Subject", subject), ("Body", "Hej alle forældre"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains($"Mailen sendes til alle {active.Count} brugere. Hver modtager får sin egen mail.",
            await admin.GetHtmlAsync("/Mailbox?folder=sent"));
        var queued = await QueuedAsync(subject);
        Assert.Equal(active.Select(x => x.Id).Order(), queued.Select(x => x.UserId).Order());
        Assert.Contains(queued, x => x.UserId == active.Single(u => u.UserName == WebAppFactory.AdminUserName).Id);
        Assert.Contains(queued, x => x.UserId == anna.Id);
        Assert.DoesNotContain(queued, x => x.UserId == carl.Id);

        var copy = Assert.Single(Mail.MessagesIn(MailFolder.Sent), x => x.Subject == subject);
        Assert.Equal($"Alle brugere ({active.Count} modtagere)", copy.To.Single().Name);
        Assert.Equal(active.Count, copy.Bcc.Count);
    }

    [Fact]
    public async Task BrugerDeaktiveresInden_Afsendelsen_SpringesOver()
    {
        var marker = Marker();
        var anna = await UserAsync("Anna Bliver");
        var bo = await UserAsync("Bo Stopper");
        var groupId = await GroupAsync($"8A-{marker}", anna.Id, bo.Id);
        var subject = $"Deaktiveret {marker}";
        using var admin = await AdminAsync();

        await ComposeAsync(admin, ("RecipientType", "Group"), ("GroupId", groupId.ToString()), ("Subject", subject), ("Body", "Hej"));
        await DeactivateAsync(bo);
        await SendDueAsync();

        Assert.Single(Mail.SentTo(anna.UserName), x => x.Subject == subject);
        Assert.DoesNotContain(Mail.SentTo(bo.UserName), x => x.Subject == subject);
        var skipped = Assert.Single(await QueuedAsync(subject), x => x.UserId == bo.Id);
        Assert.Equal(NotificationStatus.Skipped, skipped.Status);
        Assert.Equal(string.Empty, skipped.Body);
    }

    [Fact]
    public async Task Fejl_GiverBeskedIFormularen_OgTekstenBevares()
    {
        var marker = Marker();
        var emptyGroup = await GroupAsync($"Tom-{marker}");
        var inactive = await UserAsync("Kun Deaktiveret");
        var inactiveGroup = await GroupAsync($"Inaktiv-{marker}", inactive.Id);
        await DeactivateAsync(inactive);
        var subject = $"Fejl {marker}";
        const string body = "Denne tekst må ikke gå tabt";
        using var admin = await AdminAsync();

        var noGroup = await ComposeAsync(admin, ("RecipientType", "Group"), ("GroupId", ""), ("Subject", subject), ("Body", body));
        var noGroupHtml = await noGroup.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, noGroup.StatusCode);
        Assert.Contains(">Vælg en gruppe.</span>", noGroupHtml);
        Assert.DoesNotContain(">Skriv modtagerens e-mail.</span>", noGroupHtml);
        Assert.Contains(body, noGroupHtml);

        var unknown = await ComposeAsync(admin, ("RecipientType", "Group"), ("GroupId", Guid.NewGuid().ToString()), ("Subject", subject), ("Body", body));
        Assert.Contains("Gruppen findes ikke længere. Vælg en anden gruppe.", await unknown.Content.ReadAsStringAsync());

        var empty = await ComposeAsync(admin, ("RecipientType", "Group"), ("GroupId", emptyGroup.ToString()), ("Subject", subject), ("Body", body));
        Assert.Contains($"Gruppen Tom-{marker} har ingen aktive brugere, så mailen blev ikke sendt.", await empty.Content.ReadAsStringAsync());

        var onlyInactive = await ComposeAsync(admin, ("RecipientType", "Group"), ("GroupId", inactiveGroup.ToString()), ("Subject", subject), ("Body", body));
        Assert.Contains($"Gruppen Inaktiv-{marker} har ingen aktive brugere", await onlyInactive.Content.ReadAsStringAsync());

        var badType = await ComposeAsync(admin, ("RecipientType", "Alle"), ("Subject", subject), ("Body", body));
        Assert.Equal(HttpStatusCode.OK, badType.StatusCode);

        Assert.Empty(await QueuedAsync(subject));
        Assert.DoesNotContain(Mail.MessagesIn(MailFolder.Sent), x => x.Subject == subject);
    }

    [Fact]
    public async Task MailIkkeSatOp_IntetIKoeen()
    {
        var subject = $"Ikke sat op {Marker()}";
        using var admin = await AdminAsync();
        Mail.Configured = false;
        try
        {
            var response = await ComposeAsync(admin, ("RecipientType", "All"), ("Subject", subject), ("Body", "Hej"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Mailen blev ikke sendt, fordi e-mail ikke er sat op på serveren", await response.Content.ReadAsStringAsync());
            Assert.Empty(await QueuedAsync(subject));
        }
        finally
        {
            Mail.Configured = true;
        }
    }

    [Fact]
    public async Task KopiISendtFejler_MailsSendesAlligevel()
    {
        var marker = Marker();
        var anna = await UserAsync("Anna Imap");
        var groupId = await GroupAsync($"9A-{marker}", anna.Id);
        var subject = $"Imap nede {marker}";
        using var admin = await AdminAsync();
        Mail.SaveToSentError = new MailException(HttpStatusCode.BadGateway, "IMAP-serveren svarede ikke.");
        try
        {
            var response = await ComposeAsync(admin, ("RecipientType", "Group"), ("GroupId", groupId.ToString()), ("Subject", subject), ("Body", "Hej"));

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains($"Mailen sendes til 1 bruger i gruppen 9A-{marker}, men kopien kunne ikke gemmes i Sendt: IMAP-serveren svarede ikke.",
                await admin.GetHtmlAsync("/Mailbox?folder=sent"));
        }
        finally
        {
            Mail.SaveToSentError = null;
        }

        await SendDueAsync();
        Assert.Single(Mail.SentTo(anna.UserName), x => x.Subject == subject);
    }

    [Fact]
    public async Task EnPerson_VirkerSomFoer_GruppefeltetIgnoreres()
    {
        var subject = $"Til én {Marker()}";
        using var admin = await AdminAsync();

        var invalid = await ComposeAsync(admin, ("RecipientType", "Person"), ("ToAddress", ""), ("GroupId", ""), ("Subject", subject), ("Body", "Hej"));
        var invalidHtml = await invalid.Content.ReadAsStringAsync();
        Assert.Contains(">Skriv modtagerens e-mail.</span>", invalidHtml);
        Assert.DoesNotContain(">Vælg en gruppe.</span>", invalidHtml);

        var response = await ComposeAsync(admin, ("RecipientType", "Person"), ("ToAddress", "en@example.com"), ("GroupId", Guid.NewGuid().ToString()),
            ("Subject", subject), ("Body", "Hej"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var sent = Assert.Single(Mail.Sent, x => x.Subject == subject);
        Assert.Equal("en@example.com", sent.ToAddress);
        Assert.True(sent.SaveCopyToSent);
        Assert.Empty(await QueuedAsync(subject));
    }

    [Fact]
    public async Task KunAdministratorer()
    {
        var marker = Marker();
        var user = await UserAsync("Almindelig Bruger");
        var groupId = await GroupAsync($"Adgang-{marker}", user.Id);
        var subject = $"Ingen adgang {marker}";
        using var parent = _factory.CreateBrowser();
        await parent.LoginAsync(user.UserName, WebAppFactory.UserPassword);

        var get = await parent.GetAsync($"/Mailbox/Compose?groupId={groupId}");
        Assert.Equal(HttpStatusCode.Redirect, get.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", get.Headers.Location?.PathAndQuery);

        var post = await parent.PostFormAsync("/Profile", "/Mailbox/Compose", ("RecipientType", "All"), ("Subject", subject), ("Body", "Hej"));
        Assert.Equal(HttpStatusCode.Redirect, post.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", post.Headers.Location?.PathAndQuery);
        Assert.Empty(await QueuedAsync(subject));
    }
}
