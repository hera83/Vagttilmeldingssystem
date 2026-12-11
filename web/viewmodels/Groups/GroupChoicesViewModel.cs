namespace web.ViewModels.Groups;

/// <summary>Model til afkrydsningslisten <c>_GroupChoicesPartial</c>. Felterne sendes som <c>GroupIds</c>.</summary>
/// <param name="showMemberCount">Antal medlemmer pr. gruppe vises kun for administratoren (ikke på Min profil og Opret bruger).</param>
/// <param name="required">Mindst én gruppe skal vælges (stjerne ved overskriften).</param>
public class GroupChoicesViewModel(List<GroupOptionViewModel> options, IReadOnlyCollection<Guid> selectedIds, bool showMemberCount = true, bool required = false)
{
    public List<GroupOptionViewModel> Options { get; } = options;
    public IReadOnlyCollection<Guid> SelectedIds { get; } = selectedIds;
    public bool ShowMemberCount { get; } = showMemberCount;
    public bool Required { get; } = required;
}
