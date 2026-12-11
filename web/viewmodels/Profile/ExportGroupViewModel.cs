namespace web.ViewModels.Profile;

/// <summary>En gruppe i dataudtrækket med barnets navn (step 27). <c>BarnetsNavn</c> er tom, hvis det mangler.</summary>
public class ExportGroupViewModel
{
    public string Gruppe { get; set; } = string.Empty;
    public string BarnetsNavn { get; set; } = string.Empty;
}
