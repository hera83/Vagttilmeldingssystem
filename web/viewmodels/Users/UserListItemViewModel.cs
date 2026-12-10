namespace web.ViewModels.Users;

public class UserListItemViewModel
{
    public Guid Id { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IsAdmin { get; set; }
    public bool IsActive { get; set; }
    public bool HasCompleteProfile { get; set; }
    public string LastLoginText { get; set; } = string.Empty;
    public bool IsCurrentUser { get; set; }

    /// <summary>Grupperne, brugeren er medlem af (sorteret efter navn).</summary>
    public List<UserGroupTagViewModel> Groups { get; set; } = [];

    /// <summary>Har aldrig logget ind: så vises Send invitation.</summary>
    public bool NeverLoggedIn { get; set; }
}
