namespace web.ViewModels.Events;

public class EventListItemViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string PeriodText { get; set; } = string.Empty;
    public bool IsArchived { get; set; }

    /// <summary>Hvem begivenheden er til, fx "6A, 9B og 2 personer". <c>null</c>, når den er til alle brugere.</summary>
    public string? AudienceText { get; set; }
    public int DraftCount { get; set; }
    public int OpenCount { get; set; }
}
