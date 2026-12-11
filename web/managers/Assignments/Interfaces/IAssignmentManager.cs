using web.Managers.Assignments.Dtos;

namespace web.Managers.Assignments.Interfaces;

public interface IAssignmentManager
{
    /// <summary>
    /// Tildelingssiden: vagten, hvem der er på, kandidater (søgning) og hvem der har en anden vagt i samme tidsrum (<c>Busy</c>).
    /// <paramref name="confirmUserId"/> er brugeren, administratoren netop forsøgte at tildele (<see cref="AssignUserResult.Overlap"/>).
    /// </summary>
    Task<AssignOverviewDto?> GetAssignOverviewAsync(Guid shiftId, string? search, Guid? confirmUserId = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Administratoren tildeler en bruger (også sig selv) en vagt, også en kladde. Kapaciteten gælder. Har brugeren en anden vagt
    /// i samme tidsrum, er svaret <see cref="AssignUserResult.Overlap"/>, medmindre <paramref name="allowOverlap"/> er sat (Tildel alligevel).
    /// </summary>
    Task<AssignUserResult> AssignAsync(Guid shiftId, Guid userId, Guid assignedByUserId, bool allowOverlap = false, CancellationToken cancellationToken = default);

    /// <summary>Administratoren fjerner en bruger fra en vagt. Pladsen bliver ledig igen.</summary>
    Task<UnassignResult> UnassignAsync(Guid shiftId, Guid assignmentId, Guid removedByUserId, CancellationToken cancellationToken = default);
}
