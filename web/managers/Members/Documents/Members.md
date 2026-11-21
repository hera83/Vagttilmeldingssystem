# Members (manager)

**Formål:** Samler brugere (`Users`) og deres profiler (`Profiles`) til administratorens visninger, og holder brugerens navn og profilens **Fulde navn** ens.
**Brug det når:** en side skal vise brugere sammen med profilstatus eller profildata, når en profil gemmes, eller når administratoren retter en bruger.
**Brug det ikke til:** ændringer, der kun rører én tabel og ikke navnet (adgangskode, e-mail-valg, oprettelse). De sker direkte i `IUserRepository`/`IProfileRepository`.
**Bruger:** `IUserRepository`, `IProfileRepository`, `IAssignmentRepository`, `IPushSubscriptionRepository`, `INotificationRepository`, `IPasswordTokenRepository` (anonymisering og dataudtræk), `TimeProvider`

## Metoder
| Metode | Beskrivelse |
|---|---|
| `GetMembersAsync()` | Alle brugere sorteret efter e-mail, hver med `HasCompleteProfile`. |
| `GetMemberAsync(Guid userId)` | Brugeren og profilen (`null`, hvis ikke udfyldt), eller `null`, hvis brugeren ikke findes. |
| `SaveProfileAsync(Guid userId, SaveProfileDto dto)` | Gemmer brugerens egen profil (opretter den, hvis den ikke findes) og sætter brugerens navn til profilens **Fulde navn**. |
| `UpdateMemberAsync(Guid userId, string userName, UpdateUserDto dto)` | Administratoren retter e-mail, navn, administrator og aktiv. Sætter profilens **Fulde navn** til det nye navn, hvis brugeren har en profil. `UserNameTaken`, `NotFound` eller `Updated` (med `User` og `UserNameChanged`). |
| `AnonymizeMemberAsync(Guid userId)` | GDPR: sletter profil, push-abonnementer, ventende beskeder og ubrugte links, og anonymiserer brugeren ("Slettet bruger …", ingen login). Vagthistorikken bevares. Brugeren anonymiseres som sidste trin, så handlingen kan køres igen. |
| `ExportMemberAsync(Guid userId)` | Dataudtræk (GDPR art. 15): bruger, profil, e-mail-valg, alle tildelinger (også afmeldte), enheder med push (kun push-tjenestens værtsnavn) og de seneste 500 beskeder. Aldrig adgangskode-hash, security stamp eller push-nøgler. |
| `DeleteMemberAsync(Guid userId)` | Sletter brugeren og profilen. `HasAssignments`, hvis brugeren har eller har haft vagter (så skal brugeren deaktiveres i stedet), ellers `Deleted` eller `NotFound`. |

## Faldgruber
- Resultatet indeholder persondata. Kun admin-sider må bruge `GetMembersAsync`, `GetMemberAsync`, `UpdateMemberAsync`, `AnonymizeMemberAsync` og `DeleteMemberAsync`. `SaveProfileAsync` og `ExportMemberAsync` bruges også af brugeren selv (altid med den indloggede brugers id).
- Navn og profilnavn skifter ikke `SecurityStamp`. `UserCookieEvents` laver cookien om ved næste request, så menuen viser det nye navn.
