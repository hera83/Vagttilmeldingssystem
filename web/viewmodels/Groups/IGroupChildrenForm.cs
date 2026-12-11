namespace web.ViewModels.Groups;

/// <summary>
/// En formular med afkrydsning af grupper (<c>GroupIds</c>) og barnets navn ved hver gruppe (<c>ChildNames[&lt;gruppe-id&gt;]</c>, step 27):
/// Min profil, Opret bruger på login-siden og administratorens Opret bruger og Ret bruger.
/// </summary>
public interface IGroupChildrenForm
{
    List<Guid> GroupIds { get; }

    /// <summary>Barnets navn pr. gruppe. Navne ved grupper, der ikke er afkrydset, ignoreres.</summary>
    Dictionary<Guid, string?> ChildNames { get; }
}
