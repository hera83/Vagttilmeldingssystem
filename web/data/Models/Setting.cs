namespace web.Data.Models;

/// <summary>
/// Systemets indstillinger, som administratoren kan ændre i systemet (step 25). Tabellen har højst én række med det faste id
/// <c>SettingRepository.SettingsId</c>. Findes rækken ikke, gælder standardværdierne.
/// </summary>
public class Setting : EntityBase
{
    /// <summary>Om forældre selv kan oprette en bruger på login-siden. Lukket som standard.</summary>
    public bool RegistrationOpen { get; set; }

    /// <summary>Hvornår der sidst blev åbnet eller lukket for selvoprettelse (UTC), eller null, hvis det aldrig er sket.</summary>
    public DateTime? RegistrationChangedAt { get; set; }
}
