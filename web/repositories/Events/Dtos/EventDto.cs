using web.Data.Models;

namespace web.Repositories.Events.Dtos;

public class EventDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsArchived { get; set; }

    /// <summary>Hvem begivenheden er til. Hvilke grupper og brugere, der er valgt, læses med <c>GetAudienceAsync</c>.</summary>
    public EventAudience Audience { get; set; }
    public DateTime CreatedAt { get; set; }
}
