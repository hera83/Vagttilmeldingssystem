namespace web.Managers.Registration.Dtos;

public enum RegisterStatus
{
    Success,

    /// <summary>Der er ikke åbent for selvoprettelse. Intet er oprettet.</summary>
    Closed,

    /// <summary>Der findes allerede en bruger med e-mailen. Intet er oprettet.</summary>
    UserNameTaken,

    /// <summary>Ingen af de valgte grupper findes. Intet er oprettet.</summary>
    NoValidGroups
}
