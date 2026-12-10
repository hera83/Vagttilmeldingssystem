using web.Repositories.Groups.Dtos;

namespace web.Managers.Planning.Dtos;

/// <summary>De grupper og brugere, der kan vælges som målgruppe på en begivenhed.</summary>
public class EventAudienceOptionsDto
{
    public List<GroupDto> Groups { get; set; } = [];

    /// <summary>Aktive brugere sorteret efter navn.</summary>
    public List<EventAudienceUserOptionDto> Users { get; set; } = [];
}
