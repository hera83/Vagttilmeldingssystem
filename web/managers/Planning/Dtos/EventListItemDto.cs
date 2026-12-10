using web.Repositories.Events.Dtos;

namespace web.Managers.Planning.Dtos;

public class EventListItemDto
{
    public EventDto Event { get; set; } = new();
    public int DraftCount { get; set; }
    public int OpenCount { get; set; }

    /// <summary>De udvalgte grupper og brugere. <c>null</c>, når begivenheden er til alle brugere.</summary>
    public EventAudienceSummaryDto? Audience { get; set; }
}
