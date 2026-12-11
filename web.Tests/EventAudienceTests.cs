using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using web.Data;
using web.Data.Models;
using web.Managers.Assignments.Interfaces;
using web.Managers.Members.Interfaces;
using web.Managers.Notifications.Interfaces;
using web.Managers.Planning.Interfaces;
using web.Repositories.Events.Dtos;
using web.Repositories.Events.Interfaces;
using web.Repositories.Groups.Dtos;
using web.Repositories.Groups.Interfaces;
using web.Repositories.PushSubscriptions.Dtos;
using web.Repositories.PushSubscriptions.Interfaces;
using web.Repositories.Shifts.Dtos;
using web.Repositories.Shifts.Interfaces;
using web.Repositories.Users.Dtos;
using web.Repositories.Users.Interfaces;
using web.Services.Push;
using web.Tests.Infrastructure;

namespace web.Tests;

/// <summary>
/// Begivenheder til udvalgte grupper og brugere (step 23, krav K24): hvem der kan se og tilmelde sig åbne vagter,
/// beskeder og realtid kun til målgruppen, formularerne og persondata.
/// </summary>
public class EventAudienceTests : IClassFixture<WebAppFactory>
{
    private static readonly TimeSpan Expected = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan NotExpected = TimeSpan.FromSeconds(2);

    private readonly WebAppFactory _factory;

    public EventAudienceTests(WebAppFactory factory) => _factory = factory;

    // ---- Hjælpere -------------------------------------------------------------------------------------------------

    private async Task<(HttpClient Client, UserDto User)> ParentAsync(string? displayName = null)
    {
        var user = await _factory.CreateUserAsync($"mg-{Guid.NewGuid():N}@test.local", displayName: displayName ?? "Forælder");
        await _factory.CompleteProfileAsync(user.Id);
        var client = _factory.CreateBrowser();
        await client.LoginAsync(user.UserName, WebAppFactory.UserPassword);
        return (client, user);
    }

    private async Task<HttpClient> AdminAsync()
    {
        var client = _factory.CreateBrowser();
        await client.LoginAsync(WebAppFactory.AdminUserName, WebAppFactory.AdminPassword);
        return client;
    }

    private async Task<GroupDto> GroupAsync(params Guid[] memberIds)
    {
        var group = await _factory.WithServiceAsync<IGroupRepository, GroupDto?>(r => r.CreateAsync(new CreateGroupDto { Name = "G" + Guid.NewGuid().ToString("N")[..10] }))
                    ?? throw new InvalidOperationException("Gruppen findes allerede.");
        if (memberIds.Length > 0)
        {
            // Med barnets navn, så forældrenes profiler stadig er udfyldt (step 27).
            await _factory.AddMembersWithChildAsync(group.Id, memberIds);
        }

        return group;
    }

