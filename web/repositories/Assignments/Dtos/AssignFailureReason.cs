namespace web.Repositories.Assignments.Dtos;

public enum AssignFailureReason
{
    /// <summary>Vagten findes ikke.</summary>
    NotFound,

    /// <summary>Vagten er ikke åben (kladde), hører til en arkiveret begivenhed, er startet eller hører til en begivenhed, der ikke er til brugeren (målgruppen). Kun relevant, når OnlyOpen er sat.</summary>
    NotOpen,

    /// <summary>Brugeren har allerede en aktiv tildeling på vagten.</summary>
    AlreadyAssigned,

    /// <summary>Alle pladser er taget.</summary>
    Full,

    /// <summary>
    /// Vagten ligger i samme tidsrum som en af brugerens aktive vagter (i alle begivenheder, også tildelte kladder) eller som
    /// en anden af de valgte vagter (step 28). Vagter lige efter hinanden overlapper ikke. Springes over med AllowOverlap.
    /// </summary>
    Overlap
}
