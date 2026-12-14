# Home Together – Projectdocumentatie Collective Narratives

14 december 2026

## Team

We zijn groep **Collective Narratives**, vijf studenten van AP Hogeschool, olod Mixed Reality, 3de jaar. De rollen hieronder volgen uit wie wat bouwde in de repository.

| Teamlid | Rol | Belangrijkste bijdragen |
| --- | --- | --- |
| Renzo Raes | Lead game logic / Unity-developer, eigenaar repository | Volledige game loop (`HomeTogetherGame`), VR-deuren, post-it, stroomuitval, kast en inbreker, playtest-fixes |
| Ryan Wyters | Webdeveloper, netwerk en DevOps, tutorial | ASP.NET Core + SignalR-server, telefoon- en grootschermpagina's, Unity-SessionClient, live spelerzicht, tutorial met verteller, CI/CD, README |
| Gerben Arnalsteen | 3D-artist / environment en lighting | Huis-prefab, kerstinrichting, low-poly props, baked lighting, besneeuwde stad, busje van de inbreker, trailer (Unity-shots + Blender-montage) |
| Viktor Van Deun | Environment designer | Stadsscène `demo_city_night`, baked lighting via Git LFS, nieuwe versie van Marleys buurhuis |
| Louis Boulez | Asset- en interactiedeveloper | Import van inbreker, hond, kast en zaklamp (animaties), testhuis, telefoon opnemen met de hoorn, ondertitels, deurbel bij Marley |

## Titel

**Home Together – een interactief kerstverhaal waarin één VR-speler Kevin is en het publiek met zijn smartphone live beslist wat er gebeurt.**

Eén speler zet een Meta Quest op en loopt vrij rond als Kevin, alleen thuis op kerstavond. Het publiek in de zaal stemt via de telefoon (code of QR) over vier keuzes en doet één samen-actie. Een groot scherm toont live wat Kevin ziet, de stemmingen en het einde. De keuzes leiden naar één van drie eindes: *Hero of the street*, *Just in time* of *The presents are gone*.

Technisch bestaat het project uit drie delen:

- **VR-game** in Unity 6 (6000.3.6f1), URP, OpenXR en XR Interaction Toolkit 3.5.1, standalone op de Meta Quest.
- **Website** in ASP.NET Core (.NET 10) met een SignalR-hub: de telefoonpagina, het grote scherm (`/screen`) en een nep-game (`/host`) om zonder bril te testen.
- **Server** op een VPS met Docker en een Cloudflare Tunnel, live op `collective-narratives.app` en automatisch uitgerold via GitHub Actions.

## Playbook: de logica van de simulatie

Het verhaal volgt tien stappen in het huis, vier stemmingen, één samen-actie en drie eindes. Vier regels sturen alles:

- **Kevin loopt vrij rond.** De game teleporteert of fadet de speler nooit. Een stap start pas als Kevin ergens aankomt.
- **Geluid en licht lokken Kevin**, geen pijlen of tekst: een gloeiende post-it, een rinkelende telefoon, licht onder de kelderdeur.
- **Kevin ziet nooit de stemmingen.** Hij merkt de keuze van het publiek alleen aan wat er in het huis gebeurt.
- **Stemmingen lopen terwijl Kevin met iets anders bezig is**, bv. de telefoonstemming loopt terwijl hij de post-it leest.

### Opbouw van een voorstelling

1. De game start in de bril en toont een code van 6 cijfers op een bord in de straat.
2. Op de projectorlaptop typt iemand die code op `collective-narratives.app/screen`. Het grote scherm koppelt en toont een QR-code.
3. Het publiek scant de QR of typt de code op `collective-narratives.app` en komt in de wachtkamer.
4. De host drukt op **Start**. Kevin speelt de tutorial op straat. Een droge verteller vertelt het verhaal en leert ondertussen de bediening: rondkijken, lopen met de linker stick, de voordeur openen met GRIP.
5. Kevin stapt door de voordeur en het verhaal in het huis begint.

