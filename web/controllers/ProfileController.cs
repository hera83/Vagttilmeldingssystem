using Microsoft.AspNetCore.Mvc;
using web.Infrastructure.Authentication;
using web.Managers.Members.Dtos;
using web.Managers.Members.Interfaces;
using web.Repositories.Profiles.Interfaces;
using web.ViewModels.Groups;
using web.ViewModels.Profile;

namespace web.Controllers;

/// <summary>"Min profil": kun den indloggede brugers egen profil. Der er bevidst intet id i URL'en.</summary>
public class ProfileController(IProfileRepository profileRepository, IMemberManager memberManager) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        if (UserPrincipalFactory.GetUserId(User) is not { } userId)
        {
            return Challenge();
        }

        var profile = await profileRepository.GetByUserIdAsync(userId, cancellationToken);
        return View(profile.ToIndexProfileViewModel(User.Identity?.Name ?? string.Empty, User.FindFirst(UserClaimTypes.DisplayName)?.Value,
            await memberManager.GetUserGroupsAsync(userId, cancellationToken),
            await memberManager.GetGroupOptionsAsync(cancellationToken)));
    }

    [HttpPost]
    public async Task<IActionResult> Index(IndexProfileViewModel model, CancellationToken cancellationToken)
    {
        if (UserPrincipalFactory.GetUserId(User) is not { } userId)
        {
            return Challenge();
        }

        if (ModelState.IsValid)
        {
            // Grupperne (med børnene) og brugerens navn følger med, så forsiden og menuen viser samme navn som profilen.
            var result = await memberManager.SaveProfileAsync(userId, model.ToSaveProfileDto(), model.ToSetUserGroupDtos(), cancellationToken);
            if (result.Status == SaveMemberProfileStatus.Saved)
            {
                TempData["Success"] = "Din profil er gemt.";
                return RedirectToAction(nameof(Index));
            }

            // Grupperne er slettet imens (eller id'erne var forkerte): vælg igen blandt de nuværende.
            ModelState.AddModelError(nameof(model.GroupIds), "De valgte grupper findes ikke længere. Vælg mindst én gruppe.");
        }

        model.FillDisplayFields(User.Identity?.Name ?? string.Empty, isComplete: false, await memberManager.GetGroupOptionsAsync(cancellationToken));
        model.EmailNotifications = await profileRepository.GetEmailNotificationsAsync(userId, cancellationToken);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Notifications(NotificationsProfileViewModel model, CancellationToken cancellationToken)
    {
        if (UserPrincipalFactory.GetUserId(User) is not { } userId)
        {
            return Challenge();
        }

        await profileRepository.SetEmailNotificationsAsync(userId, model.EmailNotifications, cancellationToken);
        TempData["Success"] = model.EmailNotifications ? "E-mail-beskeder er slået til." : "E-mail-beskeder er slået fra.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>"Hent mine data" (GDPR art. 15): alt om den indloggede bruger som JSON-fil.</summary>
    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Export(CancellationToken cancellationToken)
    {
        if (UserPrincipalFactory.GetUserId(User) is not { } userId)
        {
            return Challenge();
        }

        var export = await memberManager.ExportMemberAsync(userId, cancellationToken);
        return export is null
            ? NotFound()
            : File(export.ToExportProfileViewModel().ToJsonBytes(), "application/json", export.ToExportFileName(own: true));
    }
}
