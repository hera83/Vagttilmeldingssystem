namespace web.ViewModels.Events;

public class DetailsEventsViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string PeriodText { get; set; } = string.Empty;
    public bool IsArchived { get; set; }

    /// <summary>true, når begivenheden kun er til udvalgte grupper og brugere.</summary>
    public bool IsSelectedAudience { get; set; }
    public List<string> AudienceGroupNames { get; set; } = [];
    public List<string> AudienceUserNames { get; set; } = [];

    /// <summary>Udvalgte uden nogen valgt: ingen kan se begivenheden.</summary>
    public bool AudienceIsEmpty => IsSelectedAudience && AudienceGroupNames.Count == 0 && AudienceUserNames.Count == 0;

    public List<ShiftRowViewModel> Shifts { get; set; } = [];
    public int DraftCount { get; set; }
    public int OpenCount { get; set; }

    /// <summary>null = alle, "Draft" eller "Open".</summary>
    public string? StatusFilter { get; set; }

    public int TotalCount => DraftCount + OpenCount;
}
