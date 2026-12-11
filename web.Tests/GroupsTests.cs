using System.Net;
using System.Text.Json;
using web.Managers.Members.Interfaces;
using web.Repositories.Groups.Dtos;
using web.Repositories.Groups.Interfaces;
using web.Repositories.Users.Dtos;
using web.Repositories.Users.Interfaces;
using web.Tests.Infrastructure;

namespace web.Tests;

/// <summary>Grupper af brugere (step 22): administration, medlemmer, brugermodulet og persondata.</summary>
public class GroupsTests : IClassFixture<WebAppFactory>
{
    private readonly WebAppFactory _factory;

    public GroupsTests(WebAppFactory factory) => _factory = factory;

    private async Task<HttpClient> AdminAsync()
    {
        var client = _factory.CreateBrowser();
        await client.LoginAsync(WebAppFactory.AdminUserName, WebAppFactory.AdminPassword);
        return client;
    }

    private static string UniqueName() => "G" + Guid.NewGuid().ToString("N")[..10];

    private async Task<GroupDto> CreateGroupAsync(string? name = null) =>
        await _factory.WithServiceAsync<IGroupRepository, GroupDto?>(r => r.CreateAsync(new CreateGroupDto { Name = name ?? UniqueName() }))
        ?? throw new InvalidOperationException("Gruppen findes allerede.");

    private async Task<UserDto> CreateUserAsync(string? displayName = null) =>
        await _factory.CreateUserAsync($"gr-{Guid.NewGuid():N}@test.local", displayName: displayName);

    private Task<List<GroupMemberDto>> MembersAsync(Guid groupId) =>
        _factory.WithServiceAsync<IGroupRepository, List<GroupMemberDto>>(r => r.GetMembersAsync(groupId));

    private Task<List<UserGroupDto>> MembershipsAsync(Guid userId) =>
        _factory.WithServiceAsync<IGroupRepository, List<UserGroupDto>>(r => r.GetMembershipsForUserAsync(userId));

    [Fact]
    public async Task Bruger_HarIkkeAdgangTilGrupper()
    {
        var group = await CreateGroupAsync();
        var parent = await CreateUserAsync();
        using var client = _factory.CreateBrowser();
        await client.LoginAsync(parent.UserName, WebAppFactory.UserPassword);

        foreach (var url in new[] { "/Groups", "/Groups/Create", $"/Groups/Edit/{group.Id}", $"/Groups/Members/{group.Id}" })
        {
            var response = await client.GetAsync(url);
            Assert.True(response.StatusCode == HttpStatusCode.Redirect && response.Headers.Location!.PathAndQuery.StartsWith("/Account/AccessDenied"), url);
        }

        foreach (var url in new[] { "/Groups/Create", $"/Groups/Delete/{group.Id}", $"/Groups/AddMembers/{group.Id}" })
        {
            var response = await client.PostFormAsync("/Profile", url, ("Name", "X"), ("UserIds", parent.Id.ToString()));
            Assert.True(response.StatusCode == HttpStatusCode.Redirect && response.Headers.Location!.PathAndQuery.StartsWith("/Account/AccessDenied"), url);
        }

        Assert.NotNull(await _factory.WithServiceAsync<IGroupRepository, GroupDto?>(r => r.GetByIdAsync(group.Id)));
        Assert.Empty(await MembersAsync(group.Id));
    }

    [Fact]
    public async Task Admin_OpretterGruppe_OgSerDenIListen()
    {
        using var admin = await AdminAsync();
        var name = UniqueName();

        var response = await admin.PostFormAsync("/Groups/Create", "/Groups/Create", ("Name", $"  {name}  "));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Groups/Members/", response.Headers.Location!.OriginalString);

        var html = await admin.GetHtmlAsync("/Groups");
        Assert.Contains(name, html);
        Assert.Contains("0 medlemmer", html);
        Assert.Contains("Opret gruppe", html);
    }

