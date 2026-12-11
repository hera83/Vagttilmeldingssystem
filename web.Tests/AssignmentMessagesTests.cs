using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using web.Data;
using web.Data.Models;
using web.Infrastructure.Notifications;
using web.Managers.Notifications.Interfaces;
using web.Repositories.Profiles.Interfaces;
using web.Repositories.PushSubscriptions.Dtos;
using web.Repositories.PushSubscriptions.Interfaces;
using web.Repositories.Users.Dtos;
using web.Repositories.Users.Interfaces;
using web.Tests.Infrastructure;

namespace web.Tests;

/// <summary>
/// Step 29: besked til brugeren, når administratoren sætter brugeren på eller fjerner brugeren fra en vagt, og push-bekræftelse
/// ved egen tilmelding. Kanalerne følger brugerens valg: push, hvis push er slået til på en enhed, og e-mail, hvis E-mail-beskeder er til.
/// </summary>
public class AssignmentMessagesTests : IClassFixture<WebAppFactory>
{
    private readonly WebAppFactory _factory;

    public AssignmentMessagesTests(WebAppFactory factory) => _factory = factory;

    private Task<T> With<T>(Func<IServiceProvider, Task<T>> action) => _factory.WithServiceAsync<IServiceProvider, T>(action);

    private Task<int> SendDueAsync() => With(sp => sp.GetRequiredService<INotificationManager>().SendDueAsync());

    private async Task<HttpClient> AdminAsync()
    {
        var admin = _factory.CreateBrowser();
        await admin.LoginAsync(WebAppFactory.AdminUserName, WebAppFactory.AdminPassword);
        return admin;
    }

    private Task<UserDto> UserAsync(string displayName = "Bo Besked") =>
        _factory.CreateUserAsync($"besked-{Guid.NewGuid():N}@test.local", displayName: displayName);

    private Task<string> SubscribeAsync(Guid userId) =>
        With(async sp =>
        {
            var endpoint = FakePushService.NewEndpoint();
            await sp.GetRequiredService<IPushSubscriptionRepository>().SaveAsync(new SavePushSubscriptionDto
            {
                UserId = userId,
                Endpoint = endpoint,
                P256dh = "p256dh-test",
                Auth = "auth-test"
            });
            return endpoint;
        });

    private Task<bool> EmailOffAsync(Guid userId) =>
        With(async sp =>
        {
            await sp.GetRequiredService<IProfileRepository>().SetEmailNotificationsAsync(userId, false);
            return true;
        });

    private Task<List<Notification>> QueueForAsync(Guid userId, params string[] kinds) =>
        With(sp => sp.GetRequiredService<WebDbContext>().Notifications.AsNoTracking()
            .Where(x => x.UserId == userId && kinds.Contains(x.Kind)).ToListAsync());

    private Task<Guid> AdminIdAsync() =>
        With(async sp => (await sp.GetRequiredService<IUserRepository>().GetByUserNameAsync(WebAppFactory.AdminUserName))!.Id);

    private static Task<HttpResponseMessage> AssignAsync(HttpClient admin, Guid shiftId, Guid userId, bool allowOverlap = false) =>
        allowOverlap
            ? admin.PostFormAsync($"/Shifts/Assign/{shiftId}", $"/Shifts/Assign/{shiftId}", ("userId", userId.ToString()), ("allowOverlap", "true"))
            : admin.PostFormAsync($"/Shifts/Assign/{shiftId}", $"/Shifts/Assign/{shiftId}", ("userId", userId.ToString()));

    private async Task<HttpResponseMessage> UnassignAsync(HttpClient admin, Guid shiftId, Guid userId)
    {
        var assignmentId = await With(sp => sp.GetRequiredService<WebDbContext>().Assignments
            .Where(a => a.ShiftId == shiftId && a.UserId == userId && a.IsActive).Select(a => a.Id).SingleAsync());
        return await admin.PostFormAsync($"/Shifts/Assign/{shiftId}", $"/Shifts/Unassign/{shiftId}", ("assignmentId", assignmentId.ToString()));
    }

    private static DateTime At(int hour, int days = 40) => DateTime.UtcNow.Date.AddDays(days).AddHours(hour);

