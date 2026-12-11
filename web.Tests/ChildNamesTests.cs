using System.Net;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using web.Data;
using web.Data.Models;
using web.Managers.Registration.Dtos;
using web.Managers.Registration.Interfaces;
using web.Repositories.Assignments.Interfaces;
using web.Repositories.Events.Dtos;
using web.Repositories.Events.Interfaces;
using web.Repositories.Groups.Dtos;
using web.Repositories.Groups.Interfaces;
using web.Repositories.Profiles.Dtos;
using web.Repositories.Profiles.Interfaces;
using web.Repositories.Users.Dtos;
using web.Tests.Infrastructure;

namespace web.Tests;

/// <summary>
/// Barnets navn ved hver gruppe (step 27): migrationen, forælderens formularer, administratorens sider, profilens
/// "udfyldt" og deltagerlistens kolonne Børn (gruppe).
/// </summary>
public class ChildNamesTests : IClassFixture<WebAppFactory>
{
    private readonly WebAppFactory _factory;

    public ChildNamesTests(WebAppFactory factory) => _factory = factory;

    // ---- Hjælpere -------------------------------------------------------------------------------------------------

    private Task<GroupDto> NewGroupAsync(string prefix = "Barn") =>
        _factory.GetOrCreateGroupAsync($"{prefix} {Guid.NewGuid():N}"[..14]);

    private async Task<(HttpClient Client, UserDto User)> ParentAsync()
    {
        var user = await _factory.CreateUserAsync($"barn-{Guid.NewGuid():N}@test.local");
        var client = _factory.CreateBrowser();
        await client.LoginAsync(user.UserName, WebAppFactory.UserPassword);
        return (client, user);
    }

    private async Task<HttpClient> AdminAsync()
    {
        var admin = _factory.CreateBrowser();
        await admin.LoginAsync(WebAppFactory.AdminUserName, WebAppFactory.AdminPassword);
        return admin;
    }

    private Task<List<UserGroupDto>> MembershipsAsync(Guid userId) =>
        _factory.WithServiceAsync<IGroupRepository, List<UserGroupDto>>(r => r.GetMembershipsForUserAsync(userId));

    private Task<ProfileDto?> ProfileAsync(Guid userId) =>
        _factory.WithServiceAsync<IProfileRepository, ProfileDto?>(r => r.GetByUserIdAsync(userId));

    /// <summary>Profilfelterne og de angivne grupper med barnets navn.</summary>
    private static List<KeyValuePair<string, string>> ProfileWith(params (Guid GroupId, string ChildName)[] groups)
    {
        var fields = ProfileTests.ProfileFieldsOnly();
        fields.AddRange(groups.SelectMany(x => ProfileTests.Group(x.GroupId, x.ChildName)));
        return fields;
    }

    // ---- Migrationen ----------------------------------------------------------------------------------------------

