namespace web.Data.Models;

/// <summary>En gruppe, som en begivenhed med målgruppen "Udvalgte" er til. Alle gruppens medlemmer kan se begivenheden.</summary>
public class EventGroup : EntityBase
{
    public Guid EventId { get; set; }
    public Guid GroupId { get; set; }
}
