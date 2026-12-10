namespace web.Infrastructure.Realtime;

/// <summary>En ændring, der skal sendes til åbne sider efter commit.</summary>
public class ShiftUpdate
{
    public Guid EventId { get; set; }

    /// <summary>De berørte vagter.</summary>
    public IReadOnlyCollection<Guid> ShiftIds { get; set; } = [];

    /// <summary>
    /// true: vagterne er åbne, så begivenhedens målgruppe må få signalet (alle indloggede, eller kun de udvalgte
    /// grupper og brugere, når begivenheden er til udvalgte). false: kladder, så kun administratorer
    /// (og de berørte brugere personligt) får besked. Kladdernes id'er sendes aldrig til andre (krav K10).
    /// </summary>
    public bool IsPublic { get; set; }

    /// <summary>
    /// true: signalet sendes også til alle indloggede, uanset den nuværende målgruppe. Bruges, når en begivenhed
    /// lige har skiftet fra "alle" til udvalgte, så de, der mister adgangen, får siden opdateret.
    /// </summary>
    public bool AlsoNotifyEveryone { get; set; }

    /// <summary>Brugere, der får signalet ud over den nuværende målgruppe, fx dem, der lige er fjernet fra den.</summary>
    public IReadOnlyCollection<Guid> AlsoNotifyUserIds { get; set; } = [];

    /// <summary>true, når vagterne netop er blevet åbnet for tilmelding (frigivelsen).</summary>
    public bool Opened { get; set; }

    /// <summary>Brugere, hvis egne vagter er ændret (tildelt, fjernet, tilmeldt).</summary>
    public IReadOnlyCollection<Guid> AffectedUserIds { get; set; } = [];
}
