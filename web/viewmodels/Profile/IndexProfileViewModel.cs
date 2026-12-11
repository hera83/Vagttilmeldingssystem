namespace web.ViewModels.Profile;

/// <summary>Min profil. Felterne og valideringen står i <see cref="ProfileFormViewModel"/>.</summary>
public class IndexProfileViewModel : ProfileFormViewModel
{
    /// <summary>Kun til visning: brugerens e-mail (brugernavnet). Kan kun ændres af en administrator.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Kun til visning.</summary>
    public bool IsComplete { get; set; }

    /// <summary>Kun til visning: grupper, brugeren er medlem af uden barnets navn (fx tilføjet af administratoren, step 27).</summary>
    public List<string> GroupsMissingChild { get; set; } = [];

    /// <summary>Kun visning: e-mail-beskeder slået til (gemmes via NotificationsProfileViewModel).</summary>
    public bool EmailNotifications { get; set; } = true;
}
