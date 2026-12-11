namespace web.Managers.Registration.Dtos;

/// <summary>Om forældre selv kan oprette en bruger, hvornår det sidst blev ændret, og hvor mange grupper der er at vælge.</summary>
public class RegistrationStatusDto
{
    public bool IsOpen { get; set; }

    public DateTime? ChangedAt { get; set; }

    /// <summary>Antal grupper. Uden grupper kan ingen oprette sig, fordi en gruppe er påkrævet (step 24).</summary>
    public int GroupCount { get; set; }
}
