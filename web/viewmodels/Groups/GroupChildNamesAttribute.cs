using System.ComponentModel.DataAnnotations;
using web.Data.Models;

namespace web.ViewModels.Groups;

/// <summary>
/// Validerer barnets navn ved hver afkrydset gruppe i en <see cref="IGroupChildrenForm"/> (sættes på <c>ChildNames</c>).
/// Fejlen lægges på <c>ChildNames[&lt;gruppe-id&gt;]</c> for hver gruppe, så feltet markeres; teksten med gruppens navn
/// skriver <c>_GroupChoicesPartial</c>. Kører sammen med de andre felters validering (ikke først bagefter som IValidatableObject).
/// </summary>
/// <param name="required">Påkrævet for forælderen selv. For administratoren er navnet valgfrit (kun længden tjekkes).</param>
[AttributeUsage(AttributeTargets.Property)]
public class GroupChildNamesAttribute(bool required) : ValidationAttribute
{
    public const string MissingMessage = "Skriv barnets navn ved hver gruppe, du har valgt.";
    public static readonly string TooLongMessage = $"Barnets navn må højst være {GroupMember.ChildNameMaxLength} tegn.";

    public bool Required { get; } = required;

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (validationContext.ObjectInstance is not IGroupChildrenForm form)
        {
            return ValidationResult.Success;
        }

        var tooLong = new List<string>();
        var missing = new List<string>();
        foreach (var groupId in form.GroupIds.Distinct())
        {
            var name = form.ChildNames.GetValueOrDefault(groupId)?.Trim() ?? string.Empty;
            if (name.Length > GroupMember.ChildNameMaxLength)
            {
                tooLong.Add($"[{groupId}]");
            }
            else if (Required && name.Length == 0)
            {
                missing.Add($"[{groupId}]");
            }
        }

        // "[<id>]" bliver til nøglen ChildNames[<id>] i ModelState. Er der begge slags fejl, vises de for lange først.
        if (tooLong.Count > 0)
        {
            return new ValidationResult(TooLongMessage, tooLong);
        }

        return missing.Count > 0 ? new ValidationResult(MissingMessage, missing) : ValidationResult.Success;
    }
}
