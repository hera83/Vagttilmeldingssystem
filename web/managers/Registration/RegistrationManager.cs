using web.Data.Models;
using web.Infrastructure.Notifications;
using web.Managers.Registration.Dtos;
using web.Managers.Registration.Interfaces;
using web.Repositories.Groups.Dtos;
using web.Repositories.Groups.Interfaces;
using web.Repositories.Notifications.Dtos;
using web.Repositories.Notifications.Interfaces;
using web.Repositories.Profiles.Interfaces;
using web.Repositories.Settings.Interfaces;
using web.Repositories.Users.Dtos;
using web.Repositories.Users.Interfaces;

namespace web.Managers.Registration;

/// <summary>
/// Forældres oprettelse af sig selv på login-siden (step 25) med velkomstmail (step 26),
/// og administratorens åbning og lukning af den.
/// </summary>
public class RegistrationManager(
    ISettingRepository settingRepository,
    IUserRepository userRepository,
    IProfileRepository profileRepository,
    IGroupRepository groupRepository,
    INotificationRepository notificationRepository,
    AppLinks appLinks,
    NotificationSignal notificationSignal,
    TimeProvider timeProvider) : IRegistrationManager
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

        // Kun grupper, der findes (samme gruppe to gange: den første tæller), sorteret efter navn til velkomstmailen.
        var chosen = dto.Groups.GroupBy(x => x.GroupId).ToDictionary(x => x.Key, x => x.First().ChildName.Trim());
        var groups = (await groupRepository.GetAllAsync(cancellationToken))
            .Where(x => chosen.ContainsKey(x.Id))
            .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(x => new { Group = x, ChildName = chosen[x.Id] })
            .ToList();
        if (groups.Count == 0)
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

        // Grupperne (med børnene) før profilen, så profilen er komplet, når den er gemt (step 24 og 27).
        await groupRepository.SetUserGroupsAsync(user.Id,
            groups.Select(x => new SetUserGroupDto { GroupId = x.Group.Id, ChildName = x.ChildName }), cancellationToken);
        await profileRepository.SaveAsync(user.Id, dto.Profile, cancellationToken);
        await QueueWelcomeAsync(user, groups.Select(x => new MailChildLine(x.ChildName, x.Group.Name)).ToList(), cancellationToken);
        return new RegisterResultDto { Status = RegisterStatus.Success, User = user };
    }

    /// <summary>
    /// Velkomstmailen lægges i køen og sendes af NotificationWorker, så en langsom eller nede mailserver ikke rammer oprettelsen.
    /// Sendes altid (ligesom mails om adgangskoden), fordi den også advarer, hvis en anden har brugt e-mailen.
    /// Er mail ikke sat op, springer køen beskeden over.
    /// </summary>
    private async Task QueueWelcomeAsync(UserDto user, IReadOnlyList<MailChildLine> children, CancellationToken cancellationToken)
    {
        var loginLink = appLinks.TryAbsolute("/Account/Login");
        var mail = MailTemplates.Welcome(user.UserName, children, loginLink, appLinks.TryAbsolute("/Home/Install"));
        await notificationRepository.CreateManyAsync(
        [
            new CreateNotificationDto
            {
                UserId = user.Id,
                Channel = NotificationChannel.Email,
                Kind = NotificationKinds.Welcome,
                Title = mail.Subject,
                Body = mail.Body,
                Url = loginLink ?? string.Empty,
                DedupKey = $"welcome:{user.Id:N}",
                NotBeforeUtc = timeProvider.GetUtcNow().UtcDateTime
            }
        ], cancellationToken);
        notificationSignal.Notify();
    }
}
