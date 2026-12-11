using web.Data.Models;

namespace web.Repositories.Assignments.Dtos;

/// <summary>Én bruger på én eller flere vagter. Alt eller intet.</summary>
public class CreateAssignmentsDto
{
    public Guid UserId { get; set; }
    public List<Guid> ShiftIds { get; set; } = [];
    public AssignmentSource Source { get; set; }
    public Guid? AssignedByUserId { get; set; }

    /// <summary>
    /// true: kun åbne vagter i ikke-arkiverede begivenheder, der ikke er startet og er til brugeren (målgruppen). Brugerens egen tilmelding.
    /// false: også kladder (administratorens forhåndstildeling).
    /// </summary>
    public bool OnlyOpen { get; set; }

    /// <summary>
    /// true: tildel, selv om brugeren har en anden vagt i samme tidsrum (administratorens "Tildel alligevel", step 28).
    /// false (standard): vagter, der overlapper, afvises med <see cref="AssignFailureReason.Overlap"/>.
    /// </summary>
    public bool AllowOverlap { get; set; }
}
