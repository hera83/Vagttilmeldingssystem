# Members (manager)

**Formål:** Samler brugere (`Users`) og deres profiler (`Profiles`) til administratorens visninger, og holder brugerens navn og profilens **Fulde navn** ens.
**Brug det når:** en side skal vise brugere sammen med profilstatus eller profildata, når en profil gemmes, eller når administratoren retter en bruger.
**Brug det ikke til:** ændringer, der kun rører én tabel og ikke navnet (adgangskode, e-mail-valg, oprettelse). De sker direkte i `IUserRepository`/`IProfileRepository`.
**Bruger:** `IUserRepository`, `IProfileRepository`, `IAssignmentRepository`, `IPushSubscriptionRepository`, `INotificationRepository`, `IPasswordTokenRepository` (anonymisering og dataudtræk), `IGroupRepository` (grupper), `IEventRepository` (begivenheder valgt som enkeltperson: dataudtræk og anonymisering), `TimeProvider`

## Metoder
| Metode | Beskrivelse |
|---|---|
| `GetMembersAsync()` | Alle brugere sorteret efter e-mail, hver med `HasCompleteProfile` og `Groups` (gruppernes navne og barnets navn ved hver). |
| `GetMemberAsync(Guid userId)` | Brugeren, profilen (`null`, hvis ikke udfyldt) og `Groups` (med barnets navn), eller `null`, hvis brugeren ikke findes. |
| `SaveProfileAsync(Guid userId, SaveProfileDto dto, IEnumerable<SetUserGroupDto> groups)` | Gemmer brugerens egen profil (opretter den, hvis den ikke findes) og grupper med barnets navn ved hver (præcis de valgte, step 24 og 27) og sætter brugerens navn til profilens **Fulde navn**. `NoValidGroups`, hvis ingen af grupperne findes (så gemmes intet), ellers `Saved` med profilen. |
| `UpdateMemberAsync(Guid userId, string userName, UpdateUserDto dto)` | Administratoren retter e-mail, navn, administrator og aktiv. Sætter profilens **Fulde navn** til det nye navn, hvis brugeren har en profil. `UserNameTaken`, `NotFound` eller `Updated` (med `User` og `UserNameChanged`). |
| `AnonymizeMemberAsync(Guid userId)` | GDPR: sletter profil, push-abonnementer, ventende beskeder, ubrugte links, gruppemedlemskaber og valg som enkeltperson på begivenheder, og anonymiserer brugeren ("Slettet bruger …", ingen login). Vagthistorikken bevares. Brugeren anonymiseres som sidste trin, så handlingen kan køres igen. |
| `ExportMemberAsync(Guid userId)` | Dataudtræk (GDPR art. 15): bruger, profil, e-mail-valg, grupper med barnets navn, begivenheder valgt som enkeltperson, alle tildelinger (også afmeldte), enheder med push (kun push-tjenestens værtsnavn) og de seneste 500 beskeder. Aldrig adgangskode-hash, security stamp eller push-nøgler. |
| `GetGroupOptionsAsync()` | Alle grupper (til afkrydsning i **Opret bruger**, **Ret bruger** og **Min profil**). |
| `GetUserGroupsAsync(Guid userId)` | Brugerens grupper med barnets navn ved hver (til formularerne). |
| `SetGroupsAsync(Guid userId, IEnumerable<SetUserGroupDto> groups)` | Administratoren gør brugeren til medlem af præcis disse grupper med barnets navn ved hver (tomt = mangler, så er profilen ikke udfyldt). Ukendte grupper ignoreres. |
| `DeleteMemberAsync(Guid userId)` | Sletter brugeren og profilen. `HasAssignments`, hvis brugeren har eller har haft vagter (så skal brugeren deaktiveres i stedet), ellers `Deleted` eller `NotFound`. |

## Faldgruber
- Resultatet indeholder persondata. Kun admin-sider må bruge `GetMembersAsync`, `GetMemberAsync`, `UpdateMemberAsync`, `AnonymizeMemberAsync` og `DeleteMemberAsync`. `SaveProfileAsync` og `ExportMemberAsync` bruges også af brugeren selv (altid med den indloggede brugers id).
- Grupperne er en del af profilen (step 24): en profil er først komplet med mindst én gruppe og barnets navn ved hver gruppe (step 27). `SaveProfileAsync` gemmer grupperne før profilen, så den returnerede profil har det rigtige `IsComplete`. Gruppe, profil og navn gemmes af tre repositories efter hinanden uden fælles transaktion; fejler et senere trin, kan brugeren gemme igen.
- Navn og profilnavn skifter ikke `SecurityStamp`. `UserCookieEvents` laver cookien om ved næste request, så menuen viser det nye navn.
