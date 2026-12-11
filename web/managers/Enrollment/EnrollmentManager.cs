using web.Data.Models;
using web.Extensions;
using web.Infrastructure.Notifications;
using web.Infrastructure.Realtime;
using web.Managers.Enrollment.Dtos;
using web.Managers.Enrollment.Interfaces;
using web.Repositories.Assignments.Dtos;
using web.Repositories.Assignments.Interfaces;
using web.Repositories.Notifications.Dtos;
using web.Repositories.Notifications.Interfaces;
using web.Repositories.Profiles.Interfaces;
using web.Repositories.PushSubscriptions.Interfaces;
using web.Repositories.Shifts.Interfaces;
using web.Services.Mail.Interfaces;
using web.Services.Push.Interfaces;

namespace web.Managers.Enrollment;

public class EnrollmentManager(
    IShiftRepository shiftRepository,
    IAssignmentRepository assignmentRepository,
    IProfileRepository profileRepository,
    IShiftUpdatesNotifier notifier,
    INotificationRepository notificationRepository,
    IPushSubscriptionRepository pushSubscriptionRepository,
    IPushService pushService,
    IMailService mailService,
    NotificationSignal notificationSignal,
    AppLinks appLinks) : IEnrollmentManager
{
    public async Task<AvailableOverviewDto> GetAvailableAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var open = await shiftRepository.GetOpenAsync(DateTime.UtcNow, userId, cancellationToken);
        var taken = await assignmentRepository.GetActiveCountsAsync(open.Select(x => x.Id), cancellationToken);
        var mine = await assignmentRepository.GetActiveForUserAsync(userId, cancellationToken);
        var mineIds = mine.Select(x => x.ShiftId).ToHashSet();

        return new AvailableOverviewDto
        {
            Shifts = open.Select(x => new AvailableShiftDto
            {
                Shift = x,
                Taken = taken.GetValueOrDefault(x.Id),
                IsMine = mineIds.Contains(x.Id),
                // Ingen overlappende vagter (step 28): brugerens egne vagter i alle begivenheder, også tildelte kladder.
                OverlapsWith = mineIds.Contains(x.Id)
                    ? null
                    : mine.FirstOrDefault(m => DateTimeExtensions.Overlaps(x.StartUtc, x.EndUtc, m.StartUtc, m.EndUtc))
            }).ToList(),
            ProfileComplete = await profileRepository.IsCompleteAsync(userId, cancellationToken)
        };
    }

    public async Task<EnrollResultDto> EnrollAsync(Guid userId, IReadOnlyCollection<Guid> shiftIds, CancellationToken cancellationToken = default)
    {
        if (shiftIds.Count == 0)
        {
            return new EnrollResultDto { Status = EnrollStatus.NothingSelected };
        }

        // Serveren håndhæver profilkravet, uanset hvad browseren viser (krav K02).
        if (!await profileRepository.IsCompleteAsync(userId, cancellationToken))
        {
            return new EnrollResultDto { Status = EnrollStatus.ProfileIncomplete };
        }

        var result = await assignmentRepository.CreateManyAsync(new CreateAssignmentsDto
        {
            UserId = userId,
            ShiftIds = shiftIds.ToList(),
            Source = AssignmentSource.Self,
            AssignedByUserId = null,
            OnlyOpen = true
        }, cancellationToken);

        if (!result.Succeeded)
        {
            return new EnrollResultDto { Status = EnrollStatus.Conflict, Failures = result.Failures };
        }

        // Efter commit: færre ledige pladser på åbne vagter (alle) og brugerens egne vagter (brugeren).
        var eventIds = await shiftRepository.GetEventIdsAsync(result.CreatedShiftIds, cancellationToken);
        foreach (var group in result.CreatedShiftIds.GroupBy(id => eventIds.GetValueOrDefault(id)))
        {
            await notifier.PublishAsync(new ShiftUpdate
            {
                EventId = group.Key,
                ShiftIds = group.ToList(),
                IsPublic = true,
                AffectedUserIds = [userId]
            }, cancellationToken);
        }

        await QueueConfirmationAsync(userId, result.CreatedShiftIds, cancellationToken);
        return new EnrollResultDto { Status = EnrollStatus.Success, CreatedShiftIds = result.CreatedShiftIds };
    }

    /// <summary>
    /// Bekræftelse med de vagter, brugeren netop er tilmeldt (kun egne vagter, dansk tid). Sendes via køen på de kanaler,
    /// brugeren selv har valgt (step 29): push, hvis push er slået til på mindst én enhed, og e-mail, hvis E-mail-beskeder er slået til.
    /// </summary>
    private async Task QueueConfirmationAsync(Guid userId, IReadOnlyCollection<Guid> shiftIds, CancellationToken cancellationToken)
    {
        var push = await pushService.GetPublicKeyAsync(cancellationToken) is not null &&
                   (await pushSubscriptionRepository.GetByUserIdAsync(userId, cancellationToken)).Count > 0;
        var email = await mailService.IsConfiguredAsync(cancellationToken) &&
                    await profileRepository.GetEmailNotificationsAsync(userId, cancellationToken);
        if (!push && !email)
        {
            return;
        }

        var lines = (await assignmentRepository.GetActiveForUserAsync(userId, cancellationToken))
            .Where(x => shiftIds.Contains(x.ShiftId))
            .OrderBy(x => x.StartUtc)
            .Select(x => MailShiftLine.Create(x.Title, x.EventName, x.StartUtc, x.EndUtc, x.EventLocation))
            .ToList();
        if (lines.Count == 0)
        {
            return;
        }

        const string path = "/MyShifts";
        var batch = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var items = new List<CreateNotificationDto>();
        if (push)
        {
            var text = MailTemplates.EnrollmentConfirmationPush(lines);
            items.Add(new CreateNotificationDto
            {
                UserId = userId,
                Channel = NotificationChannel.Push,
                Kind = NotificationKinds.EnrollmentConfirmation,
                Title = text.Subject,
                Body = text.Body,
                Url = path,
                DedupKey = $"enroll:{userId:N}:{batch:N}:push",
                NotBeforeUtc = now
            });
        }

        if (email)
        {
            var link = appLinks.TryAbsolute(path);
            var mail = MailTemplates.EnrollmentConfirmation(lines, link);
            items.Add(new CreateNotificationDto
            {
                UserId = userId,
                Channel = NotificationChannel.Email,
                Kind = NotificationKinds.EnrollmentConfirmation,
                Title = mail.Subject,
                Body = mail.Body,
                Url = link ?? string.Empty,
                DedupKey = $"enroll:{userId:N}:{batch:N}:email",
                NotBeforeUtc = now
            });
        }

        await notificationRepository.CreateManyAsync(items, cancellationToken);
        notificationSignal.Notify();
    }

    public async Task<HomeOverviewDto> GetHomeAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var mine = await assignmentRepository.GetActiveForUserAsync(userId, cancellationToken);
        var upcoming = mine.Where(x => x.EndUtc >= now).ToList();
        var available = await GetAvailableAsync(userId, cancellationToken);

        return new HomeOverviewDto
        {
            ProfileComplete = available.ProfileComplete,
            NextShift = upcoming.FirstOrDefault(),
            UpcomingCount = upcoming.Count,
            AvailableCount = available.Shifts.Count(x => x.CanSelect)
        };
    }
}
