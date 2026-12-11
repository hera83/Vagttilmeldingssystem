using web.Repositories.Profiles.Dtos;

namespace web.Managers.Members.Dtos;

/// <summary>Resultatet af SaveProfileAsync.</summary>
public class SaveMemberProfileResultDto
{
    public SaveMemberProfileStatus Status { get; set; }

    /// <summary>Profilen efter ændringen. Kun sat ved Saved.</summary>
    public ProfileDto? Profile { get; set; }
}