### Het verhaal in het huis

| Stap | Wat er gebeurt | Interactie of stemming |
| --- | --- | --- |
| 0. De hond | De hond loopt naar de achterdeur en krabt. | Kevin raakt de klink aan, de hond gaat naar buiten. |
| 1. Alleen thuis | Na 15 s rijdt een busje voorbij, koplampen over het plafond. | Sfeer, de post-it begint te knipperen. |
| 2. Het briefje | Een magneetje valt van de koelkast. Mama's post-it: *lock all doors*. | Kevin pakt de post-it, mama's stem leest hem voor. |
| 3. De telefoon | De telefoon rinkelt, buiten gefluister. | **Stemming:** opnemen of laten rinkelen. Opnemen = Marley waarschuwt voor het busje. Laten rinkelen = antwoordapparaat. |
| 4–5. Zolder en hond | Krakende stappen boven. De hond staat weer aan de achterdeur. | **Stemming:** hond binnenlaten of buiten laten. |
| 6. Stroomuitval | Alle lichten gaan uit, de boom als laatste, lichtje per lichtje. | **Stemming:** naar de kelder of een zaklamp zoeken. |
| 7a. Kelder | Licht onder de kelderdeur lokt Kevin naar de stroomkast. | Kevin zet de hendel terug, het licht komt terug. |
| 7b. Zaklamp | De zaklamp op het aanrecht flikkert. | Kevin pakt hem, de straal volgt zijn blik. |
| 8. Inbraak | Het slot kraakt, de achterdeur zwaait open. | **Stemming:** verstoppen in de kast of vluchten door het raam. |
| 9a. Kast | De inbreker loopt langs en blijft voor de kast staan. | **Samen-actie** van het publiek. |
| 9b. Sneeuw | Kevin vlucht door de tuin naar Marley, voetstappen volgen hem. | **Samen-actie** van het publiek. |
| 10. Einde | Afhankelijk van de keuzes. | Eindscherm met de keuzeboom. |

### Samen-actie en eindes

Bij de samen-actie moet het hele publiek binnen 5 seconden op de knop drukken, met één herkansing. Wat er gevraagd wordt, hangt af van eerdere keuzes: is de hond binnen, dan *Make the dog bark*; weet Marley ervan (telefoon opgenomen), dan *Make Marley turn on the light*; anders *Make the phone ring*.

| Einde | Voorwaarde | Wat Kevin ziet |
| --- | --- | --- |
| Hero of the street | Samen-actie gelukt met een sterke bondgenoot (hond binnen of Marley gewaarschuwd) | De inbreker schrikt en vlucht, de politie komt, een agent zegt dat alles in orde is. |
| Just in time | Kevin vluchtte door het raam, zonder sterke samen-actie | Marley doet open, de inbrekers scheuren weg met het busje, blauw licht in de verte. |
| The presents are gone | Alle andere gevallen | De inbreker neemt het cadeau onder de boom mee. |

Bij een gelijkspel of als niemand stemt, beslist Kevin zelf: wat hij als eerste doet, telt. Zonder server speelt het verhaal ook volledig, dan beslist Kevin elke keuze.

## Storyboard en visuele uitwerking

### Conceptualisatie

Het idee vertrok van *collective narratives*: een verhaal dat een groep samen schrijft. We kozen een herkenbaar uitgangspunt, een kind alleen thuis op kerstavond, omdat iedereen in de zaal meteen snapt wat er op het spel staat. Het concept evolueerde in drie fases: eerst een stemwebsite met polling, daarna een online versie met SignalR, een groot scherm en codes per sessie, en tot slot een tutorial met verteller en het live spelerzicht. De naam veranderde onderweg van *Collective Narratives* (de projectnaam) naar *Home Together* (de naam van de ervaring).

### Moodboard en sfeer

