using web.Repositories.Groups.Dtos;
using web.Repositories.Profiles.Dtos;

namespace web.Managers.Registration.Dtos;

/// <summary>En forælders oprettelse af sig selv på login-siden: konto, profil og grupper med barnets navn ved hver.</summary>
public class RegisterUserDto
{
    /// <summary>E-mailen, som også er brugernavnet.</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>Klartekst. Hashes i IUserRepository og gemmes aldrig.</summary>
    public string Password { get; set; } = string.Empty;

    /// <summary>Profilen. <see cref="SaveProfileDto.FullName"/> bliver også brugerens navn.</summary>
    public SaveProfileDto Profile { get; set; } = new();

    /// <summary>De valgte grupper med barnets navn ved hver (step 27). Mindst én skal findes.</summary>
    public List<SetUserGroupDto> Groups { get; set; } = [];
}
