# Profiles (repository)

**Formål:** Forældrenes stamdata: fulde navn, adresse, telefon og trøjestørrelse. Væskebilletter og tivolibilletter er fjernet (step 33). 1:1 med `Users`. Klassen er erstattet af grupper (step 24), og barnets navn står ved hver gruppe (step 27): begge dele ligger i `GroupMembers` (repository `Groups`), men tæller med, når det afgøres, om profilen er komplet.
**Brug det når:** opgaven skal læse eller gemme en brugers stamdata, eller vide om profilen er komplet (forudsætning for tilmelding, krav K02).
**Brug det ikke til:** login, e-mail eller roller (det er `Users`). E-mailen er brugernavnet og står ikke i profilen.
**Tabeller/filer:** `Profiles` (slettes sammen med brugeren, cascade). Læser `GroupMembers` (kun til **komplet**).

## Metoder
| Metode | Beskrivelse |
|---|---|
| `GetByUserIdAsync(Guid userId)` | Profilen, eller `null`, hvis brugeren ikke har udfyldt den endnu. |
| `IsCompleteAsync(Guid userId)` | `true`, hvis profilen findes, alle påkrævede felter er udfyldt, brugeren er medlem af mindst én gruppe, og hver gruppe har barnets navn. Bruges til at spærre tilmelding. |
| `GetCompleteUserIdsAsync()` | Id'er på alle brugere med komplet profil (til lister). |
| `SaveAsync(Guid userId, SaveProfileDto dto)` | Opretter eller opdaterer brugerens profil og returnerer den (hentet igen, så `IsComplete` er rigtig). Rører ikke `EmailNotifications` og ikke grupperne (dem gemmer `IMemberManager.SaveProfileAsync`). |
| `SetFullNameAsync(Guid userId, string fullName)` | Sætter **Fulde navn**, når administratoren retter brugerens navn (via `MemberManager.UpdateMemberAsync`). Opretter ingen profil. `false`, hvis der ingen profil er. |
| `SetEmailNotificationsAsync(Guid userId, bool enabled)` | Slår e-mail-beskeder (frigivelser, bekræftelser, påmindelser) til/fra. Opretter en tom profil, hvis der ingen er. |
| `GetEmailNotificationsAsync(Guid userId)` | Er e-mail-beskeder slået til? `true` uden profil (standard). |
| `DeleteAsync(Guid userId)` | Sletter profilen (anonymisering). |
| `GetByUserIdsAsync(IEnumerable<Guid> userIds)` | Profilerne for flere brugere (deltagerlisten). **Kun til admin.** |
| `GetEmailOptOutUserIdsAsync()` | Brugere, der har slået e-mail-beskeder fra. |

## Faldgruber
- "Komplet" afgøres ét sted: `ProfileMapper.IsCompleteExpression` (og samme betingelse i `ToDtoExpression`). Ret begge, hvis felterne ændres. Begge tager `GroupMembers` som parameter, fordi en komplet profil kræver mindst én gruppe (step 24) og barnets navn ved hver gruppe (step 27). Der er derfor ingen `ToDto(this Profile)` i hukommelsen.
- Fjernes en bruger fra sin sidste gruppe (af administratoren eller ved sletning af gruppen), er profilen ikke længere komplet, og brugeren kan ikke tilmelde sig, før en gruppe er valgt på **Min profil**. Det samme gælder, når administratoren tilføjer brugeren til en gruppe uden barnets navn: brugeren skal skrive navnet på **Min profil**.
- `ShirtSize` skal være en af værdierne i `ShirtSizes.All` (S, M, L, XL, 2XL, 3XL, 4XL, 5XL, step 33). Fjernes en størrelse, så ret de gemte profiler i samme migration (som XS → S og XXL → 2XL i `RemoveTicketsFromProfiles`), ellers kan brugeren ikke gemme profilen uden at vælge igen.
- Persondata: profiler må kun vises for ejeren og for administratorer.
- `FullName` er det samme navn som brugerens `DisplayName`. Gem profilen via `IMemberManager.SaveProfileAsync`, så kontoens navn følger med. Har profilen intet navn endnu, viser **Min profil** kontoens navn (fra invitationen).
