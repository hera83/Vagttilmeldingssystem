# Settings (repository)

**Formål:** Systemets indstillinger, som administratoren ændrer i systemet uden genstart (step 25). Lige nu kun, om forældre selv kan oprette en bruger på login-siden.
**Brug det når:** en side eller manager skal læse eller ændre en indstilling, der gælder hele systemet.
**Brug det ikke til:** konfiguration, der kræver genstart eller er en secret (det er `appsettings.json`/miljøvariabler), eller indstillinger for én bruger (fx e-mail-valget, det er profilen).
**Tabeller/filer:** `Settings` (højst én række med det faste id `SettingRepository.SettingsId`)

## Metoder
| Metode | Beskrivelse |
|---|---|
| `GetAsync()` | Indstillingerne (`RegistrationOpen`, `RegistrationChangedAt`). Findes rækken ikke, returneres standardværdierne: lukket og `null`. |
| `SetRegistrationOpenAsync(bool open)` | Åbner eller lukker for selvoprettelse og returnerer de nye indstillinger. Opretter rækken, hvis den ikke findes. `RegistrationChangedAt` sættes kun, når værdien faktisk ændres (eller første gang). |

## Faldgruber
- Rækken oprettes først, når en administrator åbner eller lukker første gang. Læs derfor altid via `GetAsync`, som giver standardværdierne, og aldrig direkte fra tabellen.
- Nye indstillinger tilføjes som kolonner på `Setting` med en sikker standardværdi (det, der skal gælde, hvis ingen har valgt noget), og i `SettingMapper.Default()`.
