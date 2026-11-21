using web.Repositories.Users.Dtos;

namespace web.Managers.Members.Dtos;

/// <summary>Resultatet af UpdateMemberAsync.</summary>
public class UpdateMemberResultDto
{
    public UpdateMemberStatus Status { get; set; }

    /// <summary>Brugeren efter ændringen. Kun sat ved Updated.</summary>
    public UserDto? User { get; set; }

    /// <summary>E-mailen (brugernavnet) er ændret. Så er SecurityStamp skiftet, og brugeren skal logge ind med den nye e-mail.</summary>
    public bool UserNameChanged { get; set; }
}
