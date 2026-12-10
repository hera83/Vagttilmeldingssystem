using web.Data.Models;

namespace web.Repositories.Events.Dtos;

/// <summary>En begivenheds målgruppe med de valgte grupper og enkeltbrugere (til formularen Ret begivenhed).</summary>
public class EventAudienceDto
{
    public EventAudience Audience { get; set; } = EventAudience.Everyone;
    public List<Guid> GroupIds { get; set; } = [];
    public List<Guid> UserIds { get; set; } = [];
}
