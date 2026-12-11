using web.Data.Models;

namespace web.Managers.Planning.Dtos;

/// <summary>Én række i deltagerlisten: en person på en vagt med profilens stamdata (kun admin).</summary>
public class ParticipantRowDto
{
    public string ShiftTitle { get; set; } = string.Empty;
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }

    /// <summary>Profilens fulde navn, eller brugerens navn, hvis profilen ikke er udfyldt.</summary>
    public string Name { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string ShirtSize { get; set; } = string.Empty;
    public int? DrinkTickets { get; set; }
    public int? TivoliSheets { get; set; }

    /// <summary>
    /// Deltagerens børn med gruppe, sorteret efter gruppenavn (step 27). Er begivenheden kun til udvalgte grupper, er det kun
    /// børnene i de grupper; er deltageren ikke med i nogen af dem (valgt enkeltvis), eller er den til alle, er det alle børn.
    /// </summary>
    public List<ParticipantChildDto> Children { get; set; } = [];

    public AssignmentSource Source { get; set; }
}
