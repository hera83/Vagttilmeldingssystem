namespace web.Repositories.Profiles.Dtos;

public class ProfileDto
{
    public Guid UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string ShirtSize { get; set; } = string.Empty;
    public int DrinkTickets { get; set; }
    public int TivoliSheets { get; set; }

    /// <summary>
    /// Alle påkrævede felter er udfyldt, brugeren er medlem af mindst én gruppe, og hver gruppe har barnets navn
    /// (krav K02/K03, step 24 og 27).
    /// </summary>
    public bool IsComplete { get; set; }
    public bool EmailNotifications { get; set; } = true;

    public DateTime UpdatedAt { get; set; }
}