- **Kerst en warmte:** een besneeuwde straat bij nacht, lichtjes aan elk huis, een versierde boom, kousen aan de haard.
- **Spanning en dreiging:** het enige donkere huis in de straat, een busje met koplampen, krakende stappen, een stroomuitval.
- **Licht als verteller:** warm licht bij Marley, een streep onder de kelderdeur, een flikkerende zaklamp, blauw zwaailicht aan het einde.
- **Geluid in 3D:** wind, voetstappen in de sneeuw, de telefoon, een blaffende hond, gefluister bij de garage.
- **Toon:** een familiefilm-gevoel met een knipoog, met een droge, licht spottende verteller in de tutorial.

### User flow

Drie soorten deelnemers volgen elk hun eigen pad: de speler in de bril, het publiek op de telefoon en de host aan de projectorlaptop. De server verbindt ze via één sessiecode.

![User flow: speler, host en publiek](images/user-flow.png)

De speler ziet nooit de stemmingen: het publiek stuurt zijn keuzes via de server, en Kevin merkt alleen wat er in het huis gebeurt.

### Keuzeboom

Vier stemmingen en een samen-actie leiden naar drie eindes. Het eindscherm in de bril en op de telefoons toont dezelfde boom met het gekozen pad.

![Keuzeboom: 4 stemmingen, 1 samen-actie, 3 eindes](images/keuzeboom.png)

### Visuele storyboards

De screenshots hieronder tonen de belangrijkste beelden van de ervaring: de straat uit de tutorial, Kevins voordeur, de woonkamer op kerstavond en de schermen van het publiek.

**1. De straat (tutorial).** Een besneeuwde straat bij nacht, lichtjes aan elk huis, behalve aan dat van Kevin.

![De besneeuwde straat bij nacht](images/city.jpg)

**2. De voordeur.** Kevin opent met GRIP de voordeur met de kerstkrans; door de deur stappen start het verhaal.

![Kevins voordeur met kerstkrans](images/front-door.jpg)

**3. De woonkamer op kerstavond.** De kerstboom, de cadeaus en de haard: hier gebeuren de stroomuitval en de inbraak.

![De woonkamer op kerstavond](images/living-room.jpg)

**4. Het publiek joint.** Op de telefoon typt het publiek de code of scant het de QR-code.

![Joinen op de telefoon](images/phone-join.png)

**5. Het grote scherm koppelen.** De host typt de code uit de bril op de projectorlaptop.

![Het grote scherm koppelen](images/big-screen-pair.png)

## Meerwaarde van VR

VR maakt van een verhaal waar een zaal over stemt een verhaal dat iemand echt beleeft, en dat is precies wat Home Together nodig heeft. Zonder VR-component zou ons concept een klassieke interactieve film of een keuzespel op een scherm zijn: het publiek kiest, en een personage op het scherm voert het uit. Iedereen kijkt dan naar hetzelfde vlakke beeld, op dezelfde afstand. De keuzes hebben gevolgen voor een figuur, niet voor een persoon in de zaal.

Met VR staat er een echte speler in het verhaal. Die speler is Kevin: hij staat zelf in de donkere gang als de stroom uitvalt, hoort de krakende stappen boven zijn hoofd en zit zelf gehurkt in de kast terwijl de inbreker ervoor blijft staan. Ruimtelijk geluid (stappen in de sneeuw achter hem, Marley aan de telefoon in zijn oor) en licht (een streep onder de kelderdeur, een flikkerende zaklamp) sturen hem zonder tekst of pijlen. Die aanwezigheid kan een scherm niet geven.

Daardoor ontstaat ook een nieuwe relatie tussen speler en publiek. Het publiek beslist over iemand die het live ziet reageren, en voelt zich verantwoordelijk: laat je Kevin de telefoon negeren of de hond buiten staan? De speler ziet de stemmingen niet en merkt alleen de gevolgen. Die combinatie van onwetendheid en lijfelijke ervaring zorgt voor spanning, verrassing en reacties die je op het grote scherm terugziet.

