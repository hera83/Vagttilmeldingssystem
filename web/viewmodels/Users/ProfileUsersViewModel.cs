namespace web.ViewModels.Users;

/// <summary>Administratorens skrivebeskyttede visning af en brugers profil.</summary>
public class ProfileUsersViewModel
{
    public Guid Id { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool HasProfile { get; set; }

    /// <summary>Den indloggede administrator selv (kan ikke anonymiseres).</summary>
    public bool IsCurrentUser { get; set; }
    public bool IsComplete { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string ShirtSize { get; set; } = string.Empty;
    public int DrinkTickets { get; set; }
    public int TivoliSheets { get; set; }
    public string UpdatedText { get; set; } = string.Empty;

    /// <summary>Grupperne, brugeren er medlem af (sorteret efter navn).</summary>
    public List<UserGroupTagViewModel> Groups { get; set; } = [];

    /// <summary>Børnene med gruppe, fx "Anna Hansen (6A)" eller "6B (barnets navn mangler)" (step 27). Samme rækkefølge som Groups.</summary>
    public List<string> Children { get; set; } = [];
}
