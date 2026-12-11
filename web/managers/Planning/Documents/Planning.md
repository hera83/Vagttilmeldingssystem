# Planning (manager)

**Formål:** Administratorens planlægning: begivenheder med deres vagter og reglerne, der går på tværs af dem (vagten skal ligge i begivenhedens periode, en begivenhed med vagter kan ikke slettes).
**Brug det når:** en admin-side skal vise eller ændre vagter i sammenhæng med begivenheden.
**Brug det ikke til:** visning for forældre (kladder må aldrig nå dem) eller tildelinger.
**Bruger:** `IEventRepository`, `IShiftRepository`, `IAssignmentRepository`, `IProfileRepository` (deltagerlisten), `IGroupRepository` (valglisterne til målgruppen og deltagerlistens børn og grupper) og `IUserRepository` (valglisterne til målgruppen), `IShiftUpdatesNotifier`, `NotificationSignal`

## Metoder
| Metode | Beskrivelse |
|---|---|
| `GetEventAsync(Guid eventId)` | Begivenheden, eller `null`. |
| `GetParticipantsAsync(Guid eventId)` | Deltagerlisten: aktive tildelinger i begivenheden med profilens stamdata (navn, telefon, e-mail, trøjestørrelse og billetter) og forælderens børn med gruppe (`Children`, kolonnen **Børn (gruppe)**, step 27): er begivenheden kun til udvalgte grupper, kun børnene i de grupper; er den til alle, eller er forælderen valgt enkeltvis uden en af grupperne, alle børnene. Sorteret efter vagtens start. `null`, hvis begivenheden ikke findes. **Kun admin** (persondata). |
| `SearchEventsAsync(EventSearchDto search)` | Begivenhederne fra søgningen med antal kladder og åbne vagter pr. begivenhed og, ved udvalgte, navnene på grupperne og brugerne (`Audience`, `null` = alle). |
| `GetAudienceOptionsAsync()` | Alle grupper og alle aktive brugere (sorteret efter navn) til afkrydsning af målgruppen i formularerne Opret og Ret begivenhed. |
| `CreateEventAsync(CreateEventDto dto)` | Opretter begivenheden med målgruppen (`Everyone` eller `Selected` med `GroupIds` og `UserIds`). Ingen realtid: en ny begivenhed har ingen vagter. |
| `UpdateEventAsync(Guid eventId, UpdateEventDto dto)` | Retter begivenheden og målgruppen, eller `null`. Skifter **hvem der må se begivenheden** (før og efter sammenlignes som sæt af brugere), mens der er åbne vagter, får åbne sider besked via `IShiftUpdatesNotifier` (modtagere: både de gamle og de nye). Ingen ny push eller e-mail. |
| `OpenShiftsAsync(Guid eventId, IReadOnlyCollection<Guid> shiftIds, Guid openedByUserId)` | **Frigivelsen.** `EventNotFound`, `EventArchived` eller `Success` med de vagter, der blev åbnet nu. Tom liste, hvis de allerede var åbne. Forhåndstildelinger bevares, og kun de resterende pladser bliver ledige. |
| `GetEventOverviewAsync(Guid eventId, ShiftStatus? statusFilter)` | Begivenheden med vagterne (evt. kun én status), antal kladder/åbne, antal besatte pladser pr. vagt og målgruppens navne (`Audience`). `null`, hvis den ikke findes. |
| `GetShiftEditorAsync(Guid shiftId)` | Vagten og dens begivenhed (til ret-formularen). |
| `CreateShiftAsync(Guid eventId, CreateShiftDto dto)` | `Success`, `EventNotFound` eller `OutsideEventPeriod`. Vagten bliver altid en kladde. |
| `UpdateShiftAsync(Guid shiftId, UpdateShiftDto dto)` | `Success`, `ShiftNotFound`, `OutsideEventPeriod` eller `CapacityBelowTaken`. |
| `DeleteShiftAsync(Guid shiftId)` | `Success`, `ShiftNotFound` eller `ShiftHasAssignments`. |
| `DeleteEventAsync(Guid eventId)` | `Success`, `EventNotFound` eller `EventHasShifts` (så skal den arkiveres i stedet). |

## Faldgruber
- Periodetjekket bruger vagtens startdato i dansk tid. En vagt må gerne slutte efter midnat på sidste dag.
- Alt her viser kladder. Kun admin-sider må bruge manageren.
- Målgruppen styrer kun, hvem der kan **se og tilmelde sig** åbne vagter. Admins ser og tildeler altid, og tildelte vagter vises under **Mine vagter**, også når brugeren ikke er i målgruppen.