    [Fact]
    public async Task Migration_KopiererBarnetsNavnTilAlleBrugerensGrupper()
    {
        var path = Path.Combine(Path.GetTempPath(), $"migration-{Guid.NewGuid():N}.db");
        var options = new DbContextOptionsBuilder<WebDbContext>().UseSqlite($"Data Source={path}").Options;
        try
        {
            await using (var db = new WebDbContext(options))
            {
                // Databasen, som den så ud før step 27 (Profiles.ChildName, GroupMembers uden barn).
                await db.GetService<IMigrator>().MigrateAsync("20261211062252_AddSettings");

                db.Users.AddRange(
                    new User { UserName = "tvilling@test.local", DisplayName = "Tvillingeforælder", PasswordHash = "x" },
                    new User { UserName = "uden-profil@test.local", DisplayName = "Uden Profil", PasswordHash = "x" });
                db.Groups.AddRange(new Group { Name = "6A" }, new Group { Name = "6B" });
                await db.SaveChangesAsync();

                await db.Database.ExecuteSqlRawAsync("""
                    INSERT INTO "Profiles" ("Id", "UserId", "FullName", "Address", "Phone", "ShirtSize", "DrinkTickets", "TivoliSheets",
                                            "ChildName", "EmailNotifications", "CreatedAt", "UpdatedAt")
                    SELECT 'AAAAAAAA-0000-0000-0000-000000000001', "Id", 'Tvillingeforælder', 'Vej 1', '12345678', 'M', 1, 1,
                           'Anna og Peter', 1, '2026-01-01 00:00:00', '2026-01-01 00:00:00'
                    FROM "Users" WHERE "UserName" = 'tvilling@test.local';
                    """);
                await db.Database.ExecuteSqlRawAsync("""
                    INSERT INTO "GroupMembers" ("Id", "GroupId", "UserId", "CreatedAt", "UpdatedAt")
                    SELECT 'BBBBBBBB-0000-0000-0000-00000000000' || (CASE WHEN g."Name" = '6A' THEN '1' ELSE '2' END) ||
                           (CASE WHEN u."UserName" = 'tvilling@test.local' THEN '1' ELSE '2' END),
                           g."Id", u."Id", '2026-01-01 00:00:00', '2026-01-01 00:00:00'
                    FROM "Groups" AS g, "Users" AS u;
                    """);

                // Step 27.
                await db.Database.MigrateAsync();
            }

            await using (var db = new WebDbContext(options))
            {
                var rows = await db.GroupMembers.AsNoTracking()
                    .Join(db.Users, m => m.UserId, u => u.Id, (m, u) => new { u.UserName, m.GroupId, m.ChildName })
                    .Join(db.Groups, x => x.GroupId, g => g.Id, (x, g) => new { x.UserName, Group = g.Name, x.ChildName })
                    .ToListAsync();

                // Barnet fra profilen står ved begge grupper; brugeren uden profil har intet barn.
                Assert.Equal(
                    ["tvilling@test.local 6A Anna og Peter", "tvilling@test.local 6B Anna og Peter", "uden-profil@test.local 6A ", "uden-profil@test.local 6B "],
                    rows.Select(x => $"{x.UserName} {x.Group} {x.ChildName}").Order().ToList());

                // Profilen er stadig komplet (alle felter og et barn ved hver gruppe) og har ikke længere kolonnen.
                var profile = await db.Profiles.AsNoTracking().SingleAsync();
                Assert.Equal("Tvillingeforælder", profile.FullName);
                Assert.True(await db.Profiles.AnyAsync(web.Repositories.Profiles.Mappers.ProfileMapper.IsCompleteExpression(db.GroupMembers)));
                var columns = await db.Database.SqlQueryRaw<string>("SELECT \"name\" AS \"Value\" FROM pragma_table_info('Profiles')").ToListAsync();
                Assert.DoesNotContain("ChildName", columns);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (var file in new[] { path, path + "-wal", path + "-shm" })
            {
                File.Delete(file);
            }
        }
    }

    // ---- Forælderens formularer -----------------------------------------------------------------------------------

    [Fact]
    public async Task MinProfil_HverGruppeHarFeltetBarnetsNavn_OgGamleFeltErVaek()
    {
        var group = await NewGroupAsync();
        var (client, _) = await ParentAsync();

        var html = await client.GetHtmlAsync("/Profile");

        Assert.Contains("Grupper og børn", html);
        Assert.Contains($"name=\"ChildNames[{group.Id}]\"", html);
        Assert.Contains($"Barnets navn i {group.Name}", html);
        Assert.DoesNotContain("name=\"ChildName\"", html);
        Assert.Contains("data-group-children", html);
    }

    [Fact]
    public async Task MinProfil_BarnetsNavnErPaakraevetVedHverValgtGruppe()
    {
        var a = await NewGroupAsync("Krav");
        var b = await NewGroupAsync("Krav");
        var (client, user) = await ParentAsync();

        var response = await client.PostFormAsync("/Profile", "/Profile", ProfileWith((a.Id, "Anna Hansen"), (b.Id, "  ")));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains($"Skriv barnets navn i {b.Name}.", html);
        Assert.DoesNotContain($"Skriv barnets navn i {a.Name}.", html);
        Assert.Matches($"name=\"ChildNames\\[{b.Id}\\]\"[^>]*class=\"input-validation-error\"", html);
        // Det, der allerede er skrevet, står der stadig.
        Assert.Contains($"name=\"ChildNames[{a.Id}]\" value=\"Anna Hansen\"", html);
        Assert.Null(await ProfileAsync(user.Id));
        Assert.Empty(await MembershipsAsync(user.Id));
    }

    [Fact]
    public async Task MinProfil_ForLangtNavn_Afvises()
    {
        var group = await NewGroupAsync();
        var (client, user) = await ParentAsync();

        var response = await client.PostFormAsync("/Profile", "/Profile", ProfileWith((group.Id, new string('x', 201))));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains($"Barnets navn i {group.Name} må højst være 200 tegn.", await response.Content.ReadAsStringAsync());
        Assert.Null(await ProfileAsync(user.Id));
    }

    [Fact]
    public async Task MinProfil_ToBoernIToGrupper_GemmesOgVisesIgen()
    {
        var a = await NewGroupAsync("Tvilling");
        var b = await NewGroupAsync("Tvilling");
        var other = await NewGroupAsync("Tvilling");
        var (client, user) = await ParentAsync();

        // Et navn ved en gruppe uden kryds ignoreres (fx skrevet og fortrudt, eller uden JavaScript).
        var fields = ProfileWith((a.Id, " Anna Hansen "), (b.Id, "Peter Hansen"));
        fields.Add(new($"ChildNames[{other.Id}]", "Ikke valgt"));
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostFormAsync("/Profile", "/Profile", fields)).StatusCode);

