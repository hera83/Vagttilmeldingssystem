# Registration (manager)

**Formål:** Forældres oprettelse af sig selv på login-siden (step 25) og administratorens åbning og lukning af den.
**Brug det når:** login-siden skal vide, om der er åbent, siden **Opret bruger** (`/Account/Register`) skal oprette en bruger, eller panelet på **Brugere** skal vise eller ændre status.
**Brug det ikke til:** administratorens oprettelse af brugere under **Brugere** → **Opret bruger** (den går direkte til `IUserRepository`/`IAccountRecoveryManager` og `IMemberManager.SetGroupsAsync`), eller ændring af en eksisterende profil (det er `IMemberManager.SaveProfileAsync`).
**Bruger:** `ISettingRepository`, `IUserRepository`, `IProfileRepository`, `IGroupRepository`

## Metoder
| Metode | Beskrivelse |
|---|---|
| `IsOpenAsync()` | `true`, hvis forældre kan oprette sig selv. Lukket som standard. |
| `GetStatusAsync()` | `IsOpen`, `ChangedAt` (UTC eller `null`) og `GroupCount` til panelet på **Brugere**. |
| `SetOpenAsync(bool open)` | Åbner eller lukker og returnerer den nye status. |
| `GetGroupOptionsAsync()` | Alle grupper til afkrydsningen i formularen. |
| `RegisterAsync(RegisterUserDto dto)` | Tjekker, at der er åbent, og at mindst én af de valgte grupper findes (ukendte ignoreres). Opretter derefter en aktiv bruger uden admin-rettighed (navn = profilens **Fulde navn**), sætter grupperne og gemmer profilen. `Closed`, `NoValidGroups` eller `UserNameTaken`, uden at noget oprettes, ellers `Success` med brugeren. |

## Faldgruber
- `RegisterAsync` er anonym (kaldes fra login-siden). Den tjekker selv, om der er åbent, så controlleren ikke er det eneste værn. Den sætter aldrig `IsAdmin`, uanset hvad der sendes.
- Bruger, grupper og profil gemmes af tre repositories efter hinanden uden fælles transaktion (`repositories.md` regel 11). Fejler grupperne eller profilen efter brugeren, findes brugeren og kan logge ind og udfylde **Min profil**.
- Der sendes ingen mail, og e-mailen bekræftes ikke. Brugeren kan logge ind med det samme.
