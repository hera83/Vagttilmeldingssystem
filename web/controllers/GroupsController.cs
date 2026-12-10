using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using web.Infrastructure.Authentication;
using web.Managers.Groups.Interfaces;
using web.Repositories.Groups.Dtos;
using web.Repositories.Groups.Interfaces;
using web.ViewModels.Groups;

namespace web.Controllers;

/// <summary>
/// Grupper af brugere (admin), fx klasserne 6A og 9B. Navnet og slet går direkte via repositoriet; medlemssiden
/// kombinerer grupper og brugere og går via GroupManager (hybrid-reglen pr. action).
/// </summary>
[Authorize(Policy = AuthorizationPolicies.AdminOnly)]
public class GroupsController(IGroupRepository groupRepository, IGroupManager groupManager) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var groups = await groupRepository.GetAllAsync(cancellationToken);
        return View(groups.ToIndexGroupsViewModel());
    }

    [HttpGet]
    public IActionResult Create() => View(new CreateGroupsViewModel());

    [HttpPost]
    public async Task<IActionResult> Create(CreateGroupsViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var created = await groupRepository.CreateAsync(new CreateGroupDto { Name = model.Name }, cancellationToken);
        if (created is null)
        {
            ModelState.AddModelError(nameof(model.Name), "Der findes allerede en gruppe med dette navn.");
            return View(model);
        }

        TempData["Success"] = $"Gruppen {created.Name} er oprettet. Tilføj nu medlemmerne.";
        return RedirectToAction(nameof(Members), new { id = created.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(Guid id, CancellationToken cancellationToken)
    {
        var group = await groupRepository.GetByIdAsync(id, cancellationToken);
        if (group is null)
        {
            return NotFound();
        }

        return View(group.ToEditGroupsViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> Edit(Guid id, EditGroupsViewModel model, CancellationToken cancellationToken)
    {
        model.Id = id;
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        switch (await groupRepository.RenameAsync(id, model.Name, cancellationToken))
        {
            case RenameGroupResult.NotFound:
                return NotFound();
            case RenameGroupResult.Taken:
                ModelState.AddModelError(nameof(model.Name), "Der findes allerede en gruppe med dette navn.");
                return View(model);
        }

        TempData["Success"] = $"Gruppen hedder nu {model.Name.Trim()}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var group = await groupRepository.GetByIdAsync(id, cancellationToken);
        if (group is null || !await groupRepository.DeleteAsync(id, cancellationToken))
        {
            return NotFound();
        }

        TempData["Success"] = $"Gruppen {group.Name} er slettet. Brugerne er ikke slettet.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Members(Guid id, string? q, CancellationToken cancellationToken)
    {
        var overview = await groupManager.GetMembersOverviewAsync(id, q, cancellationToken);
        if (overview is null)
        {
            return NotFound();
        }

        return View(overview.ToMembersGroupsViewModel(q));
    }

    [HttpPost]
    public async Task<IActionResult> AddMembers(Guid id, AddMembersGroupsViewModel model, CancellationToken cancellationToken)
    {
        var result = await groupManager.AddMembersAsync(id, model.UserIds, cancellationToken);
        if (!result.GroupFound)
        {
            return NotFound();
        }

        if (model.UserIds.Count == 0)
        {
            TempData["Error"] = "Sæt kryds ved mindst én bruger, før du tilføjer.";
        }
        else if (result.Added == 0)
        {
            TempData["Error"] = "Ingen brugere blev tilføjet. De er allerede medlemmer, eller de er deaktiveret.";
        }
        else
        {
            TempData["Success"] = result.Added == 1 ? "1 bruger er tilføjet til gruppen." : $"{result.Added} brugere er tilføjet til gruppen.";
        }

        return RedirectToAction(nameof(Members), new { id, q = model.Search });
    }

    [HttpPost]
    public async Task<IActionResult> RemoveMember(Guid id, Guid userId, string? q, CancellationToken cancellationToken)
    {
        if (!await groupRepository.RemoveMemberAsync(id, userId, cancellationToken))
        {
            return NotFound();
        }

        TempData["Success"] = "Brugeren er fjernet fra gruppen.";
        return RedirectToAction(nameof(Members), new { id, q });
    }
}
