using web.Data.Models;
using web.Extensions;
using web.Infrastructure.Notifications;
using web.Infrastructure.Realtime;
using web.Managers.Assignments.Dtos;
using web.Managers.Assignments.Interfaces;
using web.Repositories.Assignments.Dtos;
using web.Repositories.Assignments.Interfaces;
using web.Repositories.Events.Interfaces;
using web.Repositories.Notifications.Dtos;
using web.Repositories.Notifications.Interfaces;
using web.Repositories.Profiles.Interfaces;
using web.Repositories.PushSubscriptions.Interfaces;
using web.Repositories.Shifts.Interfaces;
using web.Repositories.Users.Interfaces;
using web.Services.Mail.Interfaces;
using web.Services.Push.Interfaces;

namespace web.Managers.Assignments;

public class AssignmentManager(
    IShiftRepository shiftRepository,
    IEventRepository eventRepository,
    IUserRepository userRepository,
    IAssignmentRepository assignmentRepository,
    IShiftUpdatesNotifier notifier,
    INotificationRepository notificationRepository,
    IPushSubscriptionRepository pushSubscriptionRepository,
    IProfileRepository profileRepository,
    IPushService pushService,
    IMailService mailService,
    AppLinks appLinks,
    NotificationSignal notificationSignal,
    TimeProvider timeProvider) : IAssignmentManager
{
    public const int MaxCandidates = 50;

    public async Task<AssignOverviewDto?> GetAssignOverviewAsync(Guid shiftId, string? search, Guid? confirmUserId = null, CancellationToken cancellationToken = default)
    {
        var shift = await shiftRepository.GetByIdAsync(shiftId, cancellationToken);
        var item = shift is null ? null : await eventRepository.GetByIdAsync(shift.EventId, cancellationToken);
        if (shift is null || item is null)
        {
            return null;
        }

        var assignees = await assignmentRepository.GetActiveByShiftAsync(shiftId, cancellationToken);
        var assigned = assignees.Select(x => x.UserId).ToHashSet();
        var text = search?.Trim();

        // Ingen overlappende vagter (step 28): hvem har allerede en anden vagt i samme tidsrum (alle begivenheder, også kladder)?
        var busy = (await assignmentRepository.GetActiveOverlappingAsync(shift.StartUtc, shift.EndUtc, cancellationToken))
            .Where(x => x.ShiftId != shiftId)
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => g.First());

        // Få brugere (én klasse eller skole), så filtreringen sker i hukommelsen.
        var users = await userRepository.GetAllAsync(cancellationToken);
        var confirmUser = confirmUserId is { } id && busy.ContainsKey(id)
            ? users.FirstOrDefault(u => u.Id == id && u.IsActive && !assigned.Contains(u.Id))
            : null;
        var candidates = users
            .Where(u => u.IsActive && !assigned.Contains(u.Id))
            .Where(u => string.IsNullOrEmpty(text)
                        || u.DisplayName.Contains(text, StringComparison.CurrentCultureIgnoreCase)
                        || u.UserName.Contains(text, StringComparison.OrdinalIgnoreCase))
            .OrderBy(u => u.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new AssignOverviewDto
        {
            Event = item,
            Shift = shift,
            Assignees = assignees,
            Candidates = candidates.Take(MaxCandidates).ToList(),
            CandidateTotal = candidates.Count,
            Busy = busy,
            ConfirmUser = confirmUser,
            ConfirmOverlap = confirmUser is null ? null : busy[confirmUser.Id]
        };
    }

    public async Task<AssignUserResult> AssignAsync(Guid shiftId, Guid userId, Guid assignedByUserId, bool allowOverlap = false, CancellationToken cancellationToken = default)
    {
        var user = await userRepository.GetByIdAsync(userId, cancellationToken);
        if (user is null)
        {
            return AssignUserResult.UserNotFound;
        }

        if (!user.IsActive)
        {
            return AssignUserResult.UserInactive;
        }

        var result = await assignmentRepository.CreateManyAsync(new CreateAssignmentsDto
        {
            UserId = userId,
            ShiftIds = [shiftId],
            Source = AssignmentSource.Admin,
            AssignedByUserId = assignedByUserId,
            OnlyOpen = false,
            AllowOverlap = allowOverlap
        }, cancellationToken);

        if (result.Succeeded)
        {
            await PublishAsync(shiftId, userId, cancellationToken);
            if (userId != assignedByUserId)
            {
                await QueueAssignedAsync(shiftId, userId, cancellationToken);
            }

            return AssignUserResult.Success;
        }

        return result.Failures.FirstOrDefault()?.Reason switch
        {
            AssignFailureReason.AlreadyAssigned => AssignUserResult.AlreadyAssigned,
            AssignFailureReason.Full => AssignUserResult.Full,
            AssignFailureReason.Overlap => AssignUserResult.Overlap,
            _ => AssignUserResult.ShiftNotFound
        };
    }

    public async Task<UnassignResult> UnassignAsync(Guid shiftId, Guid assignmentId, Guid removedByUserId, CancellationToken cancellationToken = default)
    {
        var assignment = await assignmentRepository.GetByIdAsync(assignmentId, cancellationToken);
        if (assignment is null || assignment.ShiftId != shiftId || !assignment.IsActive)
        {
            return UnassignResult.NotFound;
        }

        if (await assignmentRepository.CancelAsync(assignmentId, removedByUserId, cancellationToken) is null)
        {
            return UnassignResult.NotFound;
        }

        await PublishAsync(shiftId, assignment.UserId, cancellationToken);
        if (assignment.UserId != removedByUserId)
        {
            await QueueRemovedAsync(shiftId, assignmentId, assignment.UserId, cancellationToken);
        }

        return UnassignResult.Success;
    }

    // Efter commit. En kladdes id sendes kun til administratorer og til den berørte bruger personligt (krav K10).
    private async Task PublishAsync(Guid shiftId, Guid userId, CancellationToken cancellationToken)
    {
        var shift = await shiftRepository.GetByIdAsync(shiftId, cancellationToken);
        if (shift is null)
        {
            return;
        }

        await notifier.PublishAsync(new ShiftUpdate
        {
            EventId = shift.EventId,
            ShiftIds = [shiftId],
            IsPublic = shift.Status == ShiftStatus.Open,
            AffectedUserIds = [userId]
        }, cancellationToken);
    }

    // Beskeder til brugeren (step 29), efter commit. Kun til den berørte bruger og kun om brugerens egen vagt (også kladder,
    // som brugeren i forvejen ser under Mine vagter, krav K11). Ingen besked om vagter, der er slut.

    private async Task QueueAssignedAsync(Guid shiftId, Guid userId, CancellationToken cancellationToken)
    {
        var mine = await assignmentRepository.GetActiveForUserAndShiftAsync(userId, shiftId, cancellationToken);
        if (mine is null || mine.EndUtc <= timeProvider.GetUtcNow().UtcDateTime)
        {
            return;
        }

        var shift = MailShiftLine.Create(mine.Title, mine.EventName, mine.StartUtc, mine.EndUtc, mine.EventLocation);
        var path = $"/MyShifts/Details/{shiftId}";
        await QueueAsync(userId, mine.AssignmentId, NotificationKinds.AssignedByAdmin, path,
            MailTemplates.AssignedByAdminPush(shift), MailTemplates.AssignedByAdmin(shift, appLinks.TryAbsolute(path)),
            $"assigned:{mine.AssignmentId:N}", cancellationToken);
    }

    private async Task QueueRemovedAsync(Guid shiftId, Guid assignmentId, Guid userId, CancellationToken cancellationToken)
    {
        var shift = await shiftRepository.GetByIdAsync(shiftId, cancellationToken);
        var item = shift is null ? null : await eventRepository.GetByIdAsync(shift.EventId, cancellationToken);
        if (shift is null || item is null || shift.EndUtc <= timeProvider.GetUtcNow().UtcDateTime)
        {
            return;
        }

        var line = MailShiftLine.Create(shift.Title, item.Name, shift.StartUtc, shift.EndUtc, item.Location);
        // Måneden med vagten i Mine vagter (vagtens egen side findes ikke længere for brugeren).
        var path = $"/MyShifts?month={shift.StartUtc.ToDanishTime():yyyy-MM}";
        await QueueAsync(userId, assignmentId, NotificationKinds.RemovedByAdmin, path,
            MailTemplates.RemovedByAdminPush(line), MailTemplates.RemovedByAdmin(line, appLinks.TryAbsolute(path)),
            $"removed:{assignmentId:N}", cancellationToken);
    }

    /// <summary>
    /// Lægger beskeden i køen på de kanaler, brugeren selv har valgt (som påmindelserne): push, hvis push er slået til på
    /// mindst én enhed, og e-mail, hvis E-mail-beskeder er slået til. Ingen af dem = ingen besked. Deaktiverede får intet.
    /// </summary>
    private async Task QueueAsync(Guid userId, Guid assignmentId, string kind, string path, MailText push, MailText mail,
        string dedupPrefix, CancellationToken cancellationToken)
    {
        if (await userRepository.GetByIdAsync(userId, cancellationToken) is not { IsActive: true })
        {
            return;
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var items = new List<CreateNotificationDto>();
        if (await pushService.GetPublicKeyAsync(cancellationToken) is not null &&
            (await pushSubscriptionRepository.GetByUserIdAsync(userId, cancellationToken)).Count > 0)
        {
            items.Add(Create(NotificationChannel.Push, push, path, "push"));
        }

        if (await mailService.IsConfiguredAsync(cancellationToken) &&
            await profileRepository.GetEmailNotificationsAsync(userId, cancellationToken))
        {
            items.Add(Create(NotificationChannel.Email, mail, appLinks.TryAbsolute(path) ?? string.Empty, "email"));
        }

        if (items.Count == 0)
        {
            return;
        }

        await notificationRepository.CreateManyAsync(items, cancellationToken);
        notificationSignal.Notify();

        CreateNotificationDto Create(NotificationChannel channel, MailText text, string url, string suffix) => new()
        {
            UserId = userId,
            Channel = channel,
            Kind = kind,
            Title = text.Subject,
            Body = text.Body,
            Url = url,
            DedupKey = $"{dedupPrefix}:{suffix}",
            AssignmentId = assignmentId,
            NotBeforeUtc = now
        };
    }
}