    [Fact]
    public async Task Tildel_MedEmail_SenderMailMedVagten()
    {
        var user = await UserAsync("Bo Tildelt");
        var ev = await _factory.CreateEventAsync();
        var shift = await _factory.CreateShiftAsync(ev.Id, 3, At(10), "Kagebod");
        using var admin = await AdminAsync();

        Assert.Equal(HttpStatusCode.Redirect, (await AssignAsync(admin, shift.Id, user.Id)).StatusCode);

        var queued = Assert.Single(await QueueForAsync(user.Id, NotificationKinds.AssignedByAdmin));
        Assert.Equal(NotificationChannel.Email, queued.Channel);
        await SendDueAsync();

        var mail = Assert.Single(_factory.Mail.SentTo(user.UserName));
        Assert.Equal("Du er sat på en vagt: Kagebod", mail.Subject);
        Assert.StartsWith("Hej Bo Tildelt", mail.TextBody);
        Assert.Contains("Administratoren har sat dig på denne vagt:", mail.TextBody);
        Assert.Contains($"Kagebod – {ev.Name}", mail.TextBody);
        Assert.Contains(" kl. ", mail.TextBody);
        Assert.Contains($"{WebAppFactory.BaseUrl}/MyShifts/Details/{shift.Id}", mail.TextBody);
        Assert.Contains("Se vagten", mail.HtmlBody);
    }

    [Fact]
    public async Task Fjern_MedEmail_SenderMailOmAtManIkkeSkalMoedeOp()
    {
        var user = await UserAsync("Bo Fjernet");
        var ev = await _factory.CreateEventAsync();
        var shift = await _factory.CreateShiftAsync(ev.Id, 3, At(12), "Oprydning");
        using var admin = await AdminAsync();
        await AssignAsync(admin, shift.Id, user.Id);

        Assert.Equal(HttpStatusCode.Redirect, (await UnassignAsync(admin, shift.Id, user.Id)).StatusCode);
        await SendDueAsync();

        var mail = Assert.Single(_factory.Mail.SentTo(user.UserName), x => x.Subject.StartsWith("Du er fjernet"));
        Assert.Equal("Du er fjernet fra en vagt: Oprydning", mail.Subject);
        Assert.Contains("Administratoren har fjernet dig fra denne vagt:", mail.TextBody);
        Assert.Contains($"Oprydning – {ev.Name}", mail.TextBody);
        Assert.Contains("Du skal ikke møde op til vagten.", mail.TextBody);
        Assert.Contains($"{WebAppFactory.BaseUrl}/MyShifts?month=", mail.TextBody);
        Assert.Contains("Se mine vagter", mail.HtmlBody);
    }

    [Fact]
    public async Task PushOgEmail_BeggeKanaler_VedTildelingOgFjernelse()
    {
        var user = await UserAsync();
        var endpoint = await SubscribeAsync(user.Id);
        var ev = await _factory.CreateEventAsync();
        var shift = await _factory.CreateShiftAsync(ev.Id, 3, At(14), "Grill");
        using var admin = await AdminAsync();

        await AssignAsync(admin, shift.Id, user.Id);
        await UnassignAsync(admin, shift.Id, user.Id);

        var queued = await QueueForAsync(user.Id, NotificationKinds.AssignedByAdmin, NotificationKinds.RemovedByAdmin);
        Assert.Equal(4, queued.Count);
        Assert.Equal(2, queued.Count(x => x.Channel == NotificationChannel.Push));
        Assert.Equal(2, queued.Count(x => x.Channel == NotificationChannel.Email));
        Assert.All(queued, x => Assert.NotNull(x.AssignmentId));

        await SendDueAsync();
        var pushes = _factory.Push.DeliveredTo(endpoint);
        Assert.Equal(2, pushes.Count);
        var assigned = Assert.Single(pushes, x => x.Title == "Du er sat på en vagt");
        Assert.StartsWith($"Grill – {ev.Name}, ", assigned.Body);
        Assert.Equal($"/MyShifts/Details/{shift.Id}", assigned.Url);
        var removed = Assert.Single(pushes, x => x.Title == "Du er fjernet fra en vagt");
        Assert.EndsWith("Du skal ikke møde op.", removed.Body);
        Assert.StartsWith("/MyShifts?month=", removed.Url);
        Assert.Equal(2, _factory.Mail.SentTo(user.UserName).Count);
    }