    [Fact]
    public async Task Opret_UdenNavn_Afvises()
    {
        using var admin = await AdminAsync();
        var response = await admin.PostFormAsync("/Groups/Create", "/Groups/Create", ("Name", ""));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Skriv et navn på gruppen.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Opret_MedForLangtNavn_Afvises()
    {
        using var admin = await AdminAsync();
        var response = await admin.PostFormAsync("/Groups/Create", "/Groups/Create", ("Name", new string('x', 51)));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Navnet må højst være 50 tegn.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Opret_MedEksisterendeNavn_AfvisesUdenForskelPaaStoreOgSmaaBogstaver()
    {
        var existing = await CreateGroupAsync("9B-" + Guid.NewGuid().ToString("N")[..6]);
        using var admin = await AdminAsync();

        var response = await admin.PostFormAsync("/Groups/Create", "/Groups/Create", ("Name", existing.Name.ToLowerInvariant()));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Der findes allerede en gruppe med dette navn.", await response.Content.ReadAsStringAsync());
        Assert.Equal(1, (await _factory.WithServiceAsync<IGroupRepository, List<GroupDto>>(r => r.GetAllAsync()))
            .Count(g => string.Equals(g.Name, existing.Name, StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public async Task Admin_OmdoebernGruppe_OgKanIkkeGiveDenEtEksisterendeNavn()
    {
        var group = await CreateGroupAsync();
        var other = await CreateGroupAsync();
        using var admin = await AdminAsync();

        var taken = await admin.PostFormAsync($"/Groups/Edit/{group.Id}", $"/Groups/Edit/{group.Id}", ("Name", other.Name.ToUpperInvariant()));
        Assert.Equal(HttpStatusCode.OK, taken.StatusCode);
        Assert.Contains("Der findes allerede en gruppe med dette navn.", await taken.Content.ReadAsStringAsync());

        var newName = UniqueName();
        var renamed = await admin.PostFormAsync($"/Groups/Edit/{group.Id}", $"/Groups/Edit/{group.Id}", ("Name", newName));
        Assert.Equal(HttpStatusCode.Redirect, renamed.StatusCode);
        Assert.Equal(newName, (await _factory.WithServiceAsync<IGroupRepository, GroupDto?>(r => r.GetByIdAsync(group.Id)))!.Name);

        // Samme navn igen (kun andre bogstaver i størrelse) er tilladt for gruppen selv.
        var sameGroup = await admin.PostFormAsync($"/Groups/Edit/{group.Id}", $"/Groups/Edit/{group.Id}", ("Name", newName.ToUpperInvariant()));
        Assert.Equal(HttpStatusCode.Redirect, sameGroup.StatusCode);
    }

    [Fact]
    public async Task UkendtGruppe_Giver404()
    {
        using var admin = await AdminAsync();
        var missing = Guid.NewGuid();
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/Groups/Members/{missing}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/Groups/Edit/{missing}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostFormAsync("/Groups", $"/Groups/Delete/{missing}", ("x", "y"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostFormAsync("/Groups", $"/Groups/AddMembers/{missing}", ("UserIds", Guid.NewGuid().ToString()))).StatusCode);
    }

    [Fact]
    public async Task Admin_TilfoejerFlereMedlemmerPaaEnGang()
    {
        var group = await CreateGroupAsync();
        var anna = await CreateUserAsync("Anna Gruppe");
        var bo = await CreateUserAsync("Bo Gruppe");
        var camilla = await CreateUserAsync("Camilla Gruppe");
        using var admin = await AdminAsync();

        var response = await admin.PostFormAsync($"/Groups/Members/{group.Id}", $"/Groups/AddMembers/{group.Id}",
            ("UserIds", anna.Id.ToString()), ("UserIds", bo.Id.ToString()), ("UserIds", camilla.Id.ToString()));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var members = await MembersAsync(group.Id);
        Assert.Equal(3, members.Count);
        var html = await admin.GetHtmlAsync($"/Groups/Members/{group.Id}");
        Assert.Contains("Medlemmer (3)", html);
        Assert.Contains("Anna Gruppe", html);
        Assert.Contains("Camilla Gruppe", html);
        Assert.Contains("3 medlemmer", await admin.GetHtmlAsync("/Groups"));
    }

    [Fact]
    public async Task Tilfoej_UdenValgteBrugere_ViserFejl()
    {
        var group = await CreateGroupAsync();
        using var admin = await AdminAsync();

        var response = await admin.PostFormAsync($"/Groups/Members/{group.Id}", $"/Groups/AddMembers/{group.Id}", ("Search", ""));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("Sæt kryds ved mindst én bruger", await admin.GetHtmlAsync($"/Groups/Members/{group.Id}"));
        Assert.Empty(await MembersAsync(group.Id));
    }

    [Fact]
    public async Task Tilfoej_SammeBrugerToGange_GiverIkkeDublet()
    {
        var group = await CreateGroupAsync();
        var user = await CreateUserAsync();
        using var admin = await AdminAsync();

        await admin.PostFormAsync($"/Groups/Members/{group.Id}", $"/Groups/AddMembers/{group.Id}", ("UserIds", user.Id.ToString()));
        await admin.PostFormAsync($"/Groups/Members/{group.Id}", $"/Groups/AddMembers/{group.Id}", ("UserIds", user.Id.ToString()), ("UserIds", user.Id.ToString()));

        Assert.Single(await MembersAsync(group.Id));
    }

    [Fact]
    public async Task Deaktiveret_BrugerKanIkkeTilfoejes_OgSerIkkeUdSomKandidat()
    {
        var group = await CreateGroupAsync();
        var user = await CreateUserAsync("Deaktiveret Dorte");
        await _factory.WithServiceAsync<IUserRepository, UserDto?>(r => r.UpdateAsync(user.Id,
            new UpdateUserDto { DisplayName = user.DisplayName, IsAdmin = false, IsActive = false }));
        using var admin = await AdminAsync();

        Assert.DoesNotContain("Deaktiveret Dorte", await admin.GetHtmlAsync($"/Groups/Members/{group.Id}?q=Dorte"));

        await admin.PostFormAsync($"/Groups/Members/{group.Id}", $"/Groups/AddMembers/{group.Id}", ("UserIds", user.Id.ToString()));
        Assert.Empty(await MembersAsync(group.Id));
    }

    [Fact]
    public async Task Medlemssiden_KanSoegeEfterBrugere()
    {
        var group = await CreateGroupAsync();
        var token = Guid.NewGuid().ToString("N")[..8];
        await CreateUserAsync($"Findes-{token}");
        await CreateUserAsync($"Andre-{Guid.NewGuid():N}"[..20]);
        using var admin = await AdminAsync();

        var html = await admin.GetHtmlAsync($"/Groups/Members/{group.Id}?q={token}");
        Assert.Contains($"Findes-{token}", html);
        Assert.DoesNotContain("Andre-", html);
    }

    [Fact]
    public async Task Admin_FjernerMedlem_UdenAtSletteBrugeren()
    {
        var group = await CreateGroupAsync();
        var user = await CreateUserAsync();
        var stays = await CreateUserAsync();
        await _factory.WithServiceAsync<IGroupRepository, int>(r => r.AddMembersAsync(group.Id, [user.Id, stays.Id]));
        using var admin = await AdminAsync();

        var response = await admin.PostFormAsync($"/Groups/Members/{group.Id}", $"/Groups/RemoveMember/{group.Id}", ("userId", user.Id.ToString()), ("q", ""));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var members = await MembersAsync(group.Id);
        Assert.Equal(stays.Id, members.Single().UserId);
        Assert.NotNull(await _factory.WithServiceAsync<IUserRepository, UserDto?>(r => r.GetByIdAsync(user.Id)));

        var again = await admin.PostFormAsync($"/Groups/Members/{group.Id}", $"/Groups/RemoveMember/{group.Id}", ("userId", user.Id.ToString()));
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
    }

    [Fact]
    public async Task Admin_SletterGruppe_MenIkkeBrugerne()
    {
        var group = await CreateGroupAsync();
        var user = await CreateUserAsync();
        await _factory.WithServiceAsync<IGroupRepository, int>(r => r.AddMembersAsync(group.Id, [user.Id]));
        using var admin = await AdminAsync();

        var response = await admin.PostFormAsync($"/Groups/Members/{group.Id}", $"/Groups/Delete/{group.Id}");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        Assert.Null(await _factory.WithServiceAsync<IGroupRepository, GroupDto?>(r => r.GetByIdAsync(group.Id)));
        Assert.Empty(await MembersAsync(group.Id));
        Assert.Empty(await MembershipsAsync(user.Id));
        Assert.NotNull(await _factory.WithServiceAsync<IUserRepository, UserDto?>(r => r.GetByIdAsync(user.Id)));
    }

    [Fact]
    public async Task Brugerlisten_ViserBrugerensGrupper_MedLinkTilGruppen()
    {
        var group = await CreateGroupAsync();
        var user = await CreateUserAsync($"Liste-{Guid.NewGuid():N}"[..20]);
        await _factory.WithServiceAsync<IGroupRepository, int>(r => r.AddMembersAsync(group.Id, [user.Id]));
        using var admin = await AdminAsync();

        var html = await admin.GetHtmlAsync("/Users");
        Assert.Contains(group.Name, html);
        Assert.Contains($"/Groups/Members/{group.Id}", html);
        Assert.Contains("Grupper", html);

        var profile = await admin.GetHtmlAsync($"/Users/Profile/{user.Id}");
        Assert.Contains(group.Name, profile);
    }

    [Fact]
    public async Task Admin_OpretterBrugerMedGrupper()
    {
        var first = await CreateGroupAsync();
        var second = await CreateGroupAsync();
        var notChosen = await CreateGroupAsync();
        using var admin = await AdminAsync();
        var email = $"gr-ny-{Guid.NewGuid():N}@test.local";

        var form = await admin.GetHtmlAsync("/Users/Create");
        Assert.Contains(first.Name, form);
        Assert.Contains("name=\"GroupIds\"", form);

        var response = await admin.PostFormAsync("/Users/Create", "/Users/Create",
            ("UserName", email), ("DisplayName", "Ny Med Grupper"), ("Password", "En-God-Adgangskode-1"),
            ("GroupIds", first.Id.ToString()), ("GroupIds", second.Id.ToString()));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var user = (await _factory.WithServiceAsync<IUserRepository, List<UserDto>>(r => r.GetAllAsync())).Single(x => x.UserName == email);
        var memberships = await MembershipsAsync(user.Id);
        Assert.Equal(new[] { first.Id, second.Id }.Order(), memberships.Select(x => x.GroupId).Order());
        Assert.DoesNotContain(memberships, x => x.GroupId == notChosen.Id);
    }

    [Fact]
    public async Task Admin_OpretterInviteretBrugerMedGrupper()
    {
        var group = await CreateGroupAsync();
        using var admin = await AdminAsync();
        var email = $"gr-inv-{Guid.NewGuid():N}@test.local";

        var response = await admin.PostFormAsync("/Users/Create", "/Users/Create",
            ("UserName", email), ("DisplayName", "Inviteret Med Gruppe"), ("SendInvitation", "true"), ("GroupIds", group.Id.ToString()));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var user = (await _factory.WithServiceAsync<IUserRepository, List<UserDto>>(r => r.GetAllAsync())).Single(x => x.UserName == email);
        Assert.Equal(group.Id, (await MembershipsAsync(user.Id)).Single().GroupId);
    }

    [Fact]
    public async Task Opret_MedFejl_BevarerDeAfkrydsedeGrupper()
    {
        var group = await CreateGroupAsync();
        using var admin = await AdminAsync();

        var response = await admin.PostFormAsync("/Users/Create", "/Users/Create",
            ("UserName", "ikke-en-email"), ("DisplayName", "X"), ("Password", "En-God-Adgangskode-1"), ("GroupIds", group.Id.ToString()));
        var html = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains($"value=\"{group.Id}\" checked", html);
    }

    [Fact]
    public async Task Admin_RetterBrugerensGrupper()
    {
        var keep = await CreateGroupAsync();
        var remove = await CreateGroupAsync();
        var add = await CreateGroupAsync();
        var user = await CreateUserAsync();
        await _factory.WithServiceAsync<IGroupRepository, int>(r => r.SetUserGroupsAsync(user.Id, TestData.Groups((keep.Id, "Anna"), (remove.Id, "Bo"))));
        using var admin = await AdminAsync();

        // Grupperne er afkrydset, og børnenes navne står i felterne (step 27).
        var form = await admin.GetHtmlAsync($"/Users/Edit/{user.Id}");
        Assert.Contains($"value=\"{keep.Id}\" checked", form);
        Assert.Contains($"value=\"{remove.Id}\" checked", form);
        Assert.DoesNotContain($"value=\"{add.Id}\" checked", form);
        Assert.Contains($"name=\"ChildNames[{keep.Id}]\" value=\"Anna\"", form);
        Assert.Contains($"name=\"ChildNames[{remove.Id}]\" value=\"Bo\"", form);

        // Barnet er valgfrit for administratoren: den nye gruppe får intet barn, og et navn ved en gruppe uden kryds ignoreres.
        var response = await admin.PostFormAsync($"/Users/Edit/{user.Id}", $"/Users/Edit/{user.Id}",
            ("UserName", user.UserName), ("DisplayName", "Ret Grupper"), ("IsActive", "true"),
            ("GroupIds", keep.Id.ToString()), ($"ChildNames[{keep.Id}]", "Anna Hansen"),
            ("GroupIds", add.Id.ToString()), ($"ChildNames[{add.Id}]", ""),
            ($"ChildNames[{remove.Id}]", "Bo"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        var memberships = await MembershipsAsync(user.Id);
        Assert.Equal(new[] { keep.Id, add.Id }.Order(), memberships.Select(x => x.GroupId).Order());
        Assert.Equal("Anna Hansen", memberships.Single(x => x.GroupId == keep.Id).ChildName);
        Assert.Equal("", memberships.Single(x => x.GroupId == add.Id).ChildName);
    }

    [Fact]
    public async Task Ret_UdenAtVaelgeGrupper_FjernerAlleMedlemskaber()
    {
        var group = await CreateGroupAsync();
        var user = await CreateUserAsync();
        await _factory.WithServiceAsync<IGroupRepository, int>(r => r.AddMembersAsync(group.Id, [user.Id]));
        using var admin = await AdminAsync();

        var response = await admin.PostFormAsync($"/Users/Edit/{user.Id}", $"/Users/Edit/{user.Id}",
            ("UserName", user.UserName), ("DisplayName", user.DisplayName), ("IsActive", "true"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Empty(await MembershipsAsync(user.Id));
        Assert.NotNull(await _factory.WithServiceAsync<IGroupRepository, GroupDto?>(r => r.GetByIdAsync(group.Id)));
    }

    [Fact]
    public async Task SaetGrupper_IgnorererUkendteGrupper()
    {
        var group = await CreateGroupAsync();
        var user = await CreateUserAsync();

        await _factory.WithServiceAsync<IMemberManager, bool>(async m =>
        {
            await m.SetGroupsAsync(user.Id, TestData.Groups((group.Id, "Barn"), (Guid.NewGuid(), "Ukendt"), (group.Id, "Andet barn")));
            return true;
        });

        var membership = (await MembershipsAsync(user.Id)).Single();
        Assert.Equal(group.Id, membership.GroupId);
        Assert.Equal("Barn", membership.ChildName);
    }

    [Fact]
    public async Task SletningAfBruger_FjernerMedlemskabet()
    {
        var group = await CreateGroupAsync();
        var user = await CreateUserAsync();
        await _factory.WithServiceAsync<IGroupRepository, int>(r => r.AddMembersAsync(group.Id, [user.Id]));
        using var admin = await AdminAsync();

        var response = await admin.PostFormAsync("/Users", $"/Users/Delete/{user.Id}");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        Assert.Empty(await MembersAsync(group.Id));
        Assert.NotNull(await _factory.WithServiceAsync<IGroupRepository, GroupDto?>(r => r.GetByIdAsync(group.Id)));
    }

    [Fact]
    public async Task Anonymisering_FjernerMedlemskaberne()
    {
        var group = await CreateGroupAsync();
        var user = await CreateUserAsync();
        await _factory.WithServiceAsync<IGroupRepository, int>(r => r.AddMembersAsync(group.Id, [user.Id]));
        using var admin = await AdminAsync();

        var response = await admin.PostFormAsync($"/Users/Profile/{user.Id}", $"/Users/Anonymize/{user.Id}");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        Assert.Empty(await MembershipsAsync(user.Id));
        Assert.Empty(await MembersAsync(group.Id));
    }

    [Fact]
    public async Task Dataudtraek_IndeholderBrugerensGrupper()
    {
        var first = await CreateGroupAsync("A-" + Guid.NewGuid().ToString("N")[..6]);
        var second = await CreateGroupAsync("B-" + Guid.NewGuid().ToString("N")[..6]);
        var user = await CreateUserAsync();
        await _factory.WithServiceAsync<IGroupRepository, int>(r => r.SetUserGroupsAsync(user.Id, TestData.Groups((first.Id, "Anna"), (second.Id, ""))));

        // Administratoren henter udtrækket for brugeren, og brugeren henter sit eget: samme fil.
        using var admin = await AdminAsync();
        var adminJson = await (await admin.GetAsync($"/Users/Export/{user.Id}")).Content.ReadAsStringAsync();
        using var own = _factory.CreateBrowser();
        await own.LoginAsync(user.UserName, WebAppFactory.UserPassword);
        var ownJson = await (await own.GetAsync("/Profile/Export")).Content.ReadAsStringAsync();

        foreach (var json in new[] { adminJson, ownJson })
        {
            using var doc = JsonDocument.Parse(json);
            // Grupperne med barnets navn (step 27); profilen har ikke længere BarnetsNavn.
            var groups = doc.RootElement.GetProperty("Grupper").EnumerateArray()
                .Select(x => $"{x.GetProperty("Gruppe").GetString()}|{x.GetProperty("BarnetsNavn").GetString()}").ToList();
            Assert.Equal(new[] { $"{first.Name}|Anna", $"{second.Name}|" }, groups);
        }
    }

    [Fact]
    public async Task Menuen_Brugere_ErValgtPaaGruppesiderne()
    {
        using var admin = await AdminAsync();
        var html = await admin.GetHtmlAsync("/Groups");
        Assert.Matches("<a(?=[^>]*href=\"/Users\")(?=[^>]*aria-current=\"page\")[^>]*>", html);
    }

    [Fact]
    public async Task OmDineData_NaevnerGrupper()
    {
        using var anonymous = _factory.CreateBrowser();
        Assert.Contains("Grupper og børn:", await anonymous.GetHtmlAsync("/Home/Privacy"));
    }
}
