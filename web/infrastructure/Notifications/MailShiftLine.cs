using web.Extensions;

namespace web.Infrastructure.Notifications;

/// <summary>Én vagt i en bekræftelsesmail.</summary>
public record MailShiftLine(string Title, string EventName, string When, string Location)
{
    /// <summary>Vagten med dato og tidsrum i dansk tid, fx "lør. 13. jun. 2027 kl. 10:00 – 12:00".</summary>
    public static MailShiftLine Create(string title, string eventName, DateTime startUtc, DateTime endUtc, string location) =>
        new(title, eventName, $"{startUtc.ToDanishDateText()} kl. {DateTimeExtensions.ToDanishTimeRangeText(startUtc, endUtc)}", location);

    /// <summary>Kort tekst til push: "Kagebod – Sommerfest, lør. 13. jun. 2027 kl. 10:00 – 12:00, Skolen".</summary>
    public string ShortText => string.IsNullOrWhiteSpace(Location)
        ? $"{Title} – {EventName}, {When}"
        : $"{Title} – {EventName}, {When}, {Location}";
}
