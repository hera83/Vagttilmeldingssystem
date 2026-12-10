namespace web.ViewModels.Groups;

public class GroupListItemViewModel
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int MemberCount { get; set; }
    public int EventCount { get; set; }
}
