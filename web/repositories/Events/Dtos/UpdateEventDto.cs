using web.Data.Models;

namespace web.Repositories.Events.Dtos;

public class UpdateEventDto
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    /// <summary>Hvem begivenheden er til. Standard er alle brugere.</summary>
    public EventAudience Audience { get; set; } = EventAudience.Everyone;

    /// <summary>De valgte grupper. Bruges kun ved <see cref="EventAudience.Selected"/>. Ukendte id'er ignoreres.</summary>
    public List<Guid> GroupIds { get; set; } = [];

    /// <summary>De valgte enkeltbrugere. Bruges kun ved <see cref="EventAudience.Selected"/>. Ukendte id'er ignoreres.</summary>
    public List<Guid> UserIds { get; set; } = [];
}
