namespace web.Managers.Mailbox.Dtos;

/// <summary>Valgmulighederne i formularen Skriv ny mail: brugere, grupper og antal aktive brugere (step 30).</summary>
public class ComposeOptionsDto
{
    public List<RecipientDto> Recipients { get; set; } = [];
    public List<GroupRecipientsDto> Groups { get; set; } = [];
    public int AllCount { get; set; }
}