        var memberships = await MembershipsAsync(user.Id);
        Assert.Equal(
            new[] { $"Anna Hansen ({a.Name})", $"Peter Hansen ({b.Name})" }.Order(),
            memberships.Select(x => $"{x.ChildName} ({x.GroupName})").Order());
        Assert.True((await ProfileAsync(user.Id))!.IsComplete);

        var html = await client.GetHtmlAsync("/Profile");
        Assert.Contains($"name=\"ChildNames[{a.Id}]\" value=\"Anna Hansen\"", html);
        Assert.Contains($"name=\"ChildNames[{b.Id}]\" value=\"Peter Hansen\"", html);
        Assert.DoesNotContain("Ikke valgt", html);

        // Et nyt navn på en eksisterende gruppe gemmes også.
        Assert.Equal(HttpStatusCode.Redirect,
            (await client.PostFormAsync("/Profile", "/Profile", ProfileWith((a.Id, "Anna B. Hansen")))).StatusCode);
        Assert.Equal($"Anna B. Hansen ({a.Name})", (await MembershipsAsync(user.Id)).Select(x => $"{x.ChildName} ({x.GroupName})").Single());
    }

    [Fact]
    public async Task OpretBruger_BarnetsNavnErPaakraevet_OgGemmesVedGruppen()
    {
        await _factory.WithServiceAsync<IRegistrationManager, RegistrationStatusDto>(m => m.SetOpenAsync(true));
        var group = await NewGroupAsync("Reg");
        var email = $"barn-reg-{Guid.NewGuid():N}@test.local";
        using var browser = _factory.CreateBrowser();

        var form = await browser.GetHtmlAsync("/Account/Register");
        Assert.Contains($"name=\"ChildNames[{group.Id}]\"", form);

        List<KeyValuePair<string, string>> fields = [new("Email", email), new("Password", "Hemmelig-1"), new("ConfirmPassword", "Hemmelig-1")];
        fields.AddRange(ProfileWith((group.Id, "")));
        var missing = await browser.PostFormAsync("/Account/Register", "/Account/Register", fields);
        Assert.Equal(HttpStatusCode.OK, missing.StatusCode);
        Assert.Contains($"Skriv barnets navn i {group.Name}.", await missing.Content.ReadAsStringAsync());

        fields = [new("Email", email), new("Password", "Hemmelig-1"), new("ConfirmPassword", "Hemmelig-1"), .. ProfileWith((group.Id, "Sofie Hansen"))];
        Assert.Equal(HttpStatusCode.Redirect, (await browser.PostFormAsync("/Account/Register", "/Account/Register", fields)).StatusCode);

        var user = (await _factory.WithServiceAsync<web.Repositories.Users.Interfaces.IUserRepository, UserDto?>(r => r.GetByUserNameAsync(email)))!;
        Assert.Equal("Sofie Hansen", (await MembershipsAsync(user.Id)).Single().ChildName);
        Assert.True((await ProfileAsync(user.Id))!.IsComplete);
    }

    // ---- Udfyldt profil og administratorens tilføjelse -------------------------------------------------------------

    [Fact]
    public async Task AdminTilfoejerTilGruppe_ProfilenErIkkeUdfyldt_IndtilForaelderenSkriverBarnet()
    {
        var (client, user) = await ParentAsync();
        await _factory.CompleteProfileAsync(user.Id);
        var ev = await _factory.CreateEventAsync();
        var shift = await _factory.CreateShiftAsync(ev.Id, 5);
        await _factory.OpenShiftsAsync(shift.Id);
        var group = await NewGroupAsync("Tilføjet");

        using var admin = await AdminAsync();
        var added = await admin.PostFormAsync($"/Groups/Members/{group.Id}", $"/Groups/AddMembers/{group.Id}", ("UserIds", user.Id.ToString()));
        Assert.Equal(HttpStatusCode.Redirect, added.StatusCode);

        // Medlemslisten viser, at barnet mangler, og profilen er ikke længere udfyldt.
        Assert.Contains("Barnets navn mangler", await admin.GetHtmlAsync($"/Groups/Members/{group.Id}"));
        Assert.False((await ProfileAsync(user.Id))!.IsComplete);
        Assert.Contains($"{group.Name} (barnets navn mangler)", await admin.GetHtmlAsync($"/Users/Profile/{user.Id}"));

        // Min profil fortæller, hvilken gruppe der mangler et barn, og tilmelding afvises.
        var profileHtml = await client.GetHtmlAsync("/Profile");
        Assert.Contains($"Skriv barnets navn ved {group.Name}.", profileHtml);
        await client.PostFormAsync("/Signup", "/Signup/Enroll", ("ShiftIds", shift.Id.ToString()));
        Assert.Empty(await _factory.WithServiceAsync<IAssignmentRepository, List<web.Repositories.Assignments.Dtos.MyShiftDto>>(
            r => r.GetActiveForUserAsync(user.Id)));

        // Forælderen skriver barnet ved begge grupper: profilen er udfyldt, og tilmeldingen lykkes.
        var testGroupId = await _factory.TestGroupIdAsync();
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostFormAsync("/Profile", "/Profile",
            ProfileWith((testGroupId, "Test Barn"), (group.Id, "Nyt Barn")))).StatusCode);
        Assert.True((await ProfileAsync(user.Id))!.IsComplete);
        Assert.Contains("Barn: Nyt Barn", await admin.GetHtmlAsync($"/Groups/Members/{group.Id}"));
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostFormAsync("/Signup", "/Signup/Enroll", ("ShiftIds", shift.Id.ToString()))).StatusCode);
        Assert.Single(await _factory.WithServiceAsync<IAssignmentRepository, List<web.Repositories.Assignments.Dtos.MyShiftDto>>(
            r => r.GetActiveForUserAsync(user.Id)));
    }

    [Fact]
    public async Task AdminOpretBruger_MedBoern_OgBarnetErValgfrit()
    {
        var a = await NewGroupAsync("Admin");
        var b = await NewGroupAsync("Admin");
        var email = $"barn-admin-{Guid.NewGuid():N}@test.local";
        using var admin = await AdminAsync();

        var form = await admin.GetHtmlAsync("/Users/Create");
        Assert.Contains($"name=\"ChildNames[{a.Id}]\"", form);

        var response = await admin.PostFormAsync("/Users/Create", "/Users/Create",
            ("UserName", email), ("DisplayName", "Admin Oprettet"), ("Password", "Hemmelig-1"),
            ("GroupIds", a.Id.ToString()), ($"ChildNames[{a.Id}]", "Emil Jensen"),
            ("GroupIds", b.Id.ToString()), ($"ChildNames[{b.Id}]", ""));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var user = (await _factory.WithServiceAsync<web.Repositories.Users.Interfaces.IUserRepository, UserDto?>(r => r.GetByUserNameAsync(email)))!;
        var children = (await MembershipsAsync(user.Id)).ToDictionary(x => x.GroupId, x => x.ChildName);
        Assert.Equal("Emil Jensen", children[a.Id]);
        Assert.Equal("", children[b.Id]);
    }

    // ---- Deltagerlisten -------------------------------------------------------------------------------------------

    /// <summary>Cellen Børn (gruppe) for forælderen i begivenhedens deltagerliste.</summary>
    private async Task<string> ChildrenCellAsync(HttpClient admin, Guid eventId, string email)
    {
        var bytes = await (await admin.GetAsync($"/Events/Participants/{eventId}")).Content.ReadAsByteArrayAsync();
        var lines = Encoding.UTF8.GetString(bytes[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        var header = lines[0].Split(';');
        var column = Array.IndexOf(header, "Børn (gruppe)");
        Assert.True(column >= 0);
        Assert.DoesNotContain("Barnets navn", header);
        Assert.DoesNotContain("Grupper", header);
        return lines.Single(x => x.Contains(email)).Split(';')[column];
    }

    private async Task<Guid> EventAsync(EventAudience audience, IEnumerable<Guid>? groupIds = null, IEnumerable<Guid>? userIds = null)
    {
        var day = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(20));
        var ev = await _factory.WithServiceAsync<IEventRepository, EventDto>(r => r.CreateAsync(new CreateEventDto
        {
            Name = "Deltagere",
            Location = "Skolen",
            StartDate = day,
            EndDate = day,
            Audience = audience,
            GroupIds = groupIds?.ToList() ?? [],
            UserIds = userIds?.ToList() ?? []
        }));
        return ev.Id;
    }

    private int _shiftNo;

    private async Task AssignAsync(Guid eventId, Guid userId)
    {
        // Hver vagt på sin egen dag, så forælderen kan være på dem alle (ingen overlap, step 28).
        var shift = await _factory.CreateShiftAsync(eventId, 5, DateTime.UtcNow.Date.AddDays(30 + ++_shiftNo).AddHours(15));
        var result = await _factory.WithServiceAsync<web.Managers.Assignments.Interfaces.IAssignmentManager, web.Managers.Assignments.Dtos.AssignUserResult>(
            m => m.AssignAsync(shift.Id, userId, userId));
        Assert.Equal(web.Managers.Assignments.Dtos.AssignUserResult.Success, result);
    }

    [Fact]
    public async Task Deltagerliste_BoernMedGruppe_EfterBegivenhedensMaalgruppe()
    {
        var a = await NewGroupAsync("6A");
        var b = await NewGroupAsync("6B");
        var (_, parent) = await ParentAsync();
        await _factory.WithServiceAsync<IGroupRepository, int>(r =>
            r.SetUserGroupsAsync(parent.Id, TestData.Groups((a.Id, "Anna Hansen"), (b.Id, "Peter Hansen"))));
        var (_, single) = await ParentAsync();
        await _factory.WithServiceAsync<IGroupRepository, int>(r => r.SetUserGroupsAsync(single.Id, TestData.Groups((b.Id, ""))));
        using var admin = await AdminAsync();

        // Til alle: alle forælderens børn; mangler barnets navn, står det.
        var everyone = await EventAsync(EventAudience.Everyone);
        await AssignAsync(everyone, parent.Id);
        await AssignAsync(everyone, single.Id);
        Assert.Equal($"Anna Hansen ({a.Name}), Peter Hansen ({b.Name})", await ChildrenCellAsync(admin, everyone, parent.UserName));
        Assert.Equal($"{b.Name} (barnets navn mangler)", await ChildrenCellAsync(admin, everyone, single.UserName));

        // Kun til 6A: kun barnet i 6A.
        var onlyA = await EventAsync(EventAudience.Selected, groupIds: [a.Id]);
        await AssignAsync(onlyA, parent.Id);
        Assert.Equal($"Anna Hansen ({a.Name})", await ChildrenCellAsync(admin, onlyA, parent.UserName));

        // Valgt enkeltvis uden en af grupperne: alle forælderens børn.
        var other = await NewGroupAsync("9C");
        var individually = await EventAsync(EventAudience.Selected, groupIds: [other.Id], userIds: [parent.Id]);
        await AssignAsync(individually, parent.Id);
        Assert.Equal($"Anna Hansen ({a.Name}), Peter Hansen ({b.Name})", await ChildrenCellAsync(admin, individually, parent.UserName));
    }
}
