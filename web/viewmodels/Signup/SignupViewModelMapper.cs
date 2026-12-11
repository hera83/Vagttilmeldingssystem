using web.Extensions;
using web.Managers.Enrollment.Dtos;
using web.Repositories.Assignments.Dtos;

namespace web.ViewModels.Signup;

public static class SignupViewModelMapper
{
    public static IndexSignupViewModel ToIndexSignupViewModel(this AvailableOverviewDto overview, Guid? eventFilter, IReadOnlyCollection<Guid> selected)
    {
        var events = overview.Shifts
            .GroupBy(x => x.Shift.EventId)
            .Select(g => new SignupEventCardViewModel
            {
                EventId = g.Key,
                Name = g.First().Shift.EventName,
                Location = g.First().Shift.EventLocation,
                // Fra første til sidste åbne vagt (dansk dato), så en begivenhed over flere dage ikke ser ud til kun at være én dag.
                DateText = DateTimeExtensions.ToDanishPeriodText(
                    DateOnly.FromDateTime(g.Min(x => x.Shift.StartUtc).ToDanishTime()),
                    DateOnly.FromDateTime(g.Max(x => x.Shift.StartUtc).ToDanishTime())),
                FreeShiftCount = g.Count(x => x.CanSelect),
                IsSelected = g.Key == eventFilter
            })
            .ToList();

        // Et filter på en begivenhed, der ikke (længere) har åbne vagter, ignoreres.
        var filter = events.Any(x => x.EventId == eventFilter) ? eventFilter : null;

        return new IndexSignupViewModel
        {
            ShiftIds = selected.ToList(),
            EventFilter = filter,
            ProfileComplete = overview.ProfileComplete,
            Events = events,
            Shifts = overview.Shifts
                .Where(x => filter is null || x.Shift.EventId == filter)
                .Select(x => new SignupShiftRowViewModel
                {
                    ShiftId = x.Shift.Id,
                    Title = x.Shift.Title,
                    Description = x.Shift.Description,
                    EventName = x.Shift.EventName,
                    Location = x.Shift.EventLocation,
                    DateText = x.Shift.StartUtc.ToDanishDateText(),
                    TimeText = DateTimeExtensions.ToDanishTimeRangeText(x.Shift.StartUtc, x.Shift.EndUtc),
                    Free = x.Free,
                    Capacity = x.Shift.Capacity,
                    IsMine = x.IsMine,
                    Selected = x.CanSelect && selected.Contains(x.Shift.Id),
                    OverlapText = x.OverlapsWith is null ? null : $"Samme tidsrum som din vagt {ShiftText(x.OverlapsWith.Title, x.OverlapsWith.EventName, x.OverlapsWith.StartUtc, x.OverlapsWith.EndUtc)}.",
                    StartMs = ToUnixMilliseconds(x.Shift.StartUtc),
                    EndMs = ToUnixMilliseconds(x.Shift.EndUtc)
                })
                .ToList()
        };
    }

    /// <summary>
    /// Forståelige fejl. Titler vises kun for vagter, brugeren må se (dem i den friske liste over åbne vagter),
    /// så en manipuleret POST med en kladdes id aldrig afslører kladden.
    /// </summary>
    public static IEnumerable<string> ErrorMessages(EnrollResultDto result, AvailableOverviewDto fresh)
    {
        switch (result.Status)
        {
            case EnrollStatus.NothingSelected:
                yield return "Vælg mindst én vagt, før du bekræfter.";
                yield break;
            case EnrollStatus.ProfileIncomplete:
                yield return "Du skal udfylde din profil, før du kan tilmelde dig vagter. Gå til Min profil.";
                yield break;
        }

        yield return "Du er ikke tilmeldt nogen af vagterne, fordi mindst én af dem ikke kunne gennemføres. Tjek dit valg, og bekræft igen.";

        var known = fresh.Shifts.ToDictionary(x => x.Shift.Id);
        var failedIds = result.Failures.Select(x => x.ShiftId).ToHashSet();
        var reportedPairs = new HashSet<(Guid, Guid)>();
        var unknown = false;
        foreach (var failure in result.Failures)
        {
            if (!known.TryGetValue(failure.ShiftId, out var shift))
            {
                unknown = true;
                continue;
            }

            var name = $"{shift.Shift.Title} ({shift.Shift.StartUtc.ToDanishDateText()} {DateTimeExtensions.ToDanishTimeRangeText(shift.Shift.StartUtc, shift.Shift.EndUtc)})";
            if (failure is { Reason: AssignFailureReason.Overlap, OverlapsWith: { } other })
            {
                // To af de valgte vagter i samme tidsrum: én besked pr. par. Ellers en af brugerens egne vagter,
                // som brugeren selv kan se under Mine vagter (også tildelte kladder).
                if (failedIds.Contains(other.ShiftId))
                {
                    var pair = failure.ShiftId.CompareTo(other.ShiftId) < 0 ? (failure.ShiftId, other.ShiftId) : (other.ShiftId, failure.ShiftId);
                    if (reportedPairs.Add(pair))
                    {
                        yield return $"{shift.Shift.Title} og {other.Title} ligger i samme tidsrum ({shift.Shift.StartUtc.ToDanishDateText()}). Vælg kun én af dem.";
                    }

                    continue;
                }

                yield return $"{name} ligger i samme tidsrum som din vagt {ShiftText(other.Title, other.EventName, other.StartUtc, other.EndUtc)}. Du kan ikke være to steder på samme tid.";
                continue;
            }

            yield return failure.Reason switch
            {
                AssignFailureReason.Full => $"{name} blev fuld, før din tilmelding blev gennemført.",
                AssignFailureReason.AlreadyAssigned => $"Du er allerede på {name}.",
                _ => $"{name} er ikke længere åben for tilmelding."
            };
        }

        if (unknown)
        {
            yield return "En af de valgte vagter er ikke åben for tilmelding.";
        }
    }

    /// <summary>"Opstilling (Skolefest), lør. 12. dec. kl. 08:00–09:00".</summary>
    private static string ShiftText(string title, string eventName, DateTime startUtc, DateTime endUtc) =>
        $"{title} ({eventName}), {startUtc.ToDanishDateText()} kl. {DateTimeExtensions.ToDanishTimeRangeText(startUtc, endUtc)}";

    private static long ToUnixMilliseconds(DateTime utc) =>
        new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
}
