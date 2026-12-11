using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using web.Data;
using web.Data.Models;
using web.Repositories.Profiles.Dtos;
using web.Repositories.Profiles.Interfaces;
using web.Tests.Infrastructure;

namespace web.Tests;

public class ProfileTests : IClassFixture<WebAppFactory>
{
    private readonly WebAppFactory _factory;

    public ProfileTests(WebAppFactory factory) => _factory = factory;

    /// <summary>
    /// En gyldig profil som formularfelter. Grupperne erstatter klassen (step 24): mindst én skal med, og barnets navn står
    /// ved gruppen (step 27).
    /// </summary>
    public static List<KeyValuePair<string, string>> ValidProfile(Guid groupId, string shirtSize = "M") =>
    [
        new("FullName", "Mette Hansen"),
        new("Address", "Skolevænget 12, 2. th."),
        new("Phone", "+45 27 34 56 78"),
        new("ShirtSize", shirtSize),
        .. Group(groupId, "Frederik Hansen")
    ];

    /// <summary>Afkrydsning af en gruppe og barnets navn ved den (felterne GroupIds og ChildNames[&lt;id&gt;]).</summary>
    public static List<KeyValuePair<string, string>> Group(Guid groupId, string childName) =>
    [
        new("GroupIds", groupId.ToString()),
        new($"ChildNames[{groupId}]", childName)
    ];

    /// <summary>Profilfelterne uden grupper og børn.</summary>
    public static List<KeyValuePair<string, string>> ProfileFieldsOnly() =>
        ValidProfile(Guid.Empty).Where(x => x.Key != "GroupIds" && !x.Key.StartsWith("ChildNames[", StringComparison.Ordinal)).ToList();

    private async Task<(HttpClient Client, Guid UserId)> NewUserAsync()
    {
        var user = await _factory.CreateUserAsync($"profil-{Guid.NewGuid():N}@test.local");
        var client = _factory.CreateBrowser();
        await client.LoginAsync(user.UserName, WebAppFactory.UserPassword);
        return (client, user.Id);
    }

    [Fact]
    public async Task NyBruger_SerBeskedOmAtUdfyldeProfilen()
    {
        var (client, _) = await NewUserAsync();
        Assert.Contains("Udfyld din profil.", await client.GetHtmlAsync("/"));
        Assert.Contains("Udfyld alle felter med *.", await client.GetHtmlAsync("/Profile"));
    }

    [Fact]
    public async Task GyldigProfil_GemmesOgErKomplet()
    {
        var (client, userId) = await NewUserAsync();
        var response = await client.PostFormAsync("/Profile", "/Profile", ValidProfile(await _factory.TestGroupIdAsync()));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var profile = await _factory.WithServiceAsync<IProfileRepository, ProfileDto?>(r => r.GetByUserIdAsync(userId));
        Assert.NotNull(profile);
        Assert.True(profile.IsComplete);
        Assert.Equal("Skolevænget 12, 2. th.", profile.Address);
        Assert.DoesNotContain("Udfyld din profil.", await client.GetHtmlAsync("/"));
    }

    // Trøjestørrelser S–5XL og ingen billetter (step 33)

    [Theory]
    [InlineData("S")]
    [InlineData("M")]
    [InlineData("L")]
    [InlineData("XL")]
    [InlineData("2XL")]
    [InlineData("3XL")]
    [InlineData("4XL")]
    [InlineData("5XL")]
    public async Task Troejestoerrelse_STil5XL_Accepteres(string size)
    {
        var (client, userId) = await NewUserAsync();
        var response = await client.PostFormAsync("/Profile", "/Profile", ValidProfile(await _factory.TestGroupIdAsync(), shirtSize: size));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var profile = await _factory.WithServiceAsync<IProfileRepository, ProfileDto?>(r => r.GetByUserIdAsync(userId));
        Assert.Equal(size, profile!.ShirtSize);
        Assert.True(profile.IsComplete);
    }

