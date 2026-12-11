# Enrollment (manager)

**Formål:** Forældrenes egen tilmelding: de åbne vagter med ledige pladser, den samlede tilmelding (multivalg, alt eller intet) og forsidens overblik.
**Brug det når:** en side for brugerne skal vise ledige vagter eller tilmelde brugeren.
**Brug det ikke til:** admin-tildeling (det er `Assignments`-manageren) eller admin-visninger af kladder.
**Bruger:** `IShiftRepository`, `IAssignmentRepository`, `IProfileRepository`

## Metoder
| Metode | Beskrivelse |
|---|---|
| `GetAvailableAsync(Guid userId)` | Åbne vagter i ikke-arkiverede begivenheder, der ikke er startet og er til brugeren (målgruppen: alle, eller brugeren er valgt eller i en valgt gruppe), med `Taken`, `Free`, `IsMine` og `OverlapsWith` (brugerens egen vagt i samme tidsrum i en hvilken som helst begivenhed, også tildelte kladder, step 28; `CanSelect` = ikke egen, ikke fuld og intet overlap), plus om profilen er komplet. Aldrig kladder. |
| `EnrollAsync(Guid userId, IReadOnlyCollection<Guid> shiftIds)` | `NothingSelected`, `ProfileIncomplete` (serveren håndhæver K02), `Conflict` (med fejl pr. vagt; også når en vagt hører til en begivenhed, der ikke er til brugeren, eller ligger i samme tidsrum som en af brugerens vagter eller en anden af de valgte (`Overlap`); ingen oprettet) eller `Success`. Går gennem bookingkernen med `OnlyOpen = true` og `Source = Self`. |
| `GetHomeAsync(Guid userId)` | Profilstatus, næste vagt, antal kommende vagter og antal åbne vagter, brugeren kan vælge (`CanSelect`: ledige pladser og intet overlap). |

## Faldgruber
- Fejl kan pege på vagter, brugeren ikke må se (fx en kladdes eller en skjult begivenheds vagt-id i en manipuleret POST). Vis kun titler på vagter, der står i `GetAvailableAsync`. Ellers vises en generel tekst.
- `OverlapsWith` peger altid på en af brugerens egne vagter, som brugeren selv kan se under **Mine vagter**, så teksten må gerne vises.
- Tallene fra `GetAvailableAsync` er kun til visning. Kun bookingkernen afgør, om der er plads.
