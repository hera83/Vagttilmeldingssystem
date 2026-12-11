using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using web.Data.Models;
using web.Extensions;
using web.Repositories.Assignments.Dtos;
using web.Repositories.Assignments.Interfaces;
using web.Repositories.Shifts.Dtos;
using web.Repositories.Users.Dtos;
using web.Tests.Infrastructure;

namespace web.Tests;

/// <summary>
/// Ingen overlappende vagter (krav K27, step 28): en bruger kan ikke tilmelde sig en vagt, der ligger i samme tidsrum som en af
/// brugerens vagter i en hvilken som helst begivenhed, eller vælge to vagter i samme tidsrum. Administratoren får en advarsel
/// og kan tildele alligevel.
/// </summary>
public class OverlapTests : IClassFixture<WebAppFactory>
{
    private readonly WebAppFactory _factory;

    public OverlapTests(WebAppFactory factory) => _factory = factory;

    // Alle vagter i TestData varer 2 timer. Testene bruger hver sin bruger, så de ikke påvirker hinanden.
    private static DateTime At(int hour) => DateTime.UtcNow.Date.AddDays(40).AddHours(hour);

    private async Task<(HttpClient Client, UserDto User)> ParentAsync()
    {
        var user = await _factory.CreateUserAsync($"overlap-{Guid.NewGuid():N}@test.local", displayName: "Forælder Overlap");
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

    private async Task<ShiftDto> OpenShiftAsync(Guid eventId, int hour, string title, int capacity = 4)
    {
        var shift = await _factory.CreateShiftAsync(eventId, capacity, At(hour), title);
        await _factory.OpenShiftsAsync(shift.Id);
        return shift;
    }

    private async Task<AssignResultDto> BookAsync(Guid userId, bool onlyOpen, bool allowOverlap = false, params Guid[] shiftIds)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IAssignmentRepository>();
        return await repository.CreateManyAsync(new CreateAssignmentsDto
        {
            UserId = userId,
            ShiftIds = [.. shiftIds],
            Source = onlyOpen ? AssignmentSource.Self : AssignmentSource.Admin,
            OnlyOpen = onlyOpen,
            AllowOverlap = allowOverlap
        });
    }

    private Task<List<MyShiftDto>> MineAsync(Guid userId) =>
        _factory.WithServiceAsync<IAssignmentRepository, List<MyShiftDto>>(r => r.GetActiveForUserAsync(userId));

    private static Task<HttpResponseMessage> EnrollAsync(HttpClient client, params Guid[] shiftIds) =>
        client.PostFormAsync("/Signup", "/Signup/Enroll", shiftIds.Select(id => new KeyValuePair<string, string>("ShiftIds", id.ToString())));

    private static string Expected(ShiftDto shift, string eventName) =>
        $"{shift.Title} ({eventName}), {shift.StartUtc.ToDanishDateText()} kl. {DateTimeExtensions.ToDanishTimeRangeText(shift.StartUtc, shift.EndUtc)}";

    // Checkboksen for en vagt på siden Ledige vagter.
    private static string Checkbox(string html, Guid shiftId) =>
        Regex.Match(html, $"<input type=\"checkbox\" id=\"shift-{shiftId:N}\"[^>]*>").Value;

    [Fact]
    public void Overlaps_StartFoerSlutOgSlutEfterStart()
    {
        var eight = At(8);
        Assert.True(DateTimeExtensions.Overlaps(eight, eight.AddHours(2), eight.AddHours(1), eight.AddHours(3)));
        Assert.True(DateTimeExtensions.Overlaps(eight, eight.AddHours(4), eight.AddHours(1), eight.AddHours(2)));
        Assert.False(DateTimeExtensions.Overlaps(eight, eight.AddHours(1), eight.AddHours(1), eight.AddHours(2)));
        Assert.False(DateTimeExtensions.Overlaps(eight.AddHours(1), eight.AddHours(2), eight, eight.AddHours(1)));
    }

    [Fact]
    public async Task VagtIAndenBegivenhed_ISammeTidsrum_Afvises()
    {
        var a = await _factory.CreateEventAsync();
        var b = await _factory.CreateEventAsync();
        var mine = await OpenShiftAsync(a.Id, 8, "Opstilling");
        var other = await OpenShiftAsync(b.Id, 9, "Kiosk");
        var (_, user) = await ParentAsync();
        Assert.True((await BookAsync(user.Id, onlyOpen: true, shiftIds: mine.Id)).Succeeded);

        var result = await BookAsync(user.Id, onlyOpen: true, shiftIds: other.Id);

        Assert.False(result.Succeeded);
        var failure = Assert.Single(result.Failures);
        Assert.Equal(AssignFailureReason.Overlap, failure.Reason);
        Assert.Equal(mine.Id, failure.OverlapsWith?.ShiftId);
        Assert.Equal(a.Name, failure.OverlapsWith?.EventName);
        Assert.Equal([mine.Id], (await MineAsync(user.Id)).Select(x => x.ShiftId));
    }

