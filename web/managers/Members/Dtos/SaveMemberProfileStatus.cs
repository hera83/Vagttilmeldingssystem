namespace web.Managers.Members.Dtos;

public enum SaveMemberProfileStatus
{
    Saved,

    /// <summary>Ingen af de valgte grupper findes (fx slettet imens). Intet er gemt.</summary>
    NoValidGroups
}
