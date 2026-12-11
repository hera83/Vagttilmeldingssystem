namespace web.Infrastructure.Notifications;

/// <summary>Typerne af beskeder i køen (Notifications.Kind). Bruges af flere managers.</summary>
public static class NotificationKinds
{
    public const string ShiftsOpened = "ShiftsOpened";
    public const string Test = "Test";
    public const string Invitation = "Invitation";
    public const string PasswordReset = "PasswordReset";
    public const string EnrollmentConfirmation = "EnrollmentConfirmation";

    /// <summary>Velkomstmail til en forælder, der har oprettet sig selv på login-siden (step 26).</summary>
    public const string Welcome = "Welcome";

    /// <summary>Administratoren har sat brugeren på en vagt (step 29).</summary>
    public const string AssignedByAdmin = "AssignedByAdmin";

    /// <summary>Administratoren har fjernet brugeren fra en vagt (step 29).</summary>
    public const string RemovedByAdmin = "RemovedByAdmin";

    /// <summary>Mail, administratoren har skrevet i Indbakke til en gruppe eller alle brugere (step 30).</summary>
    public const string MailboxMessage = "MailboxMessage";

    public const string Reminder48 = "Reminder48";
    public const string Reminder24 = "Reminder24";

    public static bool IsReminder(string kind) => kind is Reminder48 or Reminder24;

    /// <summary>Beskeder med et engangslink: teksten tømmes, når beskeden er færdigbehandlet.</summary>
    public static bool ContainsSecretLink(string kind) => kind is Invitation or PasswordReset;

    /// <summary>
    /// Beskeder, hvis tekst tømmes, når de er færdigbehandlet: engangslinks og administratorens egne mails (step 30), som
    /// ikke skal gemmes i app.db (kopien ligger i postkassens Sendt).
    /// </summary>
    public static bool ClearContentWhenFinished(string kind) => ContainsSecretLink(kind) || kind is MailboxMessage;

    /// <summary>Teksten sendes, som administratoren har skrevet den: uden hilsen og uden knap (step 30).</summary>
    public static bool IsWrittenByAdmin(string kind) => kind is MailboxMessage;

    /// <summary>Teksten på knappen i HTML-mailen.</summary>
    public static string ButtonText(string kind) => kind switch
    {
        Invitation => "Vælg adgangskode",
        PasswordReset => "Vælg ny adgangskode",
        EnrollmentConfirmation or RemovedByAdmin => "Se mine vagter",
        AssignedByAdmin => "Se vagten",
        Welcome => "Log ind",
        ShiftsOpened => "Se ledige vagter",
        Reminder48 or Reminder24 => "Se vagten",
        _ => "Åbn Vagttilmelding"
    };
}
