namespace web.Infrastructure.Authentication;

/// <summary>
/// Kravene til nye adgangskoder. Eneste krav er længden (brugerens beslutning i step 21): ingen krav om store og små bogstaver,
/// tal eller tegn. Bruges af alle formularer, hvor der vælges en adgangskode, og af hjælpeteksterne i views.
/// </summary>
public static class PasswordRules
{
    public const int MinimumLength = 6;

    public const int MaximumLength = 200;
}
