# Groups (manager)

**Formål:** Administratorens side til en gruppes medlemmer: hvem der er med, og hvem der kan tilføjes.
**Brug det når:** opgaven kombinerer grupper og brugere (medlemsoversigt, tilføj flere ad gangen).
**Brug det ikke til:** at oprette, omdøbe eller slette grupper (det er `IGroupRepository`) eller til brugernes valg af grupper (det er `IMemberManager`).
**Bruger:** `IGroupRepository`, `IUserRepository`

## Metoder
| Metode | Beskrivelse |
|---|---|
| `GetMembersOverviewAsync(Guid groupId, string? search)` | Gruppen, medlemmerne og de brugere, der kan tilføjes: aktive, ikke allerede medlem, og matcher søgningen i navn eller e-mail. Højst 100 kandidater (`CandidateTotal` er det samlede antal). `null`, hvis gruppen ikke findes. |
| `AddMembersAsync(Guid groupId, IReadOnlyCollection<Guid> userIds)` | Tilføjer flere brugere ad gangen. Kun aktive brugere, der findes og ikke allerede er medlem, tilføjes. `GroupFound` er `false`, hvis gruppen ikke findes. |

## Faldgruber
- Deaktiverede brugere kan ikke tilføjes, men en deaktiveret bruger, der allerede er medlem, bliver stående og vises som deaktiveret.
