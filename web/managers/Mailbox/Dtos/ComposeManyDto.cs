namespace web.Managers.Mailbox.Dtos;

/// <summary>En mail fra Indbakke til en gruppe eller alle brugere (step 30).</summary>
public class ComposeManyDto
{
    public MailboxAudience Audience { get; set; }

    /// <summary>Gruppen ved Audience = Group. Bruges ikke ved All.</summary>
    public Guid? GroupId { get; set; }

    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
}