    /// <summary>En begivenhed med én vagt, som er åbnet (eller kladde) og til den angivne målgruppe.</summary>
    private async Task<(EventDto Event, ShiftDto Shift)> AudienceEventAsync(
        EventAudience audience, IEnumerable<Guid>? groupIds = null, IEnumerable<Guid>? userIds = null, bool open = true)
    {
        var day = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));
        var ev = await _factory.WithServiceAsync<IEventRepository, EventDto>(r => r.CreateAsync(new CreateEventDto
        {
            Name = $"Mål {Guid.NewGuid():N}"[..14],
            Location = "Skolen",
            StartDate = day,
            EndDate = day,
            Audience = audience,
            GroupIds = groupIds?.ToList() ?? [],
            UserIds = userIds?.ToList() ?? []
        }));
        var shift = await _factory.CreateShiftAsync(ev.Id, 5, title: $"Vagt {Guid.NewGuid():N}"[..12]);
        if (open)
        {
            await _factory.OpenShiftsAsync(shift.Id);
        }

        return (ev, shift);
    }

    private static Task<HttpResponseMessage> EnrollAsync(HttpClient client, params Guid[] shiftIds) =>
        client.PostFormAsync("/Signup", "/Signup/Enroll", shiftIds.Select(id => new KeyValuePair<string, string>("ShiftIds", id.ToString())));

    private Task<List<OpenShiftDto>> OpenFor(Guid userId) =>
        _factory.WithServiceAsync<IShiftRepository, List<OpenShiftDto>>(r => r.GetOpenAsync(DateTime.UtcNow, userId));

    private async Task<int> ActiveCountAsync(Guid shiftId, Guid? userId = null)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<WebDbContext>();
        return await db.Assignments.CountAsync(a => a.IsActive && a.ShiftId == shiftId && (userId == null || a.UserId == userId));
    }

    private Task<EventAudienceDto?> AudienceOf(Guid eventId) =>
        _factory.WithServiceAsync<IEventRepository, EventAudienceDto?>(r => r.GetAudienceAsync(eventId));

    // ---- Standard og synlighed ------------------------------------------------------------------------------------

    [Fact]
    public async Task Begivenhed_ErSomStandardTilAlleBrugere()
    {
        var ev = await _factory.CreateEventAsync();
        var shift = await _factory.CreateShiftAsync(ev.Id, 2);
        await _factory.OpenShiftsAsync(shift.Id);
        var (client, user) = await ParentAsync();

        var audience = await AudienceOf(ev.Id);

        Assert.Equal(EventAudience.Everyone, ev.Audience);
        Assert.Equal(EventAudience.Everyone, audience!.Audience);
        Assert.Empty(audience.GroupIds);
        Assert.Empty(audience.UserIds);
        Assert.Contains((await OpenFor(user.Id)), x => x.Id == shift.Id);
        Assert.Contains(shift.Title, await client.GetHtmlAsync("/Signup"));
        Assert.Null(await _factory.WithServiceAsync<IEventRepository, List<Guid>?>(r => r.GetAudienceUserIdsAsync(ev.Id)));
    }

    [Fact]
    public async Task Udvalgt_GruppeMedlem_KanSeOgTilmeldeSig_AndreKanIkke()
    {
        var (memberClient, member) = await ParentAsync();
        var (otherClient, other) = await ParentAsync();
        var group = await GroupAsync(member.Id);
        var (ev, shift) = await AudienceEventAsync(EventAudience.Selected, groupIds: [group.Id]);

        var memberHtml = await memberClient.GetHtmlAsync("/Signup");
        var otherHtml = await otherClient.GetHtmlAsync("/Signup");
        Assert.Contains(shift.Title, memberHtml);
        Assert.DoesNotContain(shift.Title, otherHtml);
        Assert.DoesNotContain(ev.Name, otherHtml);

        var denied = await EnrollAsync(otherClient, shift.Id);
        var deniedBody = await denied.Content.ReadAsStringAsync();
        Assert.DoesNotContain(shift.Title, deniedBody);
        Assert.DoesNotContain(ev.Name, deniedBody);
        Assert.Equal(0, await ActiveCountAsync(shift.Id, other.Id));

        var accepted = await EnrollAsync(memberClient, shift.Id);
        Assert.Equal(HttpStatusCode.Redirect, accepted.StatusCode);
        Assert.Equal(1, await ActiveCountAsync(shift.Id, member.Id));
    }

    [Fact]
    public async Task Udvalgt_EnkeltBruger_KanSeOgTilmeldeSig_OgBrugerUdenForKanIkke()
    {
        var (pickedClient, picked) = await ParentAsync();
        var (otherClient, other) = await ParentAsync();
        var (ev, shift) = await AudienceEventAsync(EventAudience.Selected, userIds: [picked.Id]);

        Assert.Contains(shift.Title, await pickedClient.GetHtmlAsync("/Signup"));
        Assert.DoesNotContain(shift.Title, await otherClient.GetHtmlAsync("/Signup"));
        Assert.DoesNotContain(await OpenFor(other.Id), x => x.EventId == ev.Id);

        await EnrollAsync(otherClient, shift.Id);
        Assert.Equal(0, await ActiveCountAsync(shift.Id, other.Id));
        await EnrollAsync(pickedClient, shift.Id);
        Assert.Equal(1, await ActiveCountAsync(shift.Id, picked.Id));
    }

    [Fact]
    public async Task Udvalgt_BådeGruppeOgEnkeltbruger_BeggeKanSe_OgDubletterGivesEnGang()
    {
        var (_, inGroup) = await ParentAsync();
        var (_, alone) = await ParentAsync();
        var (_, outside) = await ParentAsync();
        var group = await GroupAsync(inGroup.Id, alone.Id);
        var (ev, shift) = await AudienceEventAsync(EventAudience.Selected, groupIds: [group.Id], userIds: [alone.Id]);

        Assert.Contains(await OpenFor(inGroup.Id), x => x.Id == shift.Id);
        Assert.Contains(await OpenFor(alone.Id), x => x.Id == shift.Id);
        Assert.DoesNotContain(await OpenFor(outside.Id), x => x.Id == shift.Id);

        var recipients = await _factory.WithServiceAsync<IEventRepository, List<Guid>?>(r => r.GetAudienceUserIdsAsync(ev.Id));
        Assert.NotNull(recipients);
        Assert.Equal(2, recipients!.Count);
        Assert.Contains(inGroup.Id, recipients);
        Assert.Contains(alone.Id, recipients);
    }

    [Fact]
    public async Task OpslagFlereBrugereEfterHinanden_GiverRigtigtSvarHverGang()
    {
        // Samme forespørgsel kører for forskellige brugere i samme app: parameteren må aldrig hænge fast.
        var (_, a) = await ParentAsync();
        var (_, b) = await ParentAsync();
        var groupA = await GroupAsync(a.Id);
        var (evA, shiftA) = await AudienceEventAsync(EventAudience.Selected, groupIds: [groupA.Id]);

        for (var i = 0; i < 3; i++)
        {
            Assert.Contains(await OpenFor(a.Id), x => x.Id == shiftA.Id);
            Assert.DoesNotContain(await OpenFor(b.Id), x => x.Id == shiftA.Id);
        }

        Assert.NotNull(evA);
    }

    [Fact]
    public async Task Kladder_ErStadigSkjulteForAlle_OgIkkeMålgruppenAlene()
    {
        var (client, user) = await ParentAsync();
        var (_, shift) = await AudienceEventAsync(EventAudience.Selected, userIds: [user.Id], open: false);

        Assert.DoesNotContain(shift.Title, await client.GetHtmlAsync("/Signup"));
        await EnrollAsync(client, shift.Id);
        Assert.Equal(0, await ActiveCountAsync(shift.Id));
    }

    [Fact]
    public async Task NytGruppemedlem_FårStraksAdgang_OgFjernetMedlemMisterDen()
    {
        var (_, user) = await ParentAsync();
        var group = await GroupAsync();
        var (_, shift) = await AudienceEventAsync(EventAudience.Selected, groupIds: [group.Id]);
        Assert.DoesNotContain(await OpenFor(user.Id), x => x.Id == shift.Id);

        await _factory.WithServiceAsync<IGroupRepository, int>(r => r.AddMembersAsync(group.Id, [user.Id]));
        Assert.Contains(await OpenFor(user.Id), x => x.Id == shift.Id);

        await _factory.WithServiceAsync<IGroupRepository, bool>(r => r.RemoveMemberAsync(group.Id, user.Id));
        Assert.DoesNotContain(await OpenFor(user.Id), x => x.Id == shift.Id);
    }

    [Fact]
    public async Task SletterManGruppen_BlivBegivenhedenIkkeÅbenForAlle()
    {
        var (_, member) = await ParentAsync();
        var (_, outsider) = await ParentAsync();
        var group = await GroupAsync(member.Id);
        var (ev, shift) = await AudienceEventAsync(EventAudience.Selected, groupIds: [group.Id]);

        await _factory.WithServiceAsync<IGroupRepository, bool>(r => r.DeleteAsync(group.Id));

        var audience = await AudienceOf(ev.Id);
        Assert.Equal(EventAudience.Selected, audience!.Audience);
        Assert.Empty(audience.GroupIds);
        Assert.DoesNotContain(await OpenFor(member.Id), x => x.Id == shift.Id);
        Assert.DoesNotContain(await OpenFor(outsider.Id), x => x.Id == shift.Id);
    }

    [Fact]
    public async Task SletterManBrugeren_ForsvinderValget_MenBegivenhedenBliverUdvalgt()
    {
        var user = await _factory.CreateUserAsync($"mg-{Guid.NewGuid():N}@test.local");
        var (ev, _) = await AudienceEventAsync(EventAudience.Selected, userIds: [user.Id]);

        await _factory.WithServiceAsync<IUserRepository, bool>(r => r.DeleteAsync(user.Id));

        var audience = await AudienceOf(ev.Id);
        Assert.Equal(EventAudience.Selected, audience!.Audience);
        Assert.Empty(audience.UserIds);
    }

    [Fact]
    public async Task UdvalgtUdenNogen_ErUsynligForAlle()
    {
        var (_, user) = await ParentAsync();
        var (ev, shift) = await AudienceEventAsync(EventAudience.Selected);

        Assert.DoesNotContain(await OpenFor(user.Id), x => x.Id == shift.Id);
        Assert.Empty((await _factory.WithServiceAsync<IEventRepository, List<Guid>?>(r => r.GetAudienceUserIdsAsync(ev.Id)))!);
        using var admin = await AdminAsync();
        var html = await admin.GetHtmlAsync($"/Events/Details/{ev.Id}");
        Assert.Contains("Ingen kan se begivenheden", html);
    }

    [Fact]
    public async Task AdminsTildeling_ErUafhængigAfMålgruppen_OgVisesIMineVagter()
    {
        var (client, user) = await ParentAsync();
        var (_, shift) = await AudienceEventAsync(EventAudience.Selected);
        var admin = (await _factory.WithServiceAsync<IUserRepository, List<UserDto>>(r => r.GetAllAsync())).Single(x => x.UserName == WebAppFactory.AdminUserName);

        var result = await _factory.WithServiceAsync<IAssignmentManager, object>(async m => await m.AssignAsync(shift.Id, user.Id, admin.Id));

        Assert.Equal("Success", result.ToString());
        Assert.Contains(shift.Title, await client.GetHtmlAsync("/MyShifts"));
        // Vagten er ikke blevet "ledig" for brugeren af den grund.
        Assert.DoesNotContain(await OpenFor(user.Id), x => x.Id == shift.Id);
    }

    [Fact]
    public async Task Admin_ErIkkeUndtagetPåLedigeVagter()
    {
        var (_, member) = await ParentAsync();
        var (_, shift) = await AudienceEventAsync(EventAudience.Selected, userIds: [member.Id]);
        var admin = (await _factory.WithServiceAsync<IUserRepository, List<UserDto>>(r => r.GetAllAsync())).Single(x => x.UserName == WebAppFactory.AdminUserName);

        Assert.DoesNotContain(await OpenFor(admin.Id), x => x.Id == shift.Id);
    }

    [Fact]
    public async Task ForsidenTæller_KunVagterBrugerenMåSe()
    {
        var (client, user) = await ParentAsync();
        var (_, other) = await ParentAsync();
        var group = await GroupAsync(user.Id);
        await AudienceEventAsync(EventAudience.Selected, groupIds: [group.Id]);

        var enrollment = await _factory.WithServiceAsync<web.Managers.Enrollment.Interfaces.IEnrollmentManager, int>(async m =>
            (await m.GetHomeAsync(user.Id)).AvailableCount);
        var enrollmentOther = await _factory.WithServiceAsync<web.Managers.Enrollment.Interfaces.IEnrollmentManager, int>(async m =>
            (await m.GetHomeAsync(other.Id)).AvailableCount);

        Assert.True(enrollment > enrollmentOther);
        Assert.NotNull(client);
    }

    // ---- Formularerne ---------------------------------------------------------------------------------------------

    [Fact]
    public async Task Opret_Udvalgte_GemmerGrupperOgBrugere()
    {
        using var admin = await AdminAsync();
        var (_, user) = await ParentAsync("Valgt Person");
        var group = await GroupAsync();
        var name = $"Udvalgt {Guid.NewGuid():N}"[..16];

        var response = await admin.PostFormAsync("/Events/Create", "/Events/Create",
            ("Name", name), ("Location", "Hallen"), ("StartDate", "2027-05-01"), ("EndDate", "2027-05-01"),
            ("Audience", "Selected"), ("GroupIds", group.Id.ToString()), ("UserIds", user.Id.ToString()));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var id = Guid.Parse(response.Headers.Location!.OriginalString.Split('/').Last());
        var audience = await AudienceOf(id);
        Assert.Equal(EventAudience.Selected, audience!.Audience);
        Assert.Equal([group.Id], audience.GroupIds);
        Assert.Equal([user.Id], audience.UserIds);

        var details = await admin.GetHtmlAsync($"/Events/Details/{id}");
        Assert.Contains(group.Name, details);
        Assert.Contains("Valgt Person", details);
        Assert.Contains("Kun udvalgte", details);
        var list = await admin.GetHtmlAsync("/Events");
        Assert.Contains(group.Name, list);
    }

    [Fact]
    public async Task Opret_UdenValg_ErAlleBrugere()
    {
        using var admin = await AdminAsync();
        var name = $"Alle {Guid.NewGuid():N}"[..12];

        var response = await admin.PostFormAsync("/Events/Create", "/Events/Create",
            ("Name", name), ("Location", "Hallen"), ("StartDate", "2027-05-01"), ("EndDate", "2027-05-01"), ("Audience", "Everyone"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var id = Guid.Parse(response.Headers.Location!.OriginalString.Split('/').Last());
        Assert.Equal(EventAudience.Everyone, (await AudienceOf(id))!.Audience);
        Assert.Contains("Til alle brugere", await admin.GetHtmlAsync($"/Events/Details/{id}"));
    }

    [Fact]
    public async Task Opret_Udvalgte_UdenNogenValgt_AfvisesMedDanskFejl()
    {
        using var admin = await AdminAsync();
        var name = $"Tom {Guid.NewGuid():N}"[..12];

        var response = await admin.PostFormAsync("/Events/Create", "/Events/Create",
            ("Name", name), ("Location", "Hallen"), ("StartDate", "2027-05-01"), ("EndDate", "2027-05-01"), ("Audience", "Selected"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Vælg mindst én gruppe eller bruger, eller vælg Alle brugere.", html);
        Assert.False(await _factory.WithServiceAsync<IEventRepository, bool>(async r => (await r.SearchAsync(new EventSearchDto { Text = name })).Count > 0));
    }

    [Fact]
    public async Task Formularen_ViserValgmulighederneOgBevarerValgVedFejl()
    {
        using var admin = await AdminAsync();
        var (_, user) = await ParentAsync("Findes Til Valg");
        var group = await GroupAsync();

        var html = await admin.GetHtmlAsync("/Events/Create");
        Assert.Contains("Alle brugere", html);
        Assert.Contains("Udvalgte grupper og brugere", html);
        Assert.Contains(group.Name, html);
        Assert.Contains("Findes Til Valg", html);

        // Fejl i formularen: valget følger med tilbage.
        var failed = await admin.PostFormAsync("/Events/Create", "/Events/Create",
            ("Name", ""), ("Location", "Hallen"), ("StartDate", "2027-05-01"), ("EndDate", "2027-05-01"),
            ("Audience", "Selected"), ("GroupIds", group.Id.ToString()));
        var failedHtml = await failed.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, failed.StatusCode);
        Assert.Contains($"value=\"{group.Id}\" checked", failedHtml);
        Assert.Contains("id=\"Audience_Selected\"", failedHtml);
        Assert.Matches("id=\"Audience_Selected\"[^>]*checked", failedHtml);
        Assert.NotNull(user);
    }

    [Fact]
    public async Task Ret_SkifterMålgruppe_OgTilbageTilAlleFjernerValgene()
    {
        using var admin = await AdminAsync();
        var (_, user) = await ParentAsync();
        var group = await GroupAsync();
        var ev = await _factory.CreateEventAsync();

        var edit = await admin.GetHtmlAsync($"/Events/Edit/{ev.Id}");
        Assert.Matches("id=\"Audience_Everyone\"[^>]*checked", edit);

        var toSelected = await admin.PostFormAsync($"/Events/Edit/{ev.Id}", $"/Events/Edit/{ev.Id}",
            ("Name", ev.Name), ("Location", ev.Location), ("StartDate", ev.StartDate.ToString("yyyy-MM-dd")), ("EndDate", ev.EndDate.ToString("yyyy-MM-dd")),
            ("Audience", "Selected"), ("GroupIds", group.Id.ToString()), ("UserIds", user.Id.ToString()));
        Assert.Equal(HttpStatusCode.Redirect, toSelected.StatusCode);
        var selected = await AudienceOf(ev.Id);
        Assert.Equal(EventAudience.Selected, selected!.Audience);
        Assert.Equal([group.Id], selected.GroupIds);
        Assert.Equal([user.Id], selected.UserIds);

        var editSelected = await admin.GetHtmlAsync($"/Events/Edit/{ev.Id}");
        Assert.Matches("id=\"Audience_Selected\"[^>]*checked", editSelected);
        Assert.Contains($"value=\"{group.Id}\" checked", editSelected);

        var toEveryone = await admin.PostFormAsync($"/Events/Edit/{ev.Id}", $"/Events/Edit/{ev.Id}",
            ("Name", ev.Name), ("Location", ev.Location), ("StartDate", ev.StartDate.ToString("yyyy-MM-dd")), ("EndDate", ev.EndDate.ToString("yyyy-MM-dd")),
            ("Audience", "Everyone"), ("GroupIds", group.Id.ToString()), ("UserIds", user.Id.ToString()));
        Assert.Equal(HttpStatusCode.Redirect, toEveryone.StatusCode);
        var everyone = await AudienceOf(ev.Id);
        Assert.Equal(EventAudience.Everyone, everyone!.Audience);
        Assert.Empty(everyone.GroupIds);
        Assert.Empty(everyone.UserIds);
    }

    [Fact]
    public async Task Ret_ÆndrerHvemDerKanSe_ISammeØjeblik()
    {
        var (_, member) = await ParentAsync();
        var (_, newcomer) = await ParentAsync();
        var (ev, shift) = await AudienceEventAsync(EventAudience.Selected, userIds: [member.Id]);
        using var admin = await AdminAsync();

        var response = await admin.PostFormAsync($"/Events/Edit/{ev.Id}", $"/Events/Edit/{ev.Id}",
            ("Name", ev.Name), ("Location", ev.Location), ("StartDate", ev.StartDate.ToString("yyyy-MM-dd")), ("EndDate", ev.EndDate.ToString("yyyy-MM-dd")),
            ("Audience", "Selected"), ("UserIds", newcomer.Id.ToString()));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.DoesNotContain(await OpenFor(member.Id), x => x.Id == shift.Id);
        Assert.Contains(await OpenFor(newcomer.Id), x => x.Id == shift.Id);
    }

    [Fact]
    public async Task UkendteIdIFormularen_Ignoreres()
    {
        using var admin = await AdminAsync();
        var (_, user) = await ParentAsync();
        var name = $"Ukendt {Guid.NewGuid():N}"[..14];

        var response = await admin.PostFormAsync("/Events/Create", "/Events/Create",
            ("Name", name), ("Location", "Hallen"), ("StartDate", "2027-05-01"), ("EndDate", "2027-05-01"),
            ("Audience", "Selected"), ("GroupIds", Guid.NewGuid().ToString()), ("UserIds", Guid.NewGuid().ToString()), ("UserIds", user.Id.ToString()));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var id = Guid.Parse(response.Headers.Location!.OriginalString.Split('/').Last());
        var audience = await AudienceOf(id);
        Assert.Empty(audience!.GroupIds);
        Assert.Equal([user.Id], audience.UserIds);
    }

    [Fact]
    public async Task UgyldigMålgruppe_GiverFejlIFormularenOgGemmerIntet()
    {
        using var admin = await AdminAsync();
        var name = $"Ugyldig {Guid.NewGuid():N}"[..14];

        var response = await admin.PostFormAsync("/Events/Create", "/Events/Create",
            ("Name", name), ("Location", "Hallen"), ("StartDate", "2027-05-01"), ("EndDate", "2027-05-01"), ("Audience", "Alle-og-enhver"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await _factory.WithServiceAsync<IEventRepository, List<EventDto>>(r => r.SearchAsync(new EventSearchDto { Text = name })));
    }

    [Fact]
    public async Task BrugerKanIkkeRetteMålgruppen()
    {
        var (client, _) = await ParentAsync();
        var ev = await _factory.CreateEventAsync();

        var response = await client.PostFormAsync("/Profile", $"/Events/Edit/{ev.Id}",
            ("Name", ev.Name), ("Location", ev.Location), ("StartDate", ev.StartDate.ToString("yyyy-MM-dd")), ("EndDate", ev.EndDate.ToString("yyyy-MM-dd")),
            ("Audience", "Selected"), ("UserIds", Guid.NewGuid().ToString()));

        Assert.True(response.StatusCode == HttpStatusCode.Redirect && response.Headers.Location!.OriginalString.Contains("/Account/AccessDenied"));
        Assert.Equal(EventAudience.Everyone, (await AudienceOf(ev.Id))!.Audience);
    }

    [Fact]
    public async Task Gruppelisten_ViserAntalBegivenheder()
    {
        using var admin = await AdminAsync();
        var group = await GroupAsync();
        await AudienceEventAsync(EventAudience.Selected, groupIds: [group.Id]);
        await AudienceEventAsync(EventAudience.Selected, groupIds: [group.Id]);

        var found = (await _factory.WithServiceAsync<IGroupRepository, List<GroupDto>>(r => r.GetAllAsync())).Single(x => x.Id == group.Id);
        Assert.Equal(2, found.EventCount);

        var html = await admin.GetHtmlAsync("/Groups");
        Assert.Contains("2 begivenheder", html);
    }

    // ---- Beskeder og realtid --------------------------------------------------------------------------------------

    private async Task<string> SubscribeAsync(Guid userId)
    {
        var endpoint = FakePushService.NewEndpoint();
        await _factory.WithServiceAsync<IPushSubscriptionRepository, object>(async r =>
        {
            await r.SaveAsync(new SavePushSubscriptionDto { UserId = userId, Endpoint = endpoint, P256dh = "p256dh-test", Auth = "auth-test" });
            return new object();
        });
        return endpoint;
    }

    private async Task<List<Notification>> QueuedForAsync(IEnumerable<Guid> userIds)
    {
        var ids = userIds.ToList();
        await using var scope = _factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<WebDbContext>().Notifications.AsNoTracking()
            .Where(x => ids.Contains(x.UserId) && x.Kind == web.Infrastructure.Notifications.NotificationKinds.ShiftsOpened)
            .ToListAsync();
    }

    private async Task OpenForRealAndQueueAsync(Guid eventId, params Guid[] shiftIds)
    {
        var admin = (await _factory.WithServiceAsync<IUserRepository, List<UserDto>>(r => r.GetAllAsync())).Single(x => x.UserName == WebAppFactory.AdminUserName);
        await _factory.WithServiceAsync<IShiftRepository, List<Guid>>(r => r.OpenAsync(eventId, shiftIds, admin.Id));
        await _factory.WithServiceAsync<INotificationManager, int>(m => m.QueueOpenedShiftsAsync());
    }

    [Fact]
    public async Task PushOgMail_ErKunTilMålgruppen()
    {
        var (_, member) = await ParentAsync();
        var (_, alone) = await ParentAsync();
        var (_, outsider) = await ParentAsync();
        foreach (var user in new[] { member, alone, outsider })
        {
            await SubscribeAsync(user.Id);
        }

        var group = await GroupAsync(member.Id);
        var (ev, shift) = await AudienceEventAsync(EventAudience.Selected, groupIds: [group.Id], userIds: [alone.Id], open: false);

        await OpenForRealAndQueueAsync(ev.Id, shift.Id);

        var queued = await QueuedForAsync([member.Id, alone.Id, outsider.Id]);
        Assert.Contains(queued, x => x.UserId == member.Id && x.Channel == NotificationChannel.Push);
        Assert.Contains(queued, x => x.UserId == member.Id && x.Channel == NotificationChannel.Email);
        Assert.Contains(queued, x => x.UserId == alone.Id && x.Channel == NotificationChannel.Push);
        Assert.DoesNotContain(queued, x => x.UserId == outsider.Id);
    }

    [Fact]
    public async Task PushOgMail_TilAlleNårBegivenhedenErTilAlle()
    {
        var (_, a) = await ParentAsync();
        var (_, b) = await ParentAsync();
        await SubscribeAsync(a.Id);
        await SubscribeAsync(b.Id);
        var ev = await _factory.CreateEventAsync();
        var shift = await _factory.CreateShiftAsync(ev.Id, 3);

        await OpenForRealAndQueueAsync(ev.Id, shift.Id);

        var queued = await QueuedForAsync([a.Id, b.Id]);
        Assert.Contains(queued, x => x.UserId == a.Id);
        Assert.Contains(queued, x => x.UserId == b.Id);
    }

    [Fact]
    public async Task PushOgMail_FåsIkkeAfEnBrugerDerErMeldtUdAfGruppenFørFrigivelsen()
    {
        var (_, stays) = await ParentAsync();
        var (_, leaves) = await ParentAsync();
        await SubscribeAsync(stays.Id);
        await SubscribeAsync(leaves.Id);
        var group = await GroupAsync(stays.Id, leaves.Id);
        var (ev, shift) = await AudienceEventAsync(EventAudience.Selected, groupIds: [group.Id], open: false);
        await _factory.WithServiceAsync<IGroupRepository, bool>(r => r.RemoveMemberAsync(group.Id, leaves.Id));

        await OpenForRealAndQueueAsync(ev.Id, shift.Id);

        var queued = await QueuedForAsync([stays.Id, leaves.Id]);
        Assert.Contains(queued, x => x.UserId == stays.Id);
        Assert.DoesNotContain(queued, x => x.UserId == leaves.Id);
    }

    private async Task<(HttpClient Browser, HubConnection Hub)> ConnectAsync(string userName, string password)
    {
        var cookies = new System.Net.CookieContainer();
        var browser = _factory.CreateDefaultClient(new CookieContainerHandler(cookies));
        await browser.LoginAsync(userName, password);
        var cookieHeader = cookies.GetCookieHeader(browser.BaseAddress!);
        var hub = new HubConnectionBuilder()
            .WithUrl(new Uri(_factory.Server.BaseAddress, "/hubs/shifts"), options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.Headers["Cookie"] = cookieHeader;
            })
            .Build();
        await hub.StartAsync();
        return (browser, hub);
    }

    private static TaskCompletionSource<JsonElement> Listen(HubConnection hub, string name)
    {
        var tcs = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<JsonElement>(name, payload => tcs.TrySetResult(payload));
        return tcs;
    }

    [Fact]
    public async Task Realtid_VedFrigivelse_KunTilMålgruppen()
    {
        var member = await _factory.CreateUserAsync($"mg-{Guid.NewGuid():N}@test.local");
        var outsider = await _factory.CreateUserAsync($"mg-{Guid.NewGuid():N}@test.local");
        var group = await GroupAsync(member.Id);
        var (ev, shift) = await AudienceEventAsync(EventAudience.Selected, groupIds: [group.Id], open: false);
        var (_, memberHub) = await ConnectAsync(member.UserName, WebAppFactory.UserPassword);
        var (_, outsiderHub) = await ConnectAsync(outsider.UserName, WebAppFactory.UserPassword);
        await using var m = memberHub;
        await using var o = outsiderHub;
        var memberGot = Listen(memberHub, "shiftsOpened");
        var outsiderGot = Listen(outsiderHub, "shiftsOpened");
        using var admin = await AdminAsync();

        await admin.PostFormAsync($"/Events/Open/{ev.Id}", $"/Events/Open/{ev.Id}", ("ShiftIds", shift.Id.ToString()));

        var payload = await memberGot.Task.WaitAsync(Expected);
        Assert.Equal(ev.Id.ToString(), payload.GetProperty("eventId").GetString());
        await Assert.ThrowsAsync<TimeoutException>(() => outsiderGot.Task.WaitAsync(NotExpected));
    }

    [Fact]
    public async Task Realtid_VedSkiftAfMålgruppe_FårBådeDemDerMisterOgDemDerFårAdgangBesked()
    {
        var loses = await _factory.CreateUserAsync($"mg-{Guid.NewGuid():N}@test.local");
        var gains = await _factory.CreateUserAsync($"mg-{Guid.NewGuid():N}@test.local");
        var bystander = await _factory.CreateUserAsync($"mg-{Guid.NewGuid():N}@test.local");
        var (ev, _) = await AudienceEventAsync(EventAudience.Selected, userIds: [loses.Id]);
        var (_, losesHub) = await ConnectAsync(loses.UserName, WebAppFactory.UserPassword);
        var (_, gainsHub) = await ConnectAsync(gains.UserName, WebAppFactory.UserPassword);
        var (_, bystanderHub) = await ConnectAsync(bystander.UserName, WebAppFactory.UserPassword);
        await using var l = losesHub;
        await using var g = gainsHub;
        await using var b = bystanderHub;
        var losesGot = Listen(losesHub, "shiftsChanged");
        var gainsGot = Listen(gainsHub, "shiftsChanged");
        var bystanderGot = Listen(bystanderHub, "shiftsChanged");
        using var admin = await AdminAsync();

        await admin.PostFormAsync($"/Events/Edit/{ev.Id}", $"/Events/Edit/{ev.Id}",
            ("Name", ev.Name), ("Location", ev.Location), ("StartDate", ev.StartDate.ToString("yyyy-MM-dd")), ("EndDate", ev.EndDate.ToString("yyyy-MM-dd")),
            ("Audience", "Selected"), ("UserIds", gains.Id.ToString()));

        await losesGot.Task.WaitAsync(Expected);
        await gainsGot.Task.WaitAsync(Expected);
        await Assert.ThrowsAsync<TimeoutException>(() => bystanderGot.Task.WaitAsync(NotExpected));
    }

    [Fact]
    public async Task Realtid_VedTilmelding_KunTilMålgruppen()
    {
        var member = await _factory.CreateUserAsync($"mg-{Guid.NewGuid():N}@test.local");
        var enrolling = await _factory.CreateUserAsync($"mg-{Guid.NewGuid():N}@test.local");
        var outsider = await _factory.CreateUserAsync($"mg-{Guid.NewGuid():N}@test.local");
        await _factory.CompleteProfileAsync(enrolling.Id);
        var group = await GroupAsync(member.Id, enrolling.Id);
        var (_, shift) = await AudienceEventAsync(EventAudience.Selected, groupIds: [group.Id]);
        var (enrollBrowser, enrollHub) = await ConnectAsync(enrolling.UserName, WebAppFactory.UserPassword);
        var (_, memberHub) = await ConnectAsync(member.UserName, WebAppFactory.UserPassword);
        var (_, outsiderHub) = await ConnectAsync(outsider.UserName, WebAppFactory.UserPassword);
        await using var e = enrollHub;
        await using var m = memberHub;
        await using var o = outsiderHub;
        var memberGot = Listen(memberHub, "shiftsChanged");
        var outsiderGot = Listen(outsiderHub, "shiftsChanged");

        await EnrollAsync(enrollBrowser, shift.Id);

        await memberGot.Task.WaitAsync(Expected);
        await Assert.ThrowsAsync<TimeoutException>(() => outsiderGot.Task.WaitAsync(NotExpected));
    }

    // ---- Persondata -----------------------------------------------------------------------------------------------

    [Fact]
    public async Task Dataudtræk_ViserBegivenhederBrugerenErValgtTilSomEnkeltperson()
    {
        var (client, user) = await ParentAsync();
        var (ev, _) = await AudienceEventAsync(EventAudience.Selected, userIds: [user.Id]);
        var (viaGroup, _) = await AudienceEventAsync(EventAudience.Selected, groupIds: [(await GroupAsync(user.Id)).Id]);

        var response = await client.GetAsync("/Profile/Export");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var selected = json.RootElement.GetProperty("UdvalgteBegivenheder").EnumerateArray().Select(x => x.GetString()).ToList();

        Assert.Contains(ev.Name, selected);
        Assert.DoesNotContain(viaGroup.Name, selected);
    }

    [Fact]
    public async Task Anonymisering_FjernerBrugerenSomEnkeltvalgtPåBegivenheder()
    {
        var user = await _factory.CreateUserAsync($"mg-{Guid.NewGuid():N}@test.local");
        var (ev, _) = await AudienceEventAsync(EventAudience.Selected, userIds: [user.Id]);

        await _factory.WithServiceAsync<IMemberManager, object>(async m => await m.AnonymizeMemberAsync(user.Id));

        var audience = await AudienceOf(ev.Id);
        Assert.Empty(audience!.UserIds);
        Assert.Empty(await _factory.WithServiceAsync<IEventRepository, List<string>>(r => r.GetSelectedEventNamesForUserAsync(user.Id)));
    }

    [Fact]
    public async Task OmDineData_NævnerAtGrupperOgValgBestemmerHvemDerKanSeBegivenheder()
    {
        using var client = _factory.CreateBrowser();

        var html = await client.GetHtmlAsync("/Home/Privacy");

        Assert.Contains("valgt dig til som enkeltperson", html);
    }

    [Fact]
    public async Task Manager_OpdatererMålgruppen_OgReturnererNullForUkendtBegivenhed()
    {
        var missing = await _factory.WithServiceAsync<IPlanningManager, EventDto?>(m => m.UpdateEventAsync(Guid.NewGuid(), new UpdateEventDto
        {
            Name = "X", Location = "Y", StartDate = new DateOnly(2027, 1, 1), EndDate = new DateOnly(2027, 1, 1)
        }));

        Assert.Null(missing);
    }

    [Fact]
    public async Task EnBegivenhedMedUdvalgteKanIkkeGemmesMedForkertePerioder_IndenMålgruppenÆndres()
    {
        // Periodefejl stopper hele formularen, så målgruppen forbliver uændret.
        using var admin = await AdminAsync();
        var (_, user) = await ParentAsync();
        var ev = await _factory.CreateEventAsync();

        var response = await admin.PostFormAsync($"/Events/Edit/{ev.Id}", $"/Events/Edit/{ev.Id}",
            ("Name", ev.Name), ("Location", ev.Location), ("StartDate", "2027-05-10"), ("EndDate", "2027-05-01"),
            ("Audience", "Selected"), ("UserIds", user.Id.ToString()));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(EventAudience.Everyone, (await AudienceOf(ev.Id))!.Audience);
    }
}
