namespace web.ViewModels.Groups;

/// <summary>Model til afkrydsningslisten <c>_GroupChoicesPartial</c>. Felterne sendes som <c>GroupIds</c>.</summary>
public class GroupChoicesViewModel(List<GroupOptionViewModel> options, IReadOnlyCollection<Guid> selectedIds)
{
    public List<GroupOptionViewModel> Options { get; } = options;
    public IReadOnlyCollection<Guid> SelectedIds { get; } = selectedIds;
}
