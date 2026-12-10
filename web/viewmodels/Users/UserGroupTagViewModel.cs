namespace web.ViewModels.Users;

/// <summary>En gruppe, som en bruger er medlem af (vises som et mærke i brugerlisten og på profilen).</summary>
public class UserGroupTagViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
