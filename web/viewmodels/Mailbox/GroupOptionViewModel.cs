namespace web.ViewModels.Mailbox;

/// <summary>En gruppe i Skriv ny mail med antal aktive medlemmer (step 30).</summary>
public class GroupOptionViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int RecipientCount { get; set; }
}
