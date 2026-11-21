# Users (repository)

**Formål:** Brugere og login: oprettelse, adgangskoder (hash med `PasswordHasher<User>`), roller (admin) og aktiv/deaktiveret.
**Brug det når:** opgaven handler om brugerkonti, login eller adgangskoder i appens egen database.
**Brug det ikke til:** forældrenes stamdata (det er `Profiles`) eller data fra eksterne systemer.
**Tabeller/filer:** `Users`

## Metoder
| Metode | Beskrivelse |
|---|---|
| `AnyAsync()` | Findes der brugere? Bruges til første administrator ved opstart. |
| `GetAllAsync()` | Alle brugere sorteret efter brugernavn. |
| `GetByIdAsync(Guid id)` | Én bruger, eller `null`. Bruges også af `UserCookieEvents` ved hvert request. |
| `GetByUserNameAsync(string userName)` | Én bruger ud fra e-mailen (uden forskel på store og små bogstaver), eller `null`. Bruges til glemt adgangskode. |
| `ValidateCredentialsAsync(string userName, string password)` | Aktiv bruger med korrekt adgangskode, ellers `null`. Sætter `LastLoginAt` og opgraderer hashet, hvis `PasswordHasher` beder om det. |
| `CreateAsync(CreateUserDto dto)` | Opretter og returnerer brugeren, eller `null`, hvis brugernavnet findes. |
| `UpdateAsync(Guid id, UpdateUserDto dto)` | Opdaterer, eller `null`. Skifter `SecurityStamp`, hvis `IsActive` ændres. |
| `ChangeUserNameAsync(Guid id, string newUserName)` | Admin ændrer brugerens e-mail (brugernavn). Returnerer `Success`, `Unchanged`, `NotFound` eller `Taken`. Skifter `SecurityStamp`, så brugeren logges ud og skal bruge den nye e-mail. |
| `SetDisplayNameAsync(Guid id, string displayName)` | Ændrer navnet. Bruges af `MemberManager`, så navnet er det samme som profilens **Fulde navn**. Skifter ikke `SecurityStamp` (`UserCookieEvents` opdaterer cookien). `false`, hvis brugeren ikke findes. |
| `SetPasswordAsync(Guid id, string newPassword)` | Admin sætter ny adgangskode. Skifter `SecurityStamp`. `false`, hvis brugeren ikke findes. |
| `ChangePasswordAsync(Guid id, string currentPassword, string newPassword)` | Brugerens egen ændring. `null`, hvis den nuværende adgangskode er forkert. Skifter `SecurityStamp`. |
| `AnonymizeAsync(Guid id)` | GDPR: brugernavn bliver `slettet-<id>@anonym.invalid`, navnet "Slettet bruger <de sidste 8 tegn af id'et>" (de første tegn i et UUIDv7 er et tidsstempel), adgangskoden ukendt, `IsActive`/`IsAdmin` false, ny `SecurityStamp`. Rækken (og dermed vagthistorikken) bevares. |
| `DeleteAsync(Guid id)` | `true`, hvis rækken fandtes. |

## Faldgruber
- Brugernavnet er brugerens e-mailadresse (projektets regel). Kolonnen har collation `NOCASE`, så sammenligning er uden forskel på store og små bogstaver.
- `PasswordHash` forlader aldrig repositoriet. `UserDto` har det ikke.
- Ændring af adgangskode eller aktiv-status skifter `SecurityStamp`, så andre sessioner logges ud ved næste request.
- Navn og admin-rolle skifter ikke `SecurityStamp`. `UserCookieEvents` laver cookien om ved næste request, når de afviger fra databasen.
- `DisplayName` og profilens `FullName` er det samme navn. Ret dem via `IMemberManager` (`SaveProfileAsync`, `UpdateMemberAsync`), ikke hver for sig.
