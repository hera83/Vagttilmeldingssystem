using web.Managers.Registration.Dtos;
using web.Managers.Registration.Interfaces;
using web.Repositories.Groups.Dtos;
using web.Repositories.Groups.Interfaces;
using web.Repositories.Profiles.Interfaces;
using web.Repositories.Settings.Interfaces;
using web.Repositories.Users.Dtos;
using web.Repositories.Users.Interfaces;

namespace web.Managers.Registration;

/// <summary>Forældres oprettelse af sig selv på login-siden (step 25), og administratorens åbning og lukning af den.</summary>
public class RegistrationManager(
    ISettingRepository settingRepository,
    IUserRepository userRepository,
    IProfileRepository profileRepository,
    IGroupRepository groupRepository) : IRegistrationManager
{
    public async Task<bool> IsOpenAsync(CancellationToken cancellationToken = default) =>
        (await settingRepository.GetAsync(cancellationToken)).RegistrationOpen;

    public async Task<RegistrationStatusDto> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var settings = await settingRepository.GetAsync(cancellationToken);
        var groups = await groupRepository.GetAllAsync(cancellationToken);
        return new RegistrationStatusDto { IsOpen = settings.RegistrationOpen, ChangedAt = settings.RegistrationChangedAt, GroupCount = groups.Count };
    }

    public async Task<RegistrationStatusDto> SetOpenAsync(bool open, CancellationToken cancellationToken = default)
    {
        await settingRepository.SetRegistrationOpenAsync(open, cancellationToken);
        return await GetStatusAsync(cancellationToken);
    }

    public Task<List<GroupDto>> GetGroupOptionsAsync(CancellationToken cancellationToken = default) =>
        groupRepository.GetAllAsync(cancellationToken);

    public async Task<RegisterResultDto> RegisterAsync(RegisterUserDto dto, CancellationToken cancellationToken = default)
    {
        // Tjekkes også her og ikke kun på siden, så en POST direkte til formularen ikke kan oprette noget, når der er lukket.
        if (!await IsOpenAsync(cancellationToken))
        {
            return new RegisterResultDto { Status = RegisterStatus.Closed };
        }

        var existingGroupIds = (await groupRepository.GetAllAsync(cancellationToken)).Select(x => x.Id).ToHashSet();
        var groupIds = dto.GroupIds.Where(existingGroupIds.Contains).Distinct().ToList();
        if (groupIds.Count == 0)
        {
            return new RegisterResultDto { Status = RegisterStatus.NoValidGroups };
        }

        // Altid en almindelig, aktiv bruger. Brugerens navn er profilens Fulde navn (step 21).
        var user = await userRepository.CreateAsync(new CreateUserDto
        {
            UserName = dto.UserName,
            DisplayName = dto.Profile.FullName,
            Password = dto.Password,
            IsAdmin = false
        }, cancellationToken);
        if (user is null)
        {
            return new RegisterResultDto { Status = RegisterStatus.UserNameTaken };
        }

        // Grupperne før profilen, så profilen er komplet, når den er gemt (step 24).
        await groupRepository.SetUserGroupsAsync(user.Id, groupIds, cancellationToken);
        await profileRepository.SaveAsync(user.Id, dto.Profile, cancellationToken);
        return new RegisterResultDto { Status = RegisterStatus.Success, User = user };
    }
}