    [Theory]
    [InlineData("XS")]
    [InlineData("XXL")]
    [InlineData("6XL")]
    [InlineData("XXXXL")]
    public async Task UkendtTroejestoerrelse_Afvises(string size)
    {
        var (client, userId) = await NewUserAsync();
        var response = await client.PostFormAsync("/Profile", "/Profile", ValidProfile(await _factory.TestGroupIdAsync(), shirtSize: size));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Vælg en trøjestørrelse fra listen.", await response.Content.ReadAsStringAsync());
        Assert.Null(await _factory.WithServiceAsync<IProfileRepository, ProfileDto?>(r => r.GetByUserIdAsync(userId)));
    }

    [Fact]
    public async Task MinProfil_ViserStoerrelserneSTil5XL_IRaekkefoelge_OgIngenBilletter()
    {
        var (client, _) = await NewUserAsync();
        var html = await client.GetHtmlAsync("/Profile");

        var sizes = Regex.Matches(html, "<option value=\"([^\"]+)\">\\1</option>").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(["S", "M", "L", "XL", "2XL", "3XL", "4XL", "5XL"], sizes);
        Assert.DoesNotContain("Væskebilletter", html);
        Assert.DoesNotContain("Tivolibilletter", html);
        Assert.DoesNotContain("DrinkTickets", html);
        Assert.DoesNotContain("TivoliSheets", html);
    }

    [Fact]
    public async Task BilletterFindesIkkeMere_HverkenHosAdministratorenEllerIUdtraekket()
    {
        var (client, userId) = await NewUserAsync();
        await client.PostFormAsync("/Profile", "/Profile", ValidProfile(await _factory.TestGroupIdAsync(), shirtSize: "4XL"));

        var json = await client.GetStringAsync("/Profile/Export");
        Assert.Contains("\"Troejestoerrelse\": \"4XL\"", json);
        Assert.DoesNotContain("Vaeskebilletter", json);
        Assert.DoesNotContain("Tivoliark", json);
        Assert.DoesNotContain("billetter", await client.GetHtmlAsync("/Home/Privacy"));

        using var admin = _factory.CreateBrowser();
        await admin.LoginAsync(WebAppFactory.AdminUserName, WebAppFactory.AdminPassword);
        var html = await admin.GetHtmlAsync($"/Users/Profile/{userId}");
        Assert.Contains("<dt>Trøjestørrelse</dt><dd>4XL</dd>", html);
        Assert.DoesNotContain("billetter", html);
    }