VR maakt het verhaal ook fysiek. Kevin moet de hoorn echt aan zijn oor houden, de hendel van de stroomkast echt omhoogduwen, zich echt verstoppen of door een raam klimmen. Die handelingen zijn het verhaal zelf, niet een knop die een tussenfilmpje start. Ten slotte maakt het grote scherm met het live spelerzicht van één VR-ervaring een gedeelde voorstelling: één persoon beleeft het in de bril, tientallen mensen beleven het mee via hun telefoon en het scherm. Zonder VR verdwijnt dat verschil tussen *beleven* en *beslissen*, en daarmee de kern van het concept.

## Validatie en testen

We testten op drie niveaus: geautomatiseerde tests voor de server, snelle tests in de Unity Editor zonder bril, en playtests met de Meta Quest. Elke playtest leverde een lijst concrete fixes op die we in de volgende iteratie verwerkten.

**Server en website.** De ASP.NET Core-server heeft xUnit-tests voor sessies en codes, het tellen van stemmen, de SignalR-hub, rate limiting en een nagebootste Unity-client. Bij elke pull request draaien die tests automatisch in GitHub Actions; `main` is beveiligd, dus code die faalt kan niet live. Bij de tutorial-wijziging gingen we van compileerfouten naar 61 van 61 geslaagde tests. Met de nep-game op `/host` testten we de volledige flow (koppelen, stemmen, samen-actie, einde) met meerdere browsers en telefoons, zonder bril.

**Unity Editor.** Zonder bril schakelt de game naar toetsenbord en muis (WASD, E pakken, F deur). Met de toetsen 1 en 2 kies je een optie tijdens een stemming, J laat een samen-actie slagen en N slaat een stap over. Zo konden we elke tak van het verhaal en elk einde snel nalopen. We testten ook foutgevallen, zoals een server die herstart tijdens de tutorial: eerst bleef de speler vast, na de fix verschijnt een nieuwe code en start hij opnieuw.

**Playtests met de Quest** (23/11, 30/11 en 07/12, de laatste met de APK). Belangrijkste vaststellingen en wat we eraan deden:

| Vaststelling | Aanpassing |
| --- | --- |
| Na de stroomuitval bleef het huis te licht (baked light, lichtgevende materialen) | Ook light probes, emissie en reflecties gaan uit; de boom dooft lichtje per lichtje |
| Spelers vonden de telefoon of de zaklamp niet | Geluid en licht als lokmiddel, en na 30 s een ingesproken tip van Kevin |
| Opnemen met één klik voelde niet echt | De hoorn moet echt aan het oor, met ondertitels voor Marley |
| In de APK waren objecten roze en de GRIP-hint stond verkeerd | URP/Lit-materiaal voor runtime-objecten, hint hoger op de controllers |
| Spelers liepen in de tutorial al weg voor het publiek klaar was | Lopen is geblokkeerd tot de host op Start drukt |
| De kastscene duurde te lang | Inbreker staat na 5 s voor de kast, 7 s van de boom tot de achterdeur |
| De post-it was te snel gelezen en verklapte het verhaal | Tekst pas zichtbaar bij oppakken, voorgelezen door mama |

**Conclusies.** De kern van het concept werkt: spelers reageren zichtbaar op wat het publiek kiest, en het publiek volgt mee op het grote scherm. Spelers zonder VR-ervaring hebben de tutorial echt nodig, en een verteller werkt beter dan borden met tekst. Lokken met licht en geluid is subtiel; een vangnet met tips na een tijd is nodig. Tot slot bleek testen op de echte Quest onmisbaar: problemen met materialen, belichting en prestaties zagen we in de Editor niet.

## Ervaring met multidisciplinaire samenwerking

Ons team combineerde drie disciplines: game- en VR-development, webdevelopment en DevOps, en 3D-art en environment design. Dat was de grootste kracht van het project en tegelijk de grootste uitdaging. Elke discipline heeft eigen tools, een eigen tempo en een eigen idee van wanneer iets “af” is.

