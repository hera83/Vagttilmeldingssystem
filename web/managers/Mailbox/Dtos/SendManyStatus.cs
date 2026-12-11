namespace web.Managers.Mailbox.Dtos;

public enum SendManyStatus
{
    /// <summary>Én mail pr. modtager er lagt i køen.</summary>
    Queued,

    /// <summary>Der kan ikke sendes mails (Mail:FromAddress og Mail:Smtp:Host eller Mail:PickupDirectory mangler).</summary>
    NotConfigured,

    /// <summary>Ingen gruppe valgt, eller gruppen findes ikke længere.</summary>
    GroupNotFound,

    /// <summary>Gruppen (eller systemet) har ingen aktive brugere.</summary>
    NoRecipients
}
