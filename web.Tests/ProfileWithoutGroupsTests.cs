using System.Net;
using web.Tests.Infrastructure;

namespace web.Tests;

/// <summary>
/// Min profil, når administratoren ikke har oprettet nogen grupper endnu (step 24).
/// Egen fixture, så databasen er uden grupper.
/// </summary>
public class ProfileWithoutGroupsTests : IClassFixture<WebAppFactory>
{
    private readonly WebAppFactory _factory;

    public ProfileWithoutGroupsTests(WebAppFactory factory) => _factory = factory;

    [Fact]
    public async Task IngenGrupperISystemet_ViserBesked_OgProfilenKanIkkeGemmes()
    {
        var user = await _factory.CreateUserAsync($"ingen-grupper-{Guid.NewGuid():N}@test.local");
        var client = _factory.CreateBrowser();
        await client.LoginAsync(user.UserName, WebAppFactory.UserPassword);

        Assert.Contains("Der er ingen grupper endnu, så du kan ikke vælge en.", await client.GetHtmlAsync("/Profile"));

        var fields = ProfileTests.ValidProfile(Guid.NewGuid()).Where(x => x.Key != "GroupIds").ToList();
        var response = await client.PostFormAsync("/Profile", "/Profile", fields);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Vælg mindst én gruppe.", await response.Content.ReadAsStringAsync());
    }
}
