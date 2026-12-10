namespace web.Repositories.Groups.Dtos;

public enum RenameGroupResult
{
    Success,
    NotFound,

    /// <summary>Der findes allerede en anden gruppe med det navn (uden forskel på store og små bogstaver).</summary>
    Taken
}
