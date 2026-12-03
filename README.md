# Vakantiepark D'r op Uut

Digitaal platform voor Vakantiepark D'r op Uut: zoeken en boeken van verblijven, een beheersomgeving
voor medewerkers en een PWA voor gasten met parkinformatie en zwembadreserveringen.

Examenopdracht K1W3 – Graafschap College.

## Snel starten

1. Installeer de benodigdheden uit [SETUP.md](SETUP.md) (deel A1): .NET 10 SDK, Docker Desktop, Visual Studio.
2. Zorg dat Docker Desktop draait.
3. Open `Vakantiepark.slnx`, zet **Vakantiepark.AppHost** als startup project en druk op **F5**.

Het Aspire-dashboard opent en start PostgreSQL, de API en de frontend.

| Onderdeel | URL |
|-----------|-----|
| Website   | https://localhost:4200 |
| API (Swagger) | https://localhost:5001/api |

## Testaccounts

In de ontwikkelomgeving maakt de API bij de eerste start automatisch deze accounts aan
(alleen in Development, nooit in productie):

| Rol | E-mailadres | Wachtwoord |
|-----|-------------|------------|
| Medewerker | `medewerker@dropuut.example` | `Medewerker123!` |
| Beheerder | `beheerder@dropuut.example` | `Beheerder123!` |
| Schoonmaker | `schoonmaker@dropuut.example` | `Schoonmaker123!` |

Inloggen als medewerker: https://localhost:4200/beheer/inloggen.
Medewerkers en beheerders krijgen na het wachtwoord een code van 6 cijfers per e-mail (US-44). In de
ontwikkelomgeving staat die mail in **Mailpit** (open `mailpit` in het Aspire-dashboard). Met
'Onthoud dit apparaat' is de code daarna 30 dagen niet nodig in die browser. Schoonmakers krijgen geen code.
Een **gast** heeft geen account, maar logt in met het boekingsnummer (bijv. `DOU-7KQ3M9XP`) en het
e-mailadres van een boeking via `POST /Auth/Guest`.

## Demodata en demoscenario's (US-26)

Bij de eerste start in Development vult de API het park met ongeveer een jaar aan boekingen rond die dag:
van 45 dagen terug tot ruim 9 maanden vooruit, met een vol hoogseizoen in de zomervakantie en rustigere
maanden daaromheen. Er zijn boekingen in iedere status, reisgezelschappen met kinderen, reisgenoten
zonder naam, telefonische boekingen, verblijven buiten gebruik en volle zwemmomenten. Alle demogasten
hebben een e-mailadres op `@gast.example`; mail aan hen komt in Mailpit terecht.

De demodata wordt één keer aangemaakt en verschuift daarna niet mee met de datum. **Wil je voor een
review weer verse data rond vandaag, verwijder dan het database-volume** (zie SETUP.md, *Resetting the
database*) en start opnieuw. Op een database die al in gebruik is, plant de seeder niets over je eigen
boekingen heen.

| Scenario | Waar | Wat je ziet |
|----------|------|-------------|
| Wie komt er vandaag en wie vertrekt er? | Beheer → Dagoverzicht | Een twintigtal aankomsten en vertrekken, te sorteren op zone of eenheid. |
| Inchecken | Dagoverzicht → een aankomst van vandaag | Wat er nog openstaat: het restbedrag, soms reisgenoten zonder naam, en of het huisje schoon is. Vul de namen aan, leg de betaling vast en check in. |
| Uitchecken met borg | Dagoverzicht → een vertrek van vandaag dat nog is ingecheckt | Sleutels, borg terug (lager bij schade, dan met notitie) en uitchecken. Daarna staat het huisje bij de schoonmaker. |
| Schoonmaken | Inloggen als schoonmaker → Vertrekken | De vertrekken van vandaag met hun status; begin en rond af. Historie toont wie wat heeft schoongemaakt. |
| Aanbetaling te laat | Beheer → Reserveringen, status *Aanbetaling te laat* | Boekingen waarvan de uiterste betaaldatum voorbij is. Annuleren met de hand, met de kosten erbij. |
| Annuleringskosten | Reserveringen → een boeking die over meer dan 30 dagen, tussen 7 en 30 dagen, of binnen 7 dagen aankomt → Annuleren | Geen kosten, de aanbetaling, of de volledige verblijfsprijs zonder toeristenbelasting. |
| Kinderen en toeristenbelasting | Een reservering met kinderen | De leeftijdsgroep per persoon en geen toeristenbelasting voor kinderen onder 12. |
| Bezetting | Beheer → Bezetting, vandaag | Bezet, beschikbaar en niet verhuurbaar (twee eenheden zijn in onderhoud). |
| Actie nodig | Beheer → Niet verhuurbaar | Een lekkage die start tijdens een komend verblijf: de boeking staat op *actie nodig*. |
| Volgeboekt in de zomer | Zoek & boek, bijvoorbeeld 17-07-2027 t/m 24-07-2027 met 4 personen | Het park is in de zomervakantie bijna vol: veel types hebben niets meer vrij. |
| Zwembad | Beheer → Zwembad | Per tijdsblok wie er komt; het blok van 15:00 is vol (80 van 80). Verlaag een capaciteit met een reden of annuleer een reservering. |
| De gastapp | Mijn boeking, met het boekingsnummer en e-mailadres van een ingecheckte gast (op te zoeken in Reserveringen) | De boeking, wat betaald is en Zwemmen: het blok van 15:00 is vol, de andere blokken hebben nog plek. |

