namespace web.Managers.Mailbox.Dtos;

/// <summary>Hvem en mail til mange modtagere går til (step 30).</summary>
public enum MailboxAudience
{
    /// <summary>De aktive brugere i én gruppe.</summary>
    Group,

    /// <summary>Alle aktive brugere, også administratorer.</summary>
    All
}
