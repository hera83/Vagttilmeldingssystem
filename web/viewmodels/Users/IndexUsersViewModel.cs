namespace web.ViewModels.Users;

public class IndexUsersViewModel
{
    public List<UserListItemViewModel> Users { get; set; } = [];

    public RegistrationPanelViewModel Registration { get; set; } = new();
}
