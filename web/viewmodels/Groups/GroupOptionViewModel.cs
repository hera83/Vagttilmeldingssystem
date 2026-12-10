namespace web.ViewModels.Groups;

/// <summary>En gruppe, der kan afkrydses i en formular (brugere og, i step 23, begivenheder).</summary>
public class GroupOptionViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int MemberCount { get; set; }
}
