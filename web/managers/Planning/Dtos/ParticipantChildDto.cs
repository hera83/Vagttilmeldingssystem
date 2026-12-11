namespace web.Managers.Planning.Dtos;

/// <summary>Et af deltagerens børn og barnets gruppe (klasse) i deltagerlisten (step 27).</summary>
public class ParticipantChildDto
{
    public string GroupName { get; set; } = string.Empty;

    /// <summary>Barnets navn, eller tom, hvis forælderen ikke har skrevet det endnu.</summary>
    public string ChildName { get; set; } = string.Empty;
}
