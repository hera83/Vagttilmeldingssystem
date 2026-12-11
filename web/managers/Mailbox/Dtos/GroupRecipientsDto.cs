namespace web.Managers.Mailbox.Dtos;

/// <summary>En gruppe i formularen Skriv ny mail med antal aktive medlemmer (step 30).</summary>
public class GroupRecipientsDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int RecipientCount { get; set; }
}
