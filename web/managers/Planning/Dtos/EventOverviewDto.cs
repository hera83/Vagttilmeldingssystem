using web.Repositories.Events.Dtos;
using web.Repositories.Shifts.Dtos;

namespace web.Managers.Planning.Dtos;

/// <summary>En begivenhed med dens vagter (evt. filtreret på status) og antal pr. status.</summary>
public class EventOverviewDto
{
    public EventDto Event { get; set; } = new();
    public List<ShiftDto> Shifts { get; set; } = [];
    public int DraftCount { get; set; }
    public int OpenCount { get; set; }

    /// <summary>De udvalgte grupper og brugere. <c>null</c>, når begivenheden er til alle brugere.</summary>
    public EventAudienceSummaryDto? Audience { get; set; }

    /// <summary>Antal aktive tildelinger pr. vagt-id (vagter uden tildelinger mangler = 0).</summary>
    public Dictionary<Guid, int> TakenCounts { get; set; } = [];
}
