namespace web.Managers.Mailbox.Dtos;

public class SendManyResultDto
{
    public SendManyStatus Status { get; set; }

    /// <summary>Antal modtagere, der har fået en mail i køen.</summary>
    public int RecipientCount { get; set; }

    /// <summary>Gruppens navn ved Audience = Group.</summary>
    public string? GroupName { get; set; }

    /// <summary>Mailene er lagt i køen, men kopien kunne ikke gemmes i Sendt.</summary>
    public string? SentCopyError { get; set; }
}