    [Fact]
    public async Task EmailFra_KunPush()
    {
        var user = await UserAsync();
        await EmailOffAsync(user.Id);
        var endpoint = await SubscribeAsync(user.Id);
        var ev = await _factory.CreateEventAsync();
        var shift = await _factory.CreateShiftAsync(ev.Id, 3, At(16));
        using var admin = await AdminAsync();

        await AssignAsync(admin, shift.Id, user.Id);
        await SendDueAsync();

        var queued = Assert.Single(await QueueForAsync(user.Id, NotificationKinds.AssignedByAdmin));
        Assert.Equal(NotificationChannel.Push, queued.Channel);
        Assert.Single(_factory.Push.DeliveredTo(endpoint));
        Assert.Empty(_factory.Mail.SentTo(user.UserName));
    }

    [Fact]
    public async Task HverkenPushEllerEmail_IngenBesked()
    {
        var user = await UserAsync();
        await EmailOffAsync(user.Id);
        var ev = await _factory.CreateEventAsync();
        var shift = await _factory.CreateShiftAsync(ev.Id, 3, At(18));
        using var admin = await AdminAsync();

        await AssignAsync(admin, shift.Id, user.Id);
        await UnassignAsync(admin, shift.Id, user.Id);

        Assert.Empty(await QueueForAsync(user.Id, NotificationKinds.AssignedByAdmin, NotificationKinds.RemovedByAdmin));
    }

    [Fact]
    public async Task TildelAlligevel_GiverOgsaaBesked()
    {
        var user = await UserAsync();
        var ev = await _factory.CreateEventAsync();
        var first = await _factory.CreateShiftAsync(ev.Id, 3, At(9, days: 41), "Opstilling");
        var second = await _factory.CreateShiftAsync(ev.Id, 3, At(9, days: 41), "Kiosk");
        using var admin = await AdminAsync();
        await AssignAsync(admin, first.Id, user.Id);

        // Første forsøg giver kun advarslen og ingen besked.
        await AssignAsync(admin, second.Id, user.Id);
        Assert.Single(await QueueForAsync(user.Id, NotificationKinds.AssignedByAdmin));

        Assert.Equal(HttpStatusCode.Redirect, (await AssignAsync(admin, second.Id, user.Id, allowOverlap: true)).StatusCode);
        await SendDueAsync();

        Assert.Equal(2, (await QueueForAsync(user.Id, NotificationKinds.AssignedByAdmin)).Count);
        Assert.Contains(_factory.Mail.SentTo(user.UserName), x => x.Subject == "Du er sat på en vagt: Kiosk");
    }

    [Fact]
    public async Task Kladde_KunDenTildelteFaarBesked()
    {
        var user = await UserAsync();
        var other = await UserAsync("Anden Forælder");
        var otherEndpoint = await SubscribeAsync(other.Id);
        var ev = await _factory.CreateEventAsync();
        var draft = await _factory.CreateShiftAsync(ev.Id, 3, At(11, days: 42), "Hemmelig opstilling");
        using var admin = await AdminAsync();

        await AssignAsync(admin, draft.Id, user.Id);
        await SendDueAsync();

        Assert.Contains("Hemmelig opstilling", Assert.Single(_factory.Mail.SentTo(user.UserName)).Subject);
        Assert.Empty(_factory.Mail.SentTo(other.UserName));
        Assert.Empty(_factory.Push.DeliveredTo(otherEndpoint));
        Assert.Empty(await With(sp => sp.GetRequiredService<WebDbContext>().Notifications.AsNoTracking()
            .Where(x => x.UserId == other.Id).ToListAsync()));
    }

    [Fact]
    public async Task AdministratorenSelv_IngenBesked()
    {
        var adminId = await AdminIdAsync();
        var endpoint = await SubscribeAsync(adminId);
        var ev = await _factory.CreateEventAsync();
        var shift = await _factory.CreateShiftAsync(ev.Id, 3, At(13, days: 43));
        using var admin = await AdminAsync();

        Assert.Equal(HttpStatusCode.Redirect, (await AssignAsync(admin, shift.Id, adminId)).StatusCode);
        await UnassignAsync(admin, shift.Id, adminId);
        await SendDueAsync();

        Assert.Empty(await QueueForAsync(adminId, NotificationKinds.AssignedByAdmin, NotificationKinds.RemovedByAdmin));
        Assert.Empty(_factory.Push.DeliveredTo(endpoint));
    }