De eerste uitdaging was samenwerken in één Unity-project. Scenes en prefabs lenen zich slecht tot samenvoegen, en zware assets vullen een Git-repository snel. Daarom schreven we in oktober een vaste Git-workflow: elke taak op een eigen branch, een pull request naar `main`, review door een teamgenoot, Git LFS voor audio, modellen en textures, en één persoon per scene tegelijk. Dat werkte niet meteen vlekkeloos: er stonden ooit conflictmarkeringen op `main` en er gingen OpenXR-instellingen heen en weer tussen branches. Toch hielden we zo meer dan dertig pull requests beheersbaar, en vanaf de branch-beveiliging konden fouten niet meer per ongeluk live gaan.

De tweede uitdaging was de grens tussen disciplines. De artists bouwden een sfeervol huis met baked lighting, maar de game loop moest dat licht kunnen uitschakelen bij de stroomuitval. De game loop zocht objecten op naam (`Closet`, `Phone prefab`, `rob`), dus een hernoemd of vervangen huis brak het verhaal. We losten dat op door afspraken te maken over objectnamen, met story-markers die in de scene verplaatst kunnen worden, en door na elke grote omgevingswijziging samen te testen. Tussen Unity en de website legden we het contract vast in een apart document (`UNITY-KOPPELING.md`), zodat beide kanten onafhankelijk konden bouwen.

Wat goed werkte: korte lijnen, gezamenlijke playtests op vaste momenten en duidelijke eigenaarschap per deel. Iedereen kon zijn eigen expertise inbrengen, en we leerden de taal van de anderen: de developers leerden over draw calls en lightmaps, de artists over prefabs, colliders en pull requests. Wat beter kon: de verdeling van het werk was niet altijd gelijk in de tijd, en sommige integraties gebeurden laat, waardoor de laatste week druk was. Een volgende keer zouden we vroeger een verticale slice in de echte bril testen, met alle disciplines samen.

## Individuele conclusies

*Concepttekst op basis van ieders bijdragen in de repository. Elk teamlid past zijn eigen tekst aan zodat ze zijn eigen ervaring weergeeft.*

### Renzo Raes

Ik nam de game loop van Home Together voor mijn rekening: het hele verhaal van de hond aan de achterdeur tot het eindscherm met de keuzeboom. Dat was het deel waar alle andere disciplines samenkwamen. Elk model van Louis, elke kamer van Gerben en Viktor en elke stemming van de server moest in mijn code op de juiste plek terechtkomen. Ik leerde dat je in VR niet kunt vertrouwen op tekst of pijlen, maar dat geluid en licht een speler verrassend goed sturen. De stroomuitval was technisch het moeilijkste: baked light, light probes en lichtgevende materialen bleven het huis verlichten tot ik ze één voor één uitzette. Ook het padzoeken voor de hond en de inbreker zonder NavMesh kostte veel tijd. De playtests waren voor mij het belangrijkste moment van elke week, omdat spelers altijd iets deden wat ik niet had voorzien. Als eigenaar van de repository merkte ik hoe belangrijk een vaste Git-workflow is in een team van vijf. In het begin pushte ik nog rechtstreeks op `main`, later zag ik waarom pull requests en reviews nodig zijn. Ik leerde ook de taal van de artists beter verstaan, bijvoorbeeld waarom zware props vervangen moeten worden voor de Quest. Ik ben trots dat het verhaal volledig speelbaar is met en zonder publiek.

### Ryan Wyters

Ik bouwde de verbinding tussen de VR-bril, de telefoons van het publiek en het grote scherm. Daarvoor herschreef ik de stemserver van Node naar ASP.NET Core met SignalR en schreef ik een eigen SignalR-client voor Unity, zonder externe packages. Ik zorgde ook voor de deployment: Docker, een Cloudflare Tunnel en een GitHub Actions-pipeline die bij elke merge test en uitrolt. Later nam ik de tutorial met de verteller en het live spelerzicht op het grote scherm op mij. Het boeiendste aan deze samenwerking was dat mijn werk alleen zin had als het naadloos aansloot op dat van de anderen. Daarom schreef ik het contract tussen game en website uit in een apart document, zodat Unity en web los van elkaar konden evolueren. Ik leerde dat geautomatiseerde tests ook in een creatief project veel rust geven, zeker vlak voor een demo. Tegelijk leerde ik dat techniek op de Quest zich anders gedraagt dan in de Editor, bijvoorbeeld met materialen en prestaties. Van de artists leerde ik hoeveel werk er in sfeer en belichting kruipt. Werken in een multidisciplinair team vroeg om duidelijke afspraken en geduld bij integraties. Ik neem vooral mee dat goede documentatie en een stabiele pipeline het hele team sneller maken.

