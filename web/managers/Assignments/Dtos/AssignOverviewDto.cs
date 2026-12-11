using web.Repositories.Assignments.Dtos;
using web.Repositories.Events.Dtos;
using web.Repositories.Shifts.Dtos;
using web.Repositories.Users.Dtos;

namespace web.Managers.Assignments.Dtos;

/// <summary>Til administratorens tildelingsside: vagten, hvem der er på, og hvem der kan tildeles.</summary>
public class AssignOverviewDto
{
    public EventDto Event { get; set; } = new();
    public ShiftDto Shift { get; set; } = new();
    public List<AssigneeDto> Assignees { get; set; } = [];

    /// <summary>Aktive brugere, der ikke allerede er på vagten (evt. filtreret på søgning). Højst MaxCandidates.</summary>
    public List<UserDto> Candidates { get; set; } = [];

    public int CandidateTotal { get; set; }

    /// <summary>Brugere med en anden aktiv vagt i samme tidsrum som vagten (step 28): bruger-id → den første af dem.</summary>
    public Dictionary<Guid, OverlapShiftDto> Busy { get; set; } = [];

    /// <summary>
    /// Brugeren, administratoren netop forsøgte at tildele, men som har en vagt i samme tidsrum (siden spørger,
    /// om der skal tildeles alligevel). Null, hvis der ikke er noget at bekræfte (længere).
    /// </summary>
    public UserDto? ConfirmUser { get; set; }

    /// <summary>Den vagt, <see cref="ConfirmUser"/> allerede har i samme tidsrum.</summary>
    public OverlapShiftDto? ConfirmOverlap { get; set; }
}
