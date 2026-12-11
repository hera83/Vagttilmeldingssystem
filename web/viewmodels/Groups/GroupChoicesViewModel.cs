namespace web.ViewModels.Groups;

/// <summary>
/// Model til afkrydsningslisten <c>_GroupChoicesPartial</c>. Felterne sendes som <c>GroupIds</c>, og med <c>childNames</c>
/// også barnets navn ved hver gruppe som <c>ChildNames[&lt;gruppe-id&gt;]</c> (step 27).
/// </summary>
/// <param name="showMemberCount">Antal medlemmer pr. gruppe vises kun for administratoren (ikke på Min profil og Opret bruger).</param>
/// <param name="required">Mindst én gruppe skal vælges (stjerne ved overskriften).</param>
/// <param name="childNames">Barnets navn pr. gruppe. null: ingen felter til barnets navn (fx målgruppen på en begivenhed).</param>
/// <param name="childRequired">Barnets navn er påkrævet (forælderen selv); valgfrit for administratoren.</param>
public class GroupChoicesViewModel(
    List<GroupOptionViewModel> options,
    IReadOnlyCollection<Guid> selectedIds,
    bool showMemberCount = true,
    bool required = false,
    IReadOnlyDictionary<Guid, string?>? childNames = null,
    bool childRequired = false)
{
    public List<GroupOptionViewModel> Options { get; } = options;
    public IReadOnlyCollection<Guid> SelectedIds { get; } = selectedIds;
    public bool ShowMemberCount { get; } = showMemberCount;
    public bool Required { get; } = required;
    public IReadOnlyDictionary<Guid, string?>? ChildNames { get; } = childNames;
    public bool ChildRequired { get; } = childRequired;

    public bool WithChildNames => ChildNames is not null;
}
