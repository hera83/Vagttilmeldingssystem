namespace web.Data.Models;

/// <summary>
/// En brugers medlemskab af en gruppe. En bruger kan være medlem af flere grupper, fx en forælder med børn i to klasser.
/// </summary>
public class GroupMember : EntityBase
{
    public const int ChildNameMaxLength = 200;

    public Guid GroupId { get; set; }
    public Guid UserId { get; set; }

    /// <summary>
    /// Navnet på forælderens barn i gruppen (step 27). Tom, når det mangler (fx når administratoren har tilføjet brugeren);
    /// så er profilen ikke udfyldt. To børn i samme gruppe skrives i samme felt.
    /// </summary>
    public string ChildName { get; set; } = string.Empty;
}
