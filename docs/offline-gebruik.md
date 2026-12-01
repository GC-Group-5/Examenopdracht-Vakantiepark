# Offline gebruik van de gastapp

Dit document hoort bij US-21. De opdrachtgever vroeg welke onderdelen van de gastapp (PWA) zonder
verbinding kunnen blijven werken. Op het park is de wifi niet overal even goed, dus de app moet ook met
een zwakke of wegvallende verbinding bruikbaar blijven.

## Wat werkt offline

| Onderdeel | Offline | Hoe |
|-----------|---------|-----|
| De app openen | Ja | De service worker bewaart de app zelf (code, opmaak, afbeeldingen) op de telefoon. |
| Parkinformatie | Ja, laatst geladen versie | De laatst opgehaalde lijst staat in de opslag van de browser, met het moment van ophalen. |
| Mijn boeking bekijken | Ja, laatst geladen versie | Alleen voor een gast die is ingelogd met boekingsnummer en e-mailadres. |

Toont de app opgeslagen gegevens, dan staat erboven "Offline, laatst bijgewerkt op …". Zodra er weer
verbinding is, haalt de app alles opnieuw op en verdwijnt de melding.

Bij de parkinformatie staat offline geen "Nu open" of "Gesloten": dat is berekend op het moment van
ophalen en kan inmiddels niet meer kloppen. De openingstijden zelf staan er wel.

## Wat niet offline werkt, en waarom

| Onderdeel | Waarom niet |
|-----------|-------------|
| Boeking wijzigen of annuleren | De server moet de beschikbaarheid en de kosten controleren en de wijziging opslaan. Offline zijn de knoppen uitgeschakeld, met uitleg. |
| Inloggen met boekingsnummer | De server controleert het boekingsnummer en het e-mailadres. |
| Zwemmomenten bekijken en reserveren | Het aantal vrije plekken verandert voortdurend, dus een opgeslagen versie zou de gast misleiden. Een reservering moet bovendien direct bij de server binnenkomen, zodat het zwembad nooit te vol raakt. |
| Bekijken via de link uit de e-mail | Die boeking wordt niet op de telefoon bewaard, omdat de link ook op een andere of gedeelde telefoon geopend kan worden. |

Zwembadreserveringen bestaan nog niet (US-23 en US-24). Als ze er zijn, kunnen de eigen reserveringen
net als Mijn boeking offline te bekijken zijn; reserveren, verplaatsen en annuleren blijven online.

## Wanneer de app offline is

De app is offline als de telefoon geen netwerk heeft, maar ook als er wel netwerk is en de server geen
antwoord geeft, zoals bij zwakke wifi. Na zo'n mislukte poging probeert de app het na 30 seconden
opnieuw. Geeft de server wel antwoord, maar met een foutmelding, dan toont de app die fout en geen
opgeslagen gegevens.

## Privacy

De boeking die op de telefoon bewaard wordt, bevat de naam, het e-mailadres en de reisgenoten van de
gast. Die gegevens worden verwijderd zodra de gast uitlogt. Op een gedeelde telefoon moet de gast dus
uitloggen.

## Testen

De service worker bewaart de app alleen in een gepubliceerde build (`dotnet publish`). In development
gebruikt de app `service-worker.js`, die niets bewaart, zodat wijzigingen meteen zichtbaar zijn. Test
offline gebruik daarom met een gepubliceerde build en de optie Offline in de ontwikkelaarstools van de
browser (tabblad Netwerk).