### Gerben Arnalsteen

Ik werkte aan het huis van Kevin en de sfeer van de stad: de kerstinrichting, de lampen, de baked lighting en de besneeuwde straat. Ik leerde dat een mooi model op de pc niet hetzelfde is als een bruikbaar model in VR op een Quest. Daarom verving ik zware decoratie door low-poly varianten en maakte ik props VR-vriendelijk, zodat je ze kunt vastpakken zonder dat de framerate zakt. Samenwerken met de developers was leerrijk, omdat mijn keuzes direct invloed hadden op hun code. Toen ik de belichting bakte, moest Renzo de stroomuitval aanpassen zodat het huis echt donker werd. Daardoor begreep ik beter hoe een scene technisch in elkaar zit en waarom objectnamen en prefabs belangrijk zijn. Ik leerde ook werken met branches, pull requests en Git LFS voor grote assets. Daarnaast maakte ik de trailer, met shots uit Unity en een montage via een Blender-script. Dat was een mooie afsluiter, omdat ik het werk van het hele team in beeld kon brengen. De feedback van de playtests hielp mij om te zien welke details spelers echt opmerken. Ik zou een volgende keer vroeger in de bril testen hoe mijn assets presteren.

### Viktor Van Deun

Ik zorgde voor de omgeving waarin het verhaal zich afspeelt: de nachtelijke stadsscene `demo_city_night` en de belichting ervan. Later maakte ik een betere versie van het buurhuis van Marley, waar Kevin naartoe vlucht in een van de eindes. Ik leerde dat een omgeving in VR niet alleen mooi moet zijn, maar ook geloofwaardig op ware grootte, want de speler loopt er echt rond. Gebakken licht gaf de stad veel sfeer, maar de lightmaps waren groot, dus leerde ik ze via Git LFS te beheren. Werken in hetzelfde Unity-project als vier anderen vroeg discipline: één persoon per scene en alles via een pull request. Ik merkte dat een kleine wijziging aan de omgeving gevolgen kon hebben voor de game loop, bijvoorbeeld toen het nieuwe buurhuis een andere deur en deurbel kreeg. Daardoor leerde ik vooraf af te stemmen met de developers in plaats van achteraf te herstellen. De samenwerking met andere disciplines gaf mij inzicht in hoe code, art en netwerk elkaar beinvloeden. De playtests toonden mij hoe spelers zich in de ruimte oriënteren en wat ze over het hoofd zien. Ik ben tevreden dat de stad en het buurhuis bijdragen aan de kerstsfeer en de spanning van het verhaal. Een volgende keer zou ik meer tijd steken in optimalisatie voor de Quest.

### Louis Boulez

Ik zorgde voor een groot deel van de personages en objecten waarmee Kevin in het verhaal te maken krijgt: de inbreker, de hond, de kast en de zaklamp, met hun animaties. Ik leerde dat het importeren van een model maar het begin is: schaal, materialen, colliders en animaties moeten allemaal kloppen in Unity. Daarnaast werkte ik aan interacties, zoals de telefoon die je nu echt opneemt door de hoorn aan je oor te houden. Ik voegde ondertitels toe voor de gesprekken van Marley en zorgde dat de deurbel werkte bij het nieuwe buurhuis. Die laatste fix toonde hoe sterk ieders werk met elkaar verweven is: een nieuw huis van Viktor vroeg een aanpassing in de code. Ik leerde werken met branches en pull requests, en merkte hoe snel een scene-conflict ontstaat als twee mensen hetzelfde bestand aanpassen. Van de developers leerde ik hoe de game loop objecten zoekt en waarom namen en prefabs stabiel moeten blijven. De playtests lieten zien dat kleine interacties, zoals de hoorn, veel bijdragen aan het gevoel van echtheid. Ik vond het boeiend om te zien hoe een model pas tot leven komt als het in het verhaal reageert. Samenwerken met mensen met andere skills heeft mij geleerd om vragen te stellen en duidelijk te communiceren. Ik zou een volgende keer vroeger beginnen met het testen van animaties in de bril.

