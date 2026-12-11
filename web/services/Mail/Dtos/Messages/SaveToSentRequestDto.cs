using web.Services.Mail.Dtos.Mailbox;

namespace web.Services.Mail.Dtos.Messages;

/// <summary>
/// En kopi til Sendt af en mail, der er sendt til mange modtagere hver for sig (Indbakke til en gruppe eller alle, step 30).
/// Kopien sendes ikke. To er systemets egen adresse med ToName som navn, og modtagerne står i Bcc.
/// </summary>
public class SaveToSentRequestDto
{
    /// <summary>Navnet på modtagerfeltet, fx "Gruppen 6A (24 modtagere)".</summary>
    public string ToName { get; set; } = string.Empty;

    public string Subject { get; set; } = string.Empty;
    public string TextBody { get; set; } = string.Empty;
    public string? HtmlBody { get; set; }

    /// <summary>Modtagerne. Ugyldige adresser springes over.</summary>
    public List<MailAddressDto> Bcc { get; set; } = [];
}