    [Fact]
    public async Task Migration_FjernerBilletterne_OgRetterXsOgXxl()
    {
        var path = Path.Combine(Path.GetTempPath(), $"migration-{Guid.NewGuid():N}.db");
        var options = new DbContextOptionsBuilder<WebDbContext>().UseSqlite($"Data Source={path}").Options;
        try
        {
            await using (var db = new WebDbContext(options))
            {
                // Databasen, som den så ud før step 33 (billetter og størrelserne XS–3XL).
                await db.GetService<IMigrator>().MigrateAsync("20261211131942_IncreaseNotificationTextLengths");

                string[] sizes = ["XS", "S", "M", "L", "XL", "XXL", "3XL"];
                foreach (var size in sizes)
                {
                    db.Users.Add(new User { UserName = $"{size}@test.local", DisplayName = size, PasswordHash = "x" });
                }
                await db.SaveChangesAsync();

                await db.Database.ExecuteSqlRawAsync("""
                    INSERT INTO "Profiles" ("Id", "UserId", "FullName", "Address", "Phone", "ShirtSize", "DrinkTickets", "TivoliSheets",
                                            "EmailNotifications", "CreatedAt", "UpdatedAt")
                    SELECT lower(hex(randomblob(16))), "Id", "DisplayName", 'Vej 1', '12345678', "DisplayName", 4, 2,
                           1, '2026-01-01 00:00:00', '2026-01-01 00:00:00'
                    FROM "Users";
                    """);

                // Step 33.
                await db.Database.MigrateAsync();
            }

            await using (var db = new WebDbContext(options))
            {
                var rows = await db.Profiles.AsNoTracking().OrderBy(x => x.FullName).Select(x => $"{x.FullName}→{x.ShirtSize}").ToListAsync();
                Assert.Equal(["3XL→3XL", "L→L", "M→M", "S→S", "XL→XL", "XS→S", "XXL→2XL"], rows);
                Assert.All(await db.Profiles.AsNoTracking().Select(x => x.ShirtSize).ToListAsync(), size => Assert.True(ShirtSizes.IsValid(size)));

                var columns = await db.Database.SqlQueryRaw<string>("SELECT \"name\" AS \"Value\" FROM pragma_table_info('Profiles')").ToListAsync();
                Assert.DoesNotContain("DrinkTickets", columns);
                Assert.DoesNotContain("TivoliSheets", columns);
                Assert.Contains("ShirtSize", columns);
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

    [Fact]
    public async Task IDOR_EtUserIdIFormularen_GemmerAldrigPaaEnAndenBruger()
    {
        var victim = await _factory.CreateUserAsync($"offer-{Guid.NewGuid():N}@test.local");
        var (attacker, attackerId) = await NewUserAsync();

        var fields = ValidProfile(await _factory.TestGroupIdAsync());
        fields.Add(new("UserId", victim.Id.ToString()));
        await attacker.PostFormAsync("/Profile", "/Profile", fields);

        Assert.Null(await _factory.WithServiceAsync<IProfileRepository, ProfileDto?>(r => r.GetByUserIdAsync(victim.Id)));
        Assert.NotNull(await _factory.WithServiceAsync<IProfileRepository, ProfileDto?>(r => r.GetByUserIdAsync(attackerId)));
    }

    [Fact]
    public async Task Bruger_KanIkkeSeAndresProfilViaAdminSiden()
    {
        var other = await _factory.CreateUserAsync($"anden-{Guid.NewGuid():N}@test.local");
        var (client, _) = await NewUserAsync();
        var response = await client.GetAsync($"/Users/Profile/{other.Id}");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", response.Headers.Location?.PathAndQuery);
    }

    [Fact]
    public async Task Admin_SerProfilstatusOgProfil()
    {
        var (client, userId) = await NewUserAsync();
        using var admin = _factory.CreateBrowser();
        await admin.LoginAsync(WebAppFactory.AdminUserName, WebAppFactory.AdminPassword);

        Assert.Contains("Mangler", await admin.GetHtmlAsync("/Users"));
        Assert.Contains("ikke udfyldt sin profil", await admin.GetHtmlAsync($"/Users/Profile/{userId}"));

        await client.PostFormAsync("/Profile", "/Profile", ValidProfile(await _factory.TestGroupIdAsync(), shirtSize: "2XL"));
        var html = await admin.GetHtmlAsync($"/Users/Profile/{userId}");
        Assert.Contains("Skolevænget 12, 2. th.", html);
        Assert.Contains("<dt>Trøjestørrelse</dt><dd>2XL</dd>", html);
        Assert.Contains("Udfyldt", await admin.GetHtmlAsync("/Users"));
    }

    [Fact]
    public async Task Admin_RetterEmail_BrugerenLoggesUdOgBrugerDenNye()
    {
        var oldEmail = $"gammel-{Guid.NewGuid():N}@test.local";
        var newEmail = $"ny-{Guid.NewGuid():N}@test.local";
        var user = await _factory.CreateUserAsync(oldEmail, displayName: "Skift Mail");
        using var client = _factory.CreateBrowser();
        await client.LoginAsync(oldEmail, WebAppFactory.UserPassword);

        using var admin = _factory.CreateBrowser();
        await admin.LoginAsync(WebAppFactory.AdminUserName, WebAppFactory.AdminPassword);
        var response = await admin.PostFormAsync($"/Users/Edit/{user.Id}", $"/Users/Edit/{user.Id}",
            ("UserName", newEmail), ("DisplayName", "Skift Mail"), ("IsAdmin", "false"), ("IsActive", "true"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/")).StatusCode);
        using var fresh = _factory.CreateBrowser();
        await fresh.LoginAsync(newEmail, WebAppFactory.UserPassword);
        Assert.Contains(newEmail, await fresh.GetHtmlAsync("/Profile"));
    }

    [Fact]
    public async Task Admin_RetterEmailTilEnEksisterende_Afvises()
    {
        var taken = await _factory.CreateUserAsync($"taget-{Guid.NewGuid():N}@test.local");
        var user = await _factory.CreateUserAsync($"ret-{Guid.NewGuid():N}@test.local");
        using var admin = _factory.CreateBrowser();
        await admin.LoginAsync(WebAppFactory.AdminUserName, WebAppFactory.AdminPassword);
        var response = await admin.PostFormAsync($"/Users/Edit/{user.Id}", $"/Users/Edit/{user.Id}",
            ("UserName", taken.UserName), ("DisplayName", "X"), ("IsAdmin", "false"), ("IsActive", "true"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Der findes allerede en bruger med denne e-mail.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task NyProfil_UdfyldesMedBrugerensNavn()
    {
        var user = await _factory.CreateUserAsync($"navn-{Guid.NewGuid():N}@test.local", displayName: "Ida Invitation");
        using var client = _factory.CreateBrowser();
        await client.LoginAsync(user.UserName, WebAppFactory.UserPassword);

        Assert.Contains("Velkommen, Ida Invitation", await client.GetHtmlAsync("/"));
        Assert.Matches("name=\"FullName\" value=\"Ida Invitation\"", await client.GetHtmlAsync("/Profile"));
    }

    [Fact]
    public async Task NyProfil_EmailSomNavn_UdfyldesIkke()
    {
        // Den første administrator (og testbrugere) har e-mailen som navn. Det er ikke et navn.
        var (client, _) = await NewUserAsync();
        Assert.Matches("name=\"FullName\" value=\"\"", await client.GetHtmlAsync("/Profile"));
    }

    [Fact]
    public async Task GemProfil_GiverBrugerenSammeNavn()
    {
        var user = await _factory.CreateUserAsync($"navn-{Guid.NewGuid():N}@test.local", displayName: "Mette");
        using var client = _factory.CreateBrowser();
        await client.LoginAsync(user.UserName, WebAppFactory.UserPassword);

        var response = await client.PostFormAsync("/Profile", "/Profile", ValidProfile(await _factory.TestGroupIdAsync()));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var account = await _factory.WithServiceAsync<web.Repositories.Users.Interfaces.IUserRepository, web.Repositories.Users.Dtos.UserDto?>(
            r => r.GetByIdAsync(user.Id));
        Assert.Equal("Mette Hansen", account!.DisplayName);

        // Samme session: forsiden og menuen viser det nye navn uden nyt login.
        Assert.Contains("Velkommen, Mette Hansen", await client.GetHtmlAsync("/"));

        using var admin = _factory.CreateBrowser();
        await admin.LoginAsync(WebAppFactory.AdminUserName, WebAppFactory.AdminPassword);
        Assert.Contains("Mette Hansen", await admin.GetHtmlAsync("/Users"));
    }

    // Grupper i stedet for klasse (step 24)

    private Task<List<web.Repositories.Groups.Dtos.UserGroupDto>> GroupsOfAsync(Guid userId) =>
        _factory.WithServiceAsync<web.Repositories.Groups.Interfaces.IGroupRepository, List<web.Repositories.Groups.Dtos.UserGroupDto>>(
            r => r.GetMembershipsForUserAsync(userId));

    private static List<KeyValuePair<string, string>> WithoutGroups(Guid groupId) =>
        ValidProfile(groupId).Where(x => x.Key != "GroupIds").ToList();

    [Fact]
    public async Task UdenGruppe_Afvises_OgIntetGemmes()
    {
        var (client, userId) = await NewUserAsync();
        var response = await client.PostFormAsync("/Profile", "/Profile", WithoutGroups(await _factory.TestGroupIdAsync()));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("Vælg mindst én gruppe.", html);
        Assert.Contains("input-validation-error", html);
        Assert.Null(await _factory.WithServiceAsync<IProfileRepository, ProfileDto?>(r => r.GetByUserIdAsync(userId)));
    }

    [Fact]
    public async Task FlereGrupper_GemmesOgProfilenErKomplet()
    {
        var a = await _factory.GetOrCreateGroupAsync("Profil 6A");
        var b = await _factory.GetOrCreateGroupAsync("Profil 9B");
        var (client, userId) = await NewUserAsync();

        var fields = ValidProfile(a.Id);
        fields.AddRange(Group(b.Id, "Ida Hansen"));
        Assert.Equal(HttpStatusCode.Redirect, (await client.PostFormAsync("/Profile", "/Profile", fields)).StatusCode);

        Assert.Equal(["Profil 6A", "Profil 9B"], (await GroupsOfAsync(userId)).Select(x => x.GroupName));
        Assert.True((await _factory.WithServiceAsync<IProfileRepository, ProfileDto?>(r => r.GetByUserIdAsync(userId)))!.IsComplete);

        // Begge er sat kryds ved, næste gang siden vises, og gruppernes antal medlemmer vises ikke for brugeren.
        var html = await client.GetHtmlAsync("/Profile");
        Assert.Matches($"value=\"{a.Id}\" checked=\"checked\"", html);
        Assert.Matches($"value=\"{b.Id}\" checked=\"checked\"", html);
        Assert.DoesNotContain("medlemmer", html);
        Assert.DoesNotContain("1 medlem", html);
    }

    [Fact]
    public async Task NyeGrupper_ErstatterDeTidligere()
    {
        var a = await _factory.GetOrCreateGroupAsync("Profil 1A");
        var b = await _factory.GetOrCreateGroupAsync("Profil 2B");
        var (client, userId) = await NewUserAsync();

        await client.PostFormAsync("/Profile", "/Profile", ValidProfile(a.Id));
        await client.PostFormAsync("/Profile", "/Profile", ValidProfile(b.Id));

        Assert.Equal(["Profil 2B"], (await GroupsOfAsync(userId)).Select(x => x.GroupName));
    }

    [Fact]
    public async Task UkendtGruppe_Afvises_OgIntetGemmes()
    {
        var (client, userId) = await NewUserAsync();
        var response = await client.PostFormAsync("/Profile", "/Profile", ValidProfile(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("De valgte grupper findes ikke længere. Vælg mindst én gruppe.", await response.Content.ReadAsStringAsync());
        Assert.Null(await _factory.WithServiceAsync<IProfileRepository, ProfileDto?>(r => r.GetByUserIdAsync(userId)));
        Assert.Empty(await GroupsOfAsync(userId));
    }

    [Fact]
    public async Task FjernetFraSidsteGruppe_ProfilenErIkkeLaengereKomplet()
    {
        var group = await _factory.GetOrCreateGroupAsync("Profil fjernes");
        var (client, userId) = await NewUserAsync();
        await client.PostFormAsync("/Profile", "/Profile", ValidProfile(group.Id));
        Assert.True(await _factory.WithServiceAsync<IProfileRepository, bool>(r => r.IsCompleteAsync(userId)));

        await _factory.WithServiceAsync<web.Repositories.Groups.Interfaces.IGroupRepository, bool>(r => r.RemoveMemberAsync(group.Id, userId));

        Assert.False(await _factory.WithServiceAsync<IProfileRepository, bool>(r => r.IsCompleteAsync(userId)));
        Assert.DoesNotContain(userId, await _factory.WithServiceAsync<IProfileRepository, HashSet<Guid>>(r => r.GetCompleteUserIdsAsync()));
        Assert.Contains("Udfyld alle felter med *.", await client.GetHtmlAsync("/Profile"));
    }

    [Fact]
    public async Task KlasseFindesIkkeMere_HverkenPaaSidenEllerIUdtraekket()
    {
        var group = await _factory.GetOrCreateGroupAsync("Profil udtræk");
        var (client, userId) = await NewUserAsync();
        await client.PostFormAsync("/Profile", "/Profile", ValidProfile(group.Id));

        Assert.DoesNotContain("Klasse", await client.GetHtmlAsync("/Profile"));
        var json = await client.GetStringAsync("/Profile/Export");
        Assert.DoesNotContain("Klasse", json);
        Assert.Contains("Profil udtræk", json);

        using var admin = _factory.CreateBrowser();
        await admin.LoginAsync(WebAppFactory.AdminUserName, WebAppFactory.AdminPassword);
        var html = await admin.GetHtmlAsync($"/Users/Profile/{userId}");
        Assert.DoesNotContain("<dt>Klasse</dt>", html);
        Assert.Contains("<dt>Børn (gruppe)</dt><dd>Frederik Hansen (Profil udtræk)</dd>", html);
    }
}
