# Events (repository)

**Formål:** Begivenheder (fx "Skolefest" eller "Arbejdslørdag") med navn, beskrivelse, sted og en periode i hele datoer.
**Brug det når:** opgaven handler om at oprette, rette, finde eller arkivere begivenheder.
**Brug det ikke til:** vagter (det er `Shifts`) eller frigivelse (sker på vagterne).
**Tabeller/filer:** `Events` (`CHECK`: `EndDate >= StartDate`, `Audience` = `Everyone`/`Selected`), `EventGroups` og `EventUsers` (målgruppen ved `Selected`; unikke par, FK cascade til begivenheden og til gruppen/brugeren)

## Metoder
| Metode | Beskrivelse |
|---|---|
| `SearchAsync(EventSearchDto search)` | Aktive eller arkiverede begivenheder, evt. filtreret på tekst i navn eller sted. Aktive sorteres med de næste først, arkiverede med de nyeste først. |
| `GetCountsAsync()` | Antal aktive og arkiverede (til fanerne). |
| `GetByIdAsync(Guid id)` | Én begivenhed, eller `null`. Kun til admin: den filtrerer ikke på arkiveret. |
| `CreateAsync(CreateEventDto dto)` | Opretter og returnerer begivenheden med målgruppen (`Audience`, `GroupIds`, `UserIds`) i samme `SaveChanges`. Det udløser ingen frigivelse eller beskeder. |
| `UpdateAsync(Guid id, UpdateEventDto dto)` | Opdaterer, også målgruppen (kun ændrede rækker i `EventGroups`/`EventUsers`), eller `null`. Ved `Everyone` slettes alle valg. Ukendte gruppe- og bruger-id'er ignoreres. |
| `GetAudienceAsync(Guid id)` | Målgruppen med valgte gruppe- og bruger-id'er (formularen Ret begivenhed), eller `null`. |
| `GetAudienceUserIdsAsync(Guid id)` | Alle brugere, der må se begivenheden (gruppernes medlemmer og de valgte enkeltbrugere, uden dubletter). **`null` = alle brugere.** Bruges til beskeder (push, e-mail, realtid). |
| `GetAudienceSummariesAsync(IReadOnlyCollection<Guid> eventIds)` | Navne på valgte grupper og brugere for begivenheder med `Selected` (visning). |
| `GetSelectedEventNamesForUserAsync(Guid userId)` | Begivenheder, brugeren er valgt til som enkeltperson (dataudtræk). |
| `DeleteUserSelectionsAsync(Guid userId)` | Fjerner brugeren som enkeltvalgt overalt (anonymisering). |
| `SetArchivedAsync(Guid id, bool archived)` | Arkiverer eller genåbner. `false`, hvis den ikke findes. |
| `GetUpcomingAsync(DateOnly fromDate, int take)` | Ikke-arkiverede begivenheder, der ikke er slut før `fromDate`, de næste først (dashboardet). |
| `DeleteAsync(Guid id)` | Sletter. `true`, hvis den fandtes. |

## Faldgruber
- Datoerne er `DateOnly` uden tidszone (en hel dag i Danmark). Klokkeslæt hører til vagterne.
- Tekstsøgningen bruger SQLite `LIKE`, som kun ser bort fra store/små bogstaver for a–z, ikke for æ/ø/å.
- Arkiverede begivenheder skal også skjules for brugere, når vagterne vises (step 07).
- **Målgruppen styrer kun synligheden på åbne vagter** (Ledige vagter, tilmelding og beskeder), ikke admin-visninger, tildelinger eller Mine vagter. Forespørgslerne læser den med `WebDbContext.EventsVisibleTo(userId)` (se `ShiftRepository.GetOpenAsync` og `AssignmentRepository.CreateManyAsync`).
- `Selected` uden grupper og brugere er gyldigt i databasen, men så er begivenheden usynlig for alle brugere. Formularen kræver mindst ét valg.
- Slettes en gruppe eller bruger, forsvinder valget (FK cascade), men begivenheden bliver stående som `Selected`. Den bliver aldrig til `Everyone` af sig selv.
