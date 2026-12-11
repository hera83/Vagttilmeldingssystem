using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using web.Infrastructure.Authentication;
using web.Managers.AccountRecovery.Dtos;
using web.Managers.AccountRecovery.Interfaces;
using web.Managers.Members.Dtos;
using web.Managers.Members.Interfaces;
using web.Managers.Registration.Interfaces;
using web.Repositories.Users.Dtos;
using web.Repositories.Users.Interfaces;
using web.ViewModels.Groups;
using web.ViewModels.Profile;
using web.ViewModels.Users;

namespace web.Controllers;

[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public class UsersController(
    IUserRepository userRepository,
    IMemberManager memberManager,
    IAccountRecoveryManager accountRecoveryManager,
    IRegistrationManager registrationManager) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var members = await memberManager.GetMembersAsync(cancellationToken);
        var registration = await registrationManager.GetStatusAsync(cancellationToken);
        return View(members.ToIndexUsersViewModel(UserPrincipalFactory.GetUserId(User), registration));
    }

    /// <summary>Åbner (<paramref name="open"/> = true) eller lukker for, at forældre selv kan oprette en bruger på login-siden (step 25).</summary>
    [HttpPost]
    public async Task<IActionResult> Registration(bool open, CancellationToken cancellationToken)
    {
        var status = await registrationManager.SetOpenAsync(open, cancellationToken);
        TempData["Success"] = status.IsOpen
            ? "Der er åbnet for, at forældre selv kan oprette en bruger på login-siden."
            : "Der er lukket for oprettelse. Kun administratorer kan oprette brugere.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Profile(Guid id, CancellationToken cancellationToken)
    {
        var member = await memberManager.GetMemberAsync(id, cancellationToken);
        if (member is null)
        {
            return NotFound();
        }

        return View(member.ToProfileUsersViewModel(UserPrincipalFactory.GetUserId(User)));
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken) =>
        View(new CreateUsersViewModel { SendInvitation = true, GroupOptions = await GetGroupOptionsAsync(cancellationToken) });

    [HttpPost]
    public async Task<IActionResult> Create(CreateUsersViewModel model, CancellationToken cancellationToken)
    {
        if (model.SendInvitation)
        {
            // Med invitation vælger brugeren selv sin adgangskode.
            ModelState.Remove(nameof(model.Password));
        }

        model.GroupOptions = await GetGroupOptionsAsync(cancellationToken);
        if (!ModelState.IsValid)
        {
            model.Password = string.Empty;
            return View(model);
        }

        if (model.SendInvitation)
        {
            var invited = await accountRecoveryManager.InviteNewUserAsync(model.ToInviteUserDto(), cancellationToken);
            switch (invited.Status)
            {
                case InviteUserStatus.Success:
                    await memberManager.SetGroupsAsync(invited.User!.Id, model.ToSetUserGroupDtos(), cancellationToken);
                    TempData["Success"] = $"Brugeren {invited.User!.DisplayName} er oprettet, og der er sendt en invitation til {invited.User.UserName}.";
                    return RedirectToAction(nameof(Index));
                case InviteUserStatus.UserNameTaken:
                    ModelState.AddModelError(nameof(model.UserName), "Der findes allerede en bruger med denne e-mail.");
                    break;
                default:
                    ModelState.AddModelError(string.Empty, "Der kan ikke sendes e-mails, fordi e-mail (Mail) eller App:Domain ikke er sat op. Fjern fluebenet ved Send invitation på e-mail, og skriv en adgangskode i stedet.");
                    break;
            }

            model.Password = string.Empty;
            return View(model);
        }

        var created = await userRepository.CreateAsync(model.ToCreateUserDto(), cancellationToken);
        if (created is null)
        {
            ModelState.AddModelError(nameof(model.UserName), "Der findes allerede en bruger med denne e-mail.");
            model.Password = string.Empty;
            return View(model);
        }

        await memberManager.SetGroupsAsync(created.Id, model.ToSetUserGroupDtos(), cancellationToken);
        TempData["Success"] = $"Brugeren {created.DisplayName} er oprettet.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var user = await userRepository.GetByIdAsync(id, cancellationToken);
        if (user is null)
        {
            return NotFound();
        }

        var model = user.ToEditUsersViewModel(UserPrincipalFactory.GetUserId(User));
        model.SetGroups(await memberManager.GetUserGroupsAsync(id, cancellationToken));
        model.GroupOptions = await GetGroupOptionsAsync(cancellationToken);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, EditUsersViewModel model, CancellationToken cancellationToken)
    {
        var existing = await userRepository.GetByIdAsync(id, cancellationToken);
        if (existing is null)
        {
            return NotFound();
        }

        // En administrator kan ikke deaktivere sig selv eller fjerne sin egen admin-rettighed.
        var isCurrentUser = UserPrincipalFactory.GetUserId(User) == id;
        model.IsCurrentUser = isCurrentUser;
        if (isCurrentUser && (!model.IsActive || !model.IsAdmin))
        {
            ModelState.AddModelError(string.Empty, "Du kan ikke deaktivere dig selv eller fjerne din egen admin-rettighed.");
        }

        model.GroupOptions = await GetGroupOptionsAsync(cancellationToken);
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        // Navnet sættes også på brugerens profil, så det er det samme navn begge steder.
        var result = await memberManager.UpdateMemberAsync(id, model.UserName, model.ToUpdateUserDto(), cancellationToken);
        if (result.Status == UpdateMemberStatus.UserNameTaken)
        {
            ModelState.AddModelError(nameof(model.UserName), "Der findes allerede en bruger med denne e-mail.");
            return View(model);
        }

        if (result.Status == UpdateMemberStatus.NotFound || result.User is not { } updated)
        {
            return NotFound();
        }

        await memberManager.SetGroupsAsync(id, model.ToSetUserGroupDtos(), cancellationToken);

        // Ny e-mail på egen konto giver ny security stamp: log ind igen, så administratoren ikke bliver smidt ud.
        if (isCurrentUser && result.UserNameChanged)
        {
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, UserPrincipalFactory.Create(updated));
        }

        TempData["Success"] = result.UserNameChanged
            ? $"Brugeren {updated.DisplayName} er gemt. Brugeren skal fremover logge ind med {updated.UserName}."
            : $"Brugeren {updated.DisplayName} er gemt.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ResetPassword(Guid id, CancellationToken cancellationToken)
    {
        var user = await userRepository.GetByIdAsync(id, cancellationToken);
        if (user is null)
        {
            return NotFound();
        }

        return View(user.ToResetPasswordUsersViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> ResetPassword(Guid id, ResetPasswordUsersViewModel model, CancellationToken cancellationToken)
    {
        var existing = await userRepository.GetByIdAsync(id, cancellationToken);
        if (existing is null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return View(existing.ToResetPasswordUsersViewModel());
        }

        await userRepository.SetPasswordAsync(id, model.NewPassword, cancellationToken);
        TempData["Success"] = $"Der er sat en ny adgangskode for {existing.DisplayName}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (UserPrincipalFactory.GetUserId(User) == id)
        {
            return BadRequest();
        }

        var result = await memberManager.DeleteMemberAsync(id, cancellationToken);
        if (result == DeleteMemberResult.NotFound)
        {
            return NotFound();
        }

        TempData[result == DeleteMemberResult.Deleted ? "Success" : "Error"] = result == DeleteMemberResult.Deleted
            ? "Brugeren er slettet."
            : "Brugeren har vagter og kan ikke slettes, så historikken bevares. Deaktivér brugeren under Ret, eller anonymisér brugeren på brugerens profil.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Invite(Guid id, CancellationToken cancellationToken)
    {
        switch (await accountRecoveryManager.SendInvitationAsync(id, cancellationToken))
        {
            case SendInvitationResult.NotFound:
                return NotFound();
            case SendInvitationResult.Sent:
                TempData["Success"] = "Der er sendt en ny invitation. Tidligere invitationslinks virker ikke længere.";
                break;
            case SendInvitationResult.Inactive:
                TempData["Error"] = "Brugeren er deaktiveret. Gør brugeren aktiv under Ret først.";
                break;
            default:
                TempData["Error"] = "Der kan ikke sendes e-mails, fordi e-mail (Mail) eller App:Domain ikke er sat op.";
                break;
        }

        return RedirectToAction(nameof(Index));
    }

    /// <summary>Anonymisér (GDPR): i stedet for sletning, når brugeren har vagthistorik. Kan ikke bruges på sig selv.</summary>
    [HttpPost]
    public async Task<IActionResult> Anonymize(Guid id, CancellationToken cancellationToken)
    {
        if (UserPrincipalFactory.GetUserId(User) == id)
        {
            return BadRequest();
        }

        if (await memberManager.AnonymizeMemberAsync(id, cancellationToken) == AnonymizeMemberResult.NotFound)
        {
            return NotFound();
        }

        TempData["Success"] = "Brugeren er anonymiseret. Profil, push og ventende beskeder er slettet, og vagthistorikken står nu som »Slettet bruger«.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<List<GroupOptionViewModel>> GetGroupOptionsAsync(CancellationToken cancellationToken) =>
        (await memberManager.GetGroupOptionsAsync(cancellationToken)).ToGroupOptionViewModels();

    /// <summary>Dataudtræk for en bruger (GDPR art. 15), fx når en forælder beder om indsigt.</summary>
    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Export(Guid id, CancellationToken cancellationToken)
    {
        var export = await memberManager.ExportMemberAsync(id, cancellationToken);
        return export is null
            ? NotFound()
            : File(export.ToExportProfileViewModel().ToJsonBytes(), "application/json", export.ToExportFileName(own: false));
    }
}
