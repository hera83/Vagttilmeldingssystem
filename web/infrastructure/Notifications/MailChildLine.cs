namespace web.Infrastructure.Notifications;

/// <summary>Et barn og barnets gruppe i velkomstmailen (step 27). <c>ChildName</c> er tom, hvis navnet mangler.</summary>
public record MailChildLine(string ChildName, string GroupName)
{
    /// <summary>"Anna Hansen (6A)", eller kun gruppen, hvis barnets navn mangler.</summary>
    public override string ToString() => string.IsNullOrWhiteSpace(ChildName) ? GroupName : $"{ChildName} ({GroupName})";
}