## Volgende stappen: van prototype naar product

Home Together werkt vandaag als volledige voorstelling met één verhaal, maar om er een product van te maken zijn stappen nodig op vijf vlakken.

**1. Inhoud en herspeelbaarheid.** Het huidige verhaal duurt een tiental minuten en heeft drie eindes. Een product heeft meer inhoud nodig: extra keuzemomenten, meer eindes en ideaal meerdere verhalen of seizoenen (bv. een Halloween- of zomerversie). Omdat de vragen en opties al vanuit de game naar de server gaan, blijft de server generiek en kan nieuwe inhoud enkel in Unity worden toegevoegd. Een volgende stap is een eigen verhaaleditor, zodat niet-programmeurs nieuwe scenario's kunnen bouwen.

**2. Kwaliteit en prestaties op de Quest.** De eerste build duurt lang en sommige scènes zijn zwaar. We willen de framerate stabiel op 72 fps houden met occlusion culling, lichtere assets en geoptimaliseerde belichting. Het live spelerzicht (JPEG-frames via SignalR) kan vloeiender met WebRTC. De minimap op het grote scherm, nu nog niet gebouwd, maakt het verhaal voor het publiek beter te volgen.

**3. Toegankelijkheid en onboarding.** Niet elke speler is vertrouwd met VR. We willen comfortopties toevoegen (teleport naast vrij lopen, vignette tegen misselijkheid), een zittende modus en ondertitels in meerdere talen, ook voor de verteller. Voor de host komt er een eenvoudig bedieningspaneel en een checklist om een voorstelling op te zetten.

**4. Schaal, betrouwbaarheid en beveiliging.** Nu draait één server met sessies in het geheugen. Voor een product zijn monitoring, back-up bij een herstart (bv. Redis), een offline modus voor locaties met slechte wifi en een stresstest met honderden telefoons nodig. Daarnaast hoort er een privacyverklaring en GDPR-controle bij, ook al slaan we nu geen persoonsgegevens op.

**5. Publicatie en verdienmodel.** De APK staat op SideQuest als eerste stap. Daarna mikken we op de Meta Horizon Store, met een beoordeling van Meta, leeftijdslabel en store-materiaal. Het concept leent zich ook voor events, scholen, musea en bedrijfsfeesten, met een licentie per voorstelling. Elke stap valideren we met nieuwe playtests bij die doelgroepen, met vragenlijsten voor speler en publiek.

## Opleveringen en links

| Oplevering | Waar | Status |
| --- | --- | --- |
| Demo-video van de VR-applicatie | YouTube: *\[link invullen\]* | Nog op te laden |
| Publicatie van de VR-applicatie | SideQuest: *\[link invullen\]* | Nog te publiceren |
| Gedeelde map met assets, documenten, code, clips en APK | Teams-kanaal van de groep: *\[link invullen\]* | Nog te delen |
| Broncode | [github.com/RenzoRaes2006/CollectiveNarratives](https://github.com/RenzoRaes2006/CollectiveNarratives) | Online |
| Website voor het publiek | [collective-narratives.app](https://collective-narratives.app) | Online |
| Groot scherm (projectorlaptop) | [collective-narratives.app/screen](https://collective-narratives.app/screen) | Online |
| Trailer | Map `Trailer/` (Blender-montage van Unity-shots) | In de repository |
