using web.Repositories.Users.Dtos;

namespace web.Managers.Registration.Dtos;

public class RegisterResultDto
{
    public RegisterStatus Status { get; set; }

    /// <summary>Den nye bruger, når <see cref="Status"/> er <see cref="RegisterStatus.Success"/>, ellers null.</summary>
    public UserDto? User { get; set; }
}
