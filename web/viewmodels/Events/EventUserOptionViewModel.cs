namespace web.ViewModels.Events;

/// <summary>En bruger, der kan afkrydses som målgruppe på en begivenhed.</summary>
public class EventUserOptionViewModel
{
    public Guid Id { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
}