## Werkafspraken

- **Nooit direct op `main` pushen.** `main` is beveiligd; alles gaat via een eigen branch.
- Per userstory of fix maak je een branch vanaf `main`, bijvoorbeeld `zoeken-beschikbaarheid`.
- Je opent een pull request naar `main` met de issue erin (`Closes #6`).
- **Eén ander teamlid moet de pull request goedkeuren**, en de CI-build moet groen zijn, voordat hij gemerged kan worden.

De volledige afspraken staan in [AGENTS.md](AGENTS.md) (hoofdstuk 11) en [SETUP.md](SETUP.md) (hoofdstuk 6).

## Huisstijl

De website is gebouwd op de aangeleverde **Bootstrap-template** (`dropuut_website_bootstrap`). We kozen
Bootstrap boven de Tailwind- en de losse CSS-versie omdat:

- Bootstrap 5 als één CSS-bestand werkt zonder build-stap; de aangeleverde Tailwind-CSS is vooraf
  gegenereerd, dus nieuwe classes voor onze eigen pagina's zouden een Node/Tailwind-build vereisen;
- het grid, de formulieren en de componenten van Bootstrap direct bruikbaar zijn voor de zoek- en
  boekmodule en de beheeromgeving;
- het hele team al met Bootstrap heeft gewerkt.

| Bestand | Inhoud |
|---------|--------|
| `Vakantiepark.UI/wwwroot/lib/bootstrap/bootstrap.min.css` | Bootstrap 5.3.6 (lokaal, geen CDN) |
| `Vakantiepark.UI/wwwroot/css/theme.css` | Huisstijl uit de template, met de logokleuren als CSS-variabelen (`--du-green`, `--du-leaf`, `--du-aqua`, …) |
| `Vakantiepark.UI/wwwroot/css/app.css` | Alleen Blazor-laadscherm en foutbalk |

Gebruik altijd de variabelen uit `theme.css` in plaats van losse kleurcodes.

### Afbeeldingen

Alle accommodatiefoto's staan als WebP in `Vakantiepark.UI/wwwroot/img/accommodaties/{slug}/`,
waarbij `{slug}` het type uit de JSON is (`eik-luxe-6`, `tentplaats-comfort`, …):

| Bestand | Inhoud |
|---------|--------|
| `1.webp` | Hoofdfoto (buitenkant), max. 1600 px breed |
| `2.webp`, `3.webp` | Extra foto's, max. 1200 px breed (kampeerplaatsen hebben alleen `2.webp`) |
| `plattegrond.webp` | Plattegrond (alleen vakantiewoningen) |

Het logo staat in `wwwroot/img/logo.webp`, het favicon en app-icoon in `wwwroot/favicon.png` en `wwwroot/icon-192.png`.

## Documentatie

- [SETUP.md](SETUP.md) – installeren, starten, migraties en database.
- [AGENTS.md](AGENTS.md) – architectuur, codeerregels en werkafspraken. Lees dit voordat je code schrijft.

## Structuur

| Project | Inhoud |
|---------|--------|
| `Vakantiepark.AppHost` | Start PostgreSQL (Docker), API en frontend |
| `Vakantiepark.Domain` | Entiteiten en interfaces |
| `Vakantiepark.Application` | Businesslogica, validatie, mapping |
| `Vakantiepark.Infrastructure` | EF Core, PostgreSQL, repositories, seeders |
| `Vakantiepark.API` | Web API |
| `Vakantiepark.Shared` | DTO's gedeeld door API en frontend |
| `Vakantiepark.UI` | Blazor WebAssembly frontend |
| `Vakantiepark.UnitTests` | xUnit + Moq tests |
| `Vakantiepark.IntegrationTests` | Tests tegen een echte PostgreSQL in Docker (Testcontainers) |
