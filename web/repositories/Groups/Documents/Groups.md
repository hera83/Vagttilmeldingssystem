# Groups (repository)

**Formål:** Grupper af brugere, fx klasserne **6A** og **9B**, og hvem der er medlem af dem. En bruger kan være i flere grupper (fx en forælder med børn i to klasser). Brugerne vælger også selv deres grupper på **Min profil** (step 24) og skriver barnets navn ved hver gruppe (`GroupMembers.ChildName`, step 27). En profil er først komplet med mindst én gruppe og et barn ved hver.
**Brug det når:** opgaven handler om at oprette, omdøbe eller slette grupper, eller om at se, tilføje og fjerne medlemmer.
**Brug det ikke til:** brugerne selv (det er `Users`) eller hvem der kan se en begivenhed (det er `Events`).
**Tabeller/filer:** `Groups` (`Name` unik uden forskel på store og små bogstaver), `GroupMembers` (unik `GroupId` + `UserId`, `ChildName` højst 200 tegn, FK `Cascade` til både `Groups` og `Users`)

## Metoder
| Metode | Beskrivelse |
|---|---|
| `GetAllAsync()` | Alle grupper sorteret efter navn, med antal medlemmer og antal begivenheder, gruppen er valgt på (`EventCount`). |
| `GetByIdAsync(Guid id)` | Én gruppe med antal medlemmer og begivenheder, eller `null`. |
| `CreateAsync(CreateGroupDto dto)` | Opretter og returnerer gruppen, eller `null`, hvis navnet findes. |
| `RenameAsync(Guid id, string name)` | Returnerer `Success`, `NotFound` eller `Taken` (et andet navn findes). At skifte mellem store og små bogstaver i samme navn er tilladt. |
| `DeleteAsync(Guid id)` | Sletter gruppen og dens medlemskaber (ikke brugerne). `false`, hvis den ikke findes. |
| `GetMembersAsync(Guid groupId)` | Medlemmerne sorteret efter navn med barnets navn (også deaktiverede, markeret med `IsActive`). |
| `AddMembersAsync(Guid groupId, IEnumerable<Guid> userIds)` | Tilføjer de brugere, der findes og ikke allerede er medlemmer, uden barnets navn. Returnerer antal tilføjede. |
| `RemoveMemberAsync(Guid groupId, Guid userId)` | Fjerner medlemskabet. `false`, hvis brugeren ikke var medlem. |
| `GetMembershipsAsync()` | Alle medlemskaber med gruppenavn og barnets navn (til brugerlisten). |
| `GetMembershipsForUserAsync(Guid userId)` | Én brugers medlemskaber med barnets navn. |
| `GetMembershipsForUsersAsync(IEnumerable<Guid> userIds)` | Medlemskaberne for flere brugere (kolonnen **Børn (gruppe)** i deltagerlisten). Kun til admin. |
| `SetUserGroupsAsync(Guid userId, IEnumerable<SetUserGroupDto> groups)` | Gør brugeren til medlem af præcis disse grupper med barnets navn ved hver (trimmes, højst 200 tegn; tomt = mangler). Eksisterende medlemskaber får det nye navn. Ukendte grupper ignoreres. |
| `DeleteMembershipsForUserAsync(Guid userId)` | Fjerner alle brugerens medlemskaber (anonymisering). |

## Faldgruber
- Et medlemskab uden barnets navn (fx tilføjet af administratoren med `AddMembersAsync`) gør profilen ufuldstændig, indtil forælderen skriver navnet på **Min profil**.
- Gruppenavnet er højst 50 tegn og sammenlignes uden forskel på store og små bogstaver (`NOCASE`), som brugernavnene.
- Medlemskaberne slettes af databasens `Cascade`, når en gruppe eller bruger slettes. En bruger med vagter kan ikke slettes, men anonymiseres, og så fjerner `MemberManager` medlemskaberne.
- `AddMembersAsync` og `SetUserGroupsAsync` prøver én gang til, hvis det unikke index slår til, fordi en anden administrator nåede først.
- Sletning af en gruppe fjerner den også fra begivenhedernes målgruppe (`EventGroups`, `Cascade`). En begivenhed, der kun var til udvalgte, bliver ikke til alle, men kan så kun ses af dem, der stadig er valgt.
