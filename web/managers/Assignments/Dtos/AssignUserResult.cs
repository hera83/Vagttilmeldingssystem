namespace web.Managers.Assignments.Dtos;

public enum AssignUserResult
{
    Success,
    ShiftNotFound,
    UserNotFound,
    UserInactive,
    AlreadyAssigned,
    Full,

    /// <summary>Brugeren har en anden aktiv vagt i samme tidsrum (step 28). Administratoren kan tildele alligevel.</summary>
    Overlap
}
