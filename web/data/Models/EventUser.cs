namespace web.Data.Models;

/// <summary>En enkeltbruger, som en begivenhed med målgruppen "Udvalgte" er til, uanset gruppe.</summary>
public class EventUser : EntityBase
{
    public Guid EventId { get; set; }
    public Guid UserId { get; set; }
}