    [Fact]
    public async Task VagtDerErSlut_IngenBesked()
    {
        var user = await UserAsync();
        await SubscribeAsync(user.Id);
        var ev = await _factory.CreateEventAsync();
        var past = await _factory.CreateShiftAsync(ev.Id, 3, DateTime.UtcNow.AddHours(-5), "Gammel vagt");
        using var admin = await AdminAsync();

        Assert.Equal(HttpStatusCode.Redirect, (await AssignAsync(admin, past.Id, user.Id)).StatusCode);
        await UnassignAsync(admin, past.Id, user.Id);

        Assert.Empty(await QueueForAsync(user.Id, NotificationKinds.AssignedByAdmin, NotificationKinds.RemovedByAdmin));
    }

    [Fact]
    public async Task MislykketTildeling_IngenBesked()
    {
        var first = await UserAsync();
        var user = await UserAsync();
        var ev = await _factory.CreateEventAsync();
        var shift = await _factory.CreateShiftAsync(ev.Id, 1, At(15, days: 44));
        using var admin = await AdminAsync();
        await AssignAsync(admin, shift.Id, first.Id);

        await AssignAsync(admin, shift.Id, user.Id);

        Assert.Empty(await QueueForAsync(user.Id, NotificationKinds.AssignedByAdmin));
    }

    [Fact]
    public async Task DeaktiveretBruger_FaarIngenBeskedVedFjernelse()
    {
        var user = await UserAsync();
        var ev = await _factory.CreateEventAsync();
        var shift = await _factory.CreateShiftAsync(ev.Id, 3, At(17, days: 45));
        using var admin = await AdminAsync();
        await AssignAsync(admin, shift.Id, user.Id);
        await With(async sp =>
        {
            await sp.GetRequiredService<IUserRepository>().UpdateAsync(user.Id, new UpdateUserDto
            {
                DisplayName = user.DisplayName,
                IsAdmin = false,
                IsActive = false
            });
            return true;
        });

        await UnassignAsync(admin, shift.Id, user.Id);

        Assert.Empty(await QueueForAsync(user.Id, NotificationKinds.RemovedByAdmin));
    }

    [Fact]
    public async Task EgenTilmelding_MedPush_FaarBekraeftelseSomPushOgMail()
    {
        var user = await UserAsync();
        await _factory.CompleteProfileAsync(user.Id);
        var endpoint = await SubscribeAsync(user.Id);
        var ev = await _factory.CreateEventAsync();
        var first = await _factory.CreateShiftAsync(ev.Id, 3, At(10, days: 46), "Kagebod");
        var second = await _factory.CreateShiftAsync(ev.Id, 3, At(13, days: 46), "Kaffe");
        await _factory.OpenShiftsAsync(first.Id, second.Id);
        using var browser = _factory.CreateBrowser();
        await browser.LoginAsync(user.UserName, WebAppFactory.UserPassword);

        var response = await browser.PostFormAsync("/Signup", "/Signup/Enroll", ("ShiftIds", first.Id.ToString()), ("ShiftIds", second.Id.ToString()));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await SendDueAsync();

        var push = Assert.Single(_factory.Push.DeliveredTo(endpoint));
        Assert.Equal("Du er tilmeldt 2 vagter", push.Title);
        Assert.Equal("Kagebod og Kaffe. Se dem under Mine vagter.", push.Body);
        Assert.Equal("/MyShifts", push.Url);
        Assert.Equal("Bekræftelse: du er tilmeldt 2 vagter", Assert.Single(_factory.Mail.SentTo(user.UserName)).Subject);
    }

    [Fact]
    public async Task EgenTilmelding_EmailFraOgIngenPush_IngenBekraeftelse()
    {
        var user = await UserAsync();
        await _factory.CompleteProfileAsync(user.Id);
        await EmailOffAsync(user.Id);
        var ev = await _factory.CreateEventAsync();
        var shift = await _factory.CreateShiftAsync(ev.Id, 3, At(10, days: 47));
        await _factory.OpenShiftsAsync(shift.Id);
        using var browser = _factory.CreateBrowser();
        await browser.LoginAsync(user.UserName, WebAppFactory.UserPassword);

        await browser.PostFormAsync("/Signup", "/Signup/Enroll", ("ShiftIds", shift.Id.ToString()));

        Assert.Empty(await QueueForAsync(user.Id, NotificationKinds.EnrollmentConfirmation));
    }
}