    [Fact]
    public async Task VagterDerStoederOpTilHinanden_Tillades()
    {
        var ev = await _factory.CreateEventAsync();
        var first = await OpenShiftAsync(ev.Id, 8, "Opstilling");
        var next = await OpenShiftAsync(ev.Id, 10, "Kiosk");
        var (_, user) = await ParentAsync();

        Assert.True((await BookAsync(user.Id, onlyOpen: true, shiftIds: first.Id)).Succeeded);
        Assert.True((await BookAsync(user.Id, onlyOpen: true, shiftIds: next.Id)).Succeeded);
        Assert.Equal(2, (await MineAsync(user.Id)).Count);
    }

    [Fact]
    public async Task ToValgteVagterISammeTidsrum_IngenTildeles()
    {
        var ev = await _factory.CreateEventAsync();
        var kiosk = await OpenShiftAsync(ev.Id, 8, "Kiosk");
        var bar = await OpenShiftAsync(ev.Id, 9, "Bar");
        var later = await OpenShiftAsync(ev.Id, 14, "Oprydning");
        var (_, user) = await ParentAsync();

        var result = await BookAsync(user.Id, onlyOpen: true, shiftIds: [kiosk.Id, bar.Id, later.Id]);

        Assert.False(result.Succeeded);
        Assert.Equal([kiosk.Id, bar.Id], result.Failures.Select(x => x.ShiftId));
        Assert.All(result.Failures, x => Assert.Equal(AssignFailureReason.Overlap, x.Reason));
        Assert.Equal(bar.Id, result.Failures[0].OverlapsWith?.ShiftId);
        Assert.Equal(kiosk.Id, result.Failures[1].OverlapsWith?.ShiftId);
        Assert.Empty(await MineAsync(user.Id));
    }

    [Fact]
    public async Task FjernetVagt_TaellerIkke()
    {
        var ev = await _factory.CreateEventAsync();
        var removed = await OpenShiftAsync(ev.Id, 8, "Opstilling");
        var other = await OpenShiftAsync(ev.Id, 9, "Kiosk");
        var (_, user) = await ParentAsync();
        Assert.True((await BookAsync(user.Id, onlyOpen: false, shiftIds: removed.Id)).Succeeded);
        var assignmentId = (await MineAsync(user.Id)).Single().AssignmentId;
        await _factory.WithServiceAsync<IAssignmentRepository, AssignmentDto?>(r => r.CancelAsync(assignmentId, user.Id));

        Assert.True((await BookAsync(user.Id, onlyOpen: true, shiftIds: other.Id)).Succeeded);
    }

    [Fact]
    public async Task TildeltKladde_Taeller()
    {
        var hidden = await _factory.CreateEventAsync();
        var draft = await _factory.CreateShiftAsync(hidden.Id, 2, At(8), "Skjult opstilling");
        var ev = await _factory.CreateEventAsync();
        var open = await OpenShiftAsync(ev.Id, 9, "Kiosk");
        var (_, user) = await ParentAsync();
        Assert.True((await BookAsync(user.Id, onlyOpen: false, shiftIds: draft.Id)).Succeeded);

        var result = await BookAsync(user.Id, onlyOpen: true, shiftIds: open.Id);

        Assert.Equal(AssignFailureReason.Overlap, Assert.Single(result.Failures).Reason);
    }

    [Fact]
    public async Task AllowOverlap_TildelerAlligevel_OgSammeVagtErStadigAlreadyAssigned()
    {
        var ev = await _factory.CreateEventAsync();
        var first = await OpenShiftAsync(ev.Id, 8, "Opstilling");
        var second = await OpenShiftAsync(ev.Id, 9, "Kiosk");
        var (_, user) = await ParentAsync();
        Assert.True((await BookAsync(user.Id, onlyOpen: false, shiftIds: first.Id)).Succeeded);

        Assert.True((await BookAsync(user.Id, onlyOpen: false, allowOverlap: true, shiftIds: second.Id)).Succeeded);
        Assert.Equal(AssignFailureReason.AlreadyAssigned, Assert.Single((await BookAsync(user.Id, onlyOpen: true, shiftIds: first.Id)).Failures).Reason);
    }

