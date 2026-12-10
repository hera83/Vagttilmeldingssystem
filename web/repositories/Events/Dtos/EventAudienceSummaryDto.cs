namespace web.Repositories.Events.Dtos;

/// <summary>Navnene på de grupper og enkeltbrugere, en begivenhed med udvalgte er til (til visning).</summary>
public class EventAudienceSummaryDto
{
    public Guid EventId { get; set; }
    public List<string> GroupNames { get; set; } = [];
    public List<string> UserNames { get; set; } = [];
}
