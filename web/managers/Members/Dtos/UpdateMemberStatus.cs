namespace web.Managers.Members.Dtos;

public enum UpdateMemberStatus
{
    Updated,
    NotFound,

    /// <summary>En anden bruger har allerede e-mailen (uden forskel på store og små bogstaver).</summary>
    UserNameTaken
}