    [Fact]
    public async Task SamtidigeTilmeldinger_ISammeTidsrum_KunEnLykkes()
    {
        var a = await _factory.CreateEventAsync();
        var b = await _factory.CreateEventAsync();
        var shiftA = await OpenShiftAsync(a.Id, 8, "Opstilling", capacity: 50);
        var shiftB = await OpenShiftAsync(b.Id, 9, "Kiosk", capacity: 50);
        var (_, user) = await ParentAsync();

        // Mange samtidige forsøg fra samme bruger (fx to faner) på to vagter i samme tidsrum.
        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => Task.Run(() =>
            BookAsync(user.Id, onlyOpen: true, shiftIds: i % 2 == 0 ? shiftA.Id : shiftB.Id))));

        Assert.Single(await MineAsync(user.Id));
        Assert.Single(results, r => r.Succeeded);
    }

    [Fact]
    public async Task LedigeVagter_ViserSammeTidsrum_OgSpaerrerKunDenVagt()
    {
        var a = await _factory.CreateEventAsync();
        var b = await _factory.CreateEventAsync();
        var mine = await OpenShiftAsync(a.Id, 8, "Opstilling");
        var busy = await OpenShiftAsync(b.Id, 9, "Kiosk");
        var free = await OpenShiftAsync(b.Id, 10, "Oprydning");
        var (client, user) = await ParentAsync();
        Assert.True((await BookAsync(user.Id, onlyOpen: true, shiftIds: mine.Id)).Succeeded);

        var html = await client.GetHtmlAsync($"/Signup?eventId={b.Id}");

        Assert.Contains($"Samme tidsrum som din vagt {Expected(mine, a.Name)}.", html);
        Assert.Contains("data-locked=\"true\"", Checkbox(html, busy.Id));
        Assert.Contains("disabled", Checkbox(html, busy.Id));
        Assert.Contains("data-locked=\"false\"", Checkbox(html, free.Id));
        Assert.DoesNotContain("disabled", Checkbox(html, free.Id));
        Assert.Contains($"data-start=\"{new DateTimeOffset(free.StartUtc, TimeSpan.Zero).ToUnixTimeMilliseconds()}\"", Checkbox(html, free.Id));
        Assert.Contains("Samme tidsrum</span>", html);
        // Begivenhedskortet tæller kun vagter, brugeren kan vælge.
        Assert.Matches(new Regex($"href=\"/Signup\\?eventId={b.Id}\"[\\s\\S]*?>1 ledige<"), html);
    }

    [Fact]
    public async Task Tilmelding_OverlapMedEgenVagt_GiverForstaaeligBesked()
    {
        var a = await _factory.CreateEventAsync();
        var b = await _factory.CreateEventAsync();
        var mine = await OpenShiftAsync(a.Id, 8, "Opstilling");
        var busy = await OpenShiftAsync(b.Id, 9, "Kiosk");
        var free = await OpenShiftAsync(b.Id, 12, "Oprydning");
        var (client, user) = await ParentAsync();
        Assert.True((await BookAsync(user.Id, onlyOpen: true, shiftIds: mine.Id)).Succeeded);

        // Checkboksen er spærret, men en manipuleret POST afgøres af serveren.
        var response = await EnrollAsync(client, busy.Id, free.Id);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Du er ikke tilmeldt nogen af vagterne", html);
        Assert.Contains($"ligger i samme tidsrum som din vagt {Expected(mine, a.Name)}. Du kan ikke være to steder på samme tid.", html);
        Assert.Single(await MineAsync(user.Id));
    }

    [Fact]
    public async Task Tilmelding_ToValgteISammeTidsrum_EnBeskedPrPar()
    {
        var ev = await _factory.CreateEventAsync();
        var kiosk = await OpenShiftAsync(ev.Id, 8, "Kiosken");
        var bar = await OpenShiftAsync(ev.Id, 9, "Baren");
        var (client, user) = await ParentAsync();

        var html = await (await EnrollAsync(client, kiosk.Id, bar.Id)).Content.ReadAsStringAsync();

        Assert.Single(Regex.Matches(html, "ligger i samme tidsrum \\("));
        Assert.Contains("Kiosken og Baren ligger i samme tidsrum", html);
        Assert.Contains("Vælg kun én af dem.", html);
        Assert.Empty(await MineAsync(user.Id));
    }

    [Fact]
    public async Task ManipuleretPost_MedKladdeISammeTidsrum_AfsloererIkkeKladden()
    {
        var ev = await _factory.CreateEventAsync();
        var mine = await OpenShiftAsync(ev.Id, 8, "Opstilling");
        var draft = await _factory.CreateShiftAsync(ev.Id, 4, At(9), "Hemmelig kladde");
        var (client, user) = await ParentAsync();
        Assert.True((await BookAsync(user.Id, onlyOpen: true, shiftIds: mine.Id)).Succeeded);

        var html = await (await EnrollAsync(client, draft.Id)).Content.ReadAsStringAsync();

        Assert.Contains("En af de valgte vagter er ikke åben for tilmelding.", html);
        Assert.DoesNotContain("Hemmelig kladde", html);
        Assert.DoesNotContain("samme tidsrum som din vagt", html);
    }

    [Fact]
    public async Task Admin_Tildel_Overlap_GiverAdvarsel_OgTildelAlligevel()
    {
        var a = await _factory.CreateEventAsync();
        var b = await _factory.CreateEventAsync();
        var mine = await OpenShiftAsync(a.Id, 8, "Opstilling");
        var other = await _factory.CreateShiftAsync(b.Id, 4, At(9), "Kiosk");
        var (_, user) = await ParentAsync();
        Assert.True((await BookAsync(user.Id, onlyOpen: true, shiftIds: mine.Id)).Succeeded);
        using var admin = await AdminAsync();

        // Kandidaten er markeret som optaget.
        var page = await admin.GetHtmlAsync($"/Shifts/Assign/{other.Id}");
        Assert.Contains($"Optaget: {Expected(mine, a.Name)}", page);
        Assert.DoesNotContain("Tildel alligevel", page);

        // Første forsøg: ingen tildeling, men en advarsel med Tildel alligevel.
        var response = await admin.PostFormAsync($"/Shifts/Assign/{other.Id}", $"/Shifts/Assign/{other.Id}", ("userId", user.Id.ToString()));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!.OriginalString;
        Assert.Contains($"confirmUserId={user.Id}", location);
        Assert.Single(await MineAsync(user.Id));

        var warning = await admin.GetHtmlAsync(location);
        Assert.Contains("Forælder Overlap har allerede en vagt i samme tidsrum:", warning);
        Assert.Contains(Expected(mine, a.Name), warning);
        Assert.Contains("Tildel alligevel", warning);
        Assert.Contains("name=\"allowOverlap\" value=\"true\"", warning);

        // Tildel alligevel.
        response = await admin.PostFormAsync(location, $"/Shifts/Assign/{other.Id}", ("userId", user.Id.ToString()), ("allowOverlap", "true"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.DoesNotContain("confirmUserId", response.Headers.Location!.OriginalString);
        Assert.Equal(2, (await MineAsync(user.Id)).Count);
        Assert.Contains("Brugeren er sat på vagten.", await admin.GetHtmlAsync(response.Headers.Location.OriginalString));
    }

    [Fact]
    public async Task Admin_Bekraeftelse_VisesKunVedReeltOverlap()
    {
        var ev = await _factory.CreateEventAsync();
        var shift = await _factory.CreateShiftAsync(ev.Id, 4, At(16), "Aftenvagt");
        var (_, user) = await ParentAsync();
        using var admin = await AdminAsync();

        // Et confirmUserId i adressen uden overlap (eller for en ukendt bruger) viser ingen advarsel.
        Assert.DoesNotContain("Tildel alligevel", await admin.GetHtmlAsync($"/Shifts/Assign/{shift.Id}?confirmUserId={user.Id}"));
        Assert.DoesNotContain("Tildel alligevel", await admin.GetHtmlAsync($"/Shifts/Assign/{shift.Id}?confirmUserId={Guid.NewGuid()}"));

        // Uden overlap tildeles der med det samme.
        var response = await admin.PostFormAsync($"/Shifts/Assign/{shift.Id}", $"/Shifts/Assign/{shift.Id}", ("userId", user.Id.ToString()));
        Assert.DoesNotContain("confirmUserId", response.Headers.Location!.OriginalString);
        Assert.Single(await MineAsync(user.Id));
    }

    [Fact]
    public async Task AlmindeligBruger_KanIkkeTildeleAlligevel()
    {
        var ev = await _factory.CreateEventAsync();
        var shift = await _factory.CreateShiftAsync(ev.Id, 4, At(18), "Natvagt");
        var (client, user) = await ParentAsync();

        var response = await client.PostFormAsync("/Signup", $"/Shifts/Assign/{shift.Id}", ("userId", user.Id.ToString()), ("allowOverlap", "true"));

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("/Account/AccessDenied", response.Headers.Location?.OriginalString);
        Assert.Empty(await MineAsync(user.Id));
    }
}
