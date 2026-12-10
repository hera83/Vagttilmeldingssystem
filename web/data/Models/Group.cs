namespace web.Data.Models;

/// <summary>En gruppe af brugere, fx en klasse som "6A". Medlemmerne står i <see cref="GroupMember"/>.</summary>
public class Group : EntityBase
{
    public string Name { get; set; } = string.Empty;
}
