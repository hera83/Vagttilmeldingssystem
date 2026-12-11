using web.Managers.AccountRecovery.Dtos;
using web.Managers.Registration.Dtos;
using web.ViewModels.Groups;
using web.ViewModels.Profile;

namespace web.ViewModels.Account;

public static class AccountViewModelMapper
{
    /// <summary>Forklaring til brugeren, når linket ikke kan bruges, eller null.</summary>
    public static string? ToLinkProblem(this PasswordLinkStatus status) => status switch
    {
        PasswordLinkStatus.Valid => null,
        PasswordLinkStatus.Expired => "Linket er udløbet.",
        PasswordLinkStatus.Used => "Linket er allerede brugt.",
        _ => "Linket er ugyldigt."
    };

    public static RegisterUserDto ToRegisterUserDto(this RegisterAccountViewModel model) => new()
    {
        UserName = model.Email.Trim(),
        Password = model.Password,
        Profile = model.ToSaveProfileDto(),
        Groups = model.ToSetUserGroupDtos()
    };
}
