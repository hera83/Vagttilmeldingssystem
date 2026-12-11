namespace web.ViewModels.Users;

/// <summary>Panelet på Brugere, hvor administratoren åbner og lukker for, at forældre selv kan oprette en bruger (step 25).</summary>
public class RegistrationPanelViewModel
{
    public bool IsOpen { get; set; }

    /// <summary>Hvornår der sidst blev åbnet eller lukket (dansk tid), eller null, hvis det aldrig er sket.</summary>
    public string? ChangedAtText { get; set; }

    /// <summary>Der er ingen grupper, så ingen kan oprette sig (en gruppe er påkrævet).</summary>
    public bool NoGroups { get; set; }
}
