# Estem Tancats

Joc d'acció 2D (*roguelite* d'onades) fet amb Unity. Ets el xef d'un restaurant que ja ha tancat, però els clients no marxen. Te'ls has de treure de sobre a cops de menjar, sala per sala, fins a la teulada.

- **40 onades** repartides en **8 sales**: la Sala, la Barra, la Cuina, la Terrassa, la Teulada, el Celler, la Cambra frigorífica i el Plató.
- **8 caps, un cada 5 onades** (un al final de cada sala): el Crític gastronòmic (5), el Borratxo de la barra (10), el Xef renegat (15), el Client VIP (20), la Inspectora (25), el Sommelier (30), el Gelater boig (35) i, al final, la Crítica de la tele (40). A les onades de cap només hi ha el cap. Cada cap té atacs propis, una **prova** (vegeu més avall), una **2a fase** a mitja vida i un **punt feble** (un tipus de mal que li fa el doble, que surt al cartell de presentació).
- **Les proves dels caps**: després de cada ronda d'atacs, cada cap fa jugar un minijoc. Superar-lo el deixa marejat uns 3 segons rebent ×2,5 de mal (és la manera ràpida de guanyar-lo, però a trets també cau); fallar-lo costa un cor per errada i 2 com a molt.
  - Crític, **La crítica escrita**: trepitja els plats daurats abans que s'acabi el temps.
  - Borratxo, **De cap a la paret**: aparta't de l'última càrrega perquè s'hi estavelli.
  - Xef renegat, **Comanda!**: recorda l'ordre de les rajoles i ves-hi abans que cremi tota la resta.
  - Client VIP, **Quin és el de debò?**: troba'l entre els dobles (li cauen monedes).
  - Inspectora, **Un, dos, tres, pica paret!**: quan crida QUIETS!, no et moguis.
  - Sommelier, **Negre o blanc?**: corre a la franja del vi que demana.
  - Gelater, **Ninots de neu**: trenca'ls tots abans que es fonguin.
  - Crítica de la tele, **Reposició!**: repeteix les dels altres, barrejades i un 15% més ràpides.
  - El Fantasma i el menú Infernal (dos caps alhora) no en tenen.
- **Un cap secret**: si en una partida trobes almenys 6 de les 8 **receptes perdudes** (una per sala: un pergamí que apareix 22 segons en alguna onada de la sala, com a molt tard a la 4a), després de l'onada 40 surt el **Fantasma del Restaurant**. Vèncer-lo desbloqueja el menú Fantasma del Menú degustació.
- Cada cop que puges de nivell tries un **plat** (millora). Si en combines alguns, completes **conjunts** amb efectes especials.
- Les **ratxes** (despatxar clients seguits, amb menys de 4 s entre l'un i l'altre i sense que et toquin) multipliquen els punts: +0,25 cada 5 clients, fins a ×3. El rècord es guarda.
- Cada xef té una **habilitat** pròpia amb recàrrega (Q o clic dret) i dos **vestits** per comprar.

### Modes de joc

En prémer **Jugar** al menú principal tries el mode i després el xef:
- **El Servei**: la partida de sempre (la història, 40 onades, 8 sales i 8 caps; i, si aguantes, hores extres).
- **Menú degustació** (*Boss Rush*): només caps, l'un darrere l'altre i contra rellotge. No hi ha clients normals. Comences amb 4 plats (dos cofres) i cada cap deixa un cofre i un cor. El rellotge només corre mentre lluites. Hi ha 5 menús, cadascun amb el seu rècord: Clàssic (els 8 caps en ordre), Del xef (tots enfurismats), Sorpresa (ordre a l'atzar), Infernal (4 plats de dos caps alhora) i Fantasma (els 8 caps i el Fantasma de postres; cal haver-lo vençut a El Servei).
- **Repte del dia**: una partida curta de 15 onades (3 sales i 3 caps) amb una regla que canvia cada dia i és la mateixa per a tothom (només plats rars, un sol cor, clients amb pressa, tot és especial, sense dash o festa d'elit). Té el seu rècord del dia i, el primer cop que el superes cada dia, dona 60 propines (120 amb un sol cor).

### Cooperatiu

**Al mateix ordinador (2 jugadors):** a la tria de mode, **Jugar cooperatiu** → tries el xef → la sala del cooperatiu. El J1 juga amb **teclat i ratolí**; el J2 s'uneix prement **Start · Select (Share) · A (Creu)** al seu comandament (i en surt amb **B / Cercle**). Amb el J2 a punt, **Començar** (o Enter, o Start al comandament del J2) i comença El Servei. A la partida, el J2 surt al costat del J1: el mateix xef, amb un tint de color i l'etiqueta J2. Ja no es pot entrar enmig d'una partida.
- Els clients i els caps van a pel xef que tenen més a prop, i els atacs d'àrea toquen tothom.
- La càmera segueix el grup i s'allunya una mica perquè hi càpiguen tots.
- Si un xef perd tots els cors, **cau a terra**. Un company el reviu quedant-s'hi a prop uns segons (s'omple un anell). En acabar l'onada, els caiguts tornen amb un cor. La partida s'acaba quan cauen tots.
- Tots dos tenen l'**habilitat del xef** (el J2, amb LB / L1). Els cors del J2 i la recàrrega de la seva habilitat es veuen a sobre del seu cap.
- L'**experiència i el nivell són de tots dos** (una sola barra; les monedes van cap al xef dret que tingui més a prop). A cada nivell **cadascú tria el seu plat**: primer el J1 (teclat i ratolí) i després el J2 (només amb el seu comandament, "J2 · Tria un plat"). Els cofres dels caps també: un per a cadascú. Els plats, els conjunts i els plats estrella de cadascú només li fan efecte a ell; el Safrà (el foc fa més mal) i els plats que alenteixen o acceleren els clients sí que valen per a tothom.

**En línia:** a la tria de mode, **Jugar en línia** → la llista de sales de la teva xarxa. Un jugador per ordinador o mòbil, fins a 4.

- **Per internet:** crea una sala **per internet** i digues el codi de 5 lletres als altres, que hi entren amb **Entrar amb codi**. Funciona amb qualsevol Wi-Fi o amb dades mòbils, i entre Android, ordinador i la versió web. Els missatges passen per un servidor petit (`Tools/Servidor`, a Cloudflare), que puja sol `.github/workflows/servidor.yml`.
- **A la mateixa xarxa:** com s'explica aquí sota, sense servidor.
- L'amfitrió prem **Crear sala** i li posa un nom (fins a 20 lletres). La sala surt sola a la llista dels altres, amb els jugadors que hi ha (p. ex. *Sala de cuina 42 · 2/4 jugadors*); la llista es refresca cada segon. Les sales que ja han començat (o plenes) surten en gris i no s'hi pot entrar.
- Els altres trien la sala (clic o A al comandament) i entren a la **sala d'espera**. Allà cada jugador tria **el seu xef** (*Canviar de xef*) i tothom veu el xef de cadascú. La dificultat la tria l'amfitrió. Quan hi són tots, l'amfitrió prem **Començar**.
- Les sales es troben per la xarxa local (difusió UDP): cal ser a la mateixa xarxa (wifi de casa o de l'institut) o en una VPN que passi la difusió, com **ZeroTier** o **Radmin VPN**.
- Si la sala no surt a la llista (una VPN que no passa la difusió, una xarxa que la bloqueja...), **Per IP...** permet escriure la IP de l'amfitrió, que surt a la seva sala d'espera.
- Tallafocs: cal deixar passar els ports **UDP 7777** (la partida) i **UDP 47777** (per trobar les sales). Per internet sense VPN, l'amfitrió ha d'obrir el 7777 (UDP) del router i els altres s'hi uneixen per IP.
- Tothom juga la mateixa partida, que es calcula al dispositiu de l'amfitrió: per això va millor que sigui un ordinador.
- **Mòbils i ordinadors** poden jugar junts si són al mateix Wi-Fi, o connectats a la zona Wi-Fi d'un dels mòbils. Amb dades mòbils cal una sala per internet. Si no surt cap sala, apagueu la VPN del mòbil; i si el Wi-Fi no té internet, també les dades mòbils.
- Cal tenir **la mateixa versió en línia** del joc: una sala d'una altra versió surt en gris i, si s'hi vol entrar, el joc diu qui s'ha d'actualitzar. Per a qui programa: quan un canvi fa que dues versions ja no puguin jugar juntes, cal pujar `NetVersio.Protocol`.
- Per provar-ho sol: fes un build, obre'l alhora que l'Editor i connecta't a `localhost`.
- La xarxa la fa **Mirror** (llicència MIT), que ja ve dins del projecte a `Assets/Mirror`: no cal instal·lar res.

### Propines, dificultat i reptes

- En acabar cada partida guanyes **propines**: punts / 25 + onada × 4, multiplicat segons la dificultat (i +10% per cada nivell del *Pot de propines* del Rebost).
- Amb les propines **desbloqueges xefs**. El Xef està obert des del principi; la resta costen: Carnisser 200, Pastisser 350, Sushiman 550 i Pizzer 800. Cada xef també té dos **vestits** per comprar (a més del Clàssic): De gala (150) i Festa major (300). Es canvien a la pantalla de triar xef.
- La **dificultat** es tria a la pantalla de triar xef (Tab o LB/RB):
  - Fàcil: +1 cor i clients més fluixos (×0,75 propines).
  - Normal: comença suau i es va complicant.
  - Difícil: més clients, més forts i més ràpids (×1,5 propines).
- La dificultat també es pot canviar a Opcions.
- Hi ha **10 reptes** que donen propines la primera vegada que els completes (botó *Reptes* o tecla R a la pantalla de triar xef).
- A més, hi ha **37 medalles** (assoliments) que també donen propines; es veuen al Receptari.

### Xefs

Després de triar el mode tries el xef. El joc recorda el que vas triar per a la propera partida.

| Xef | Punt fort | Punt feble | Habilitat (Q) |
|---|---|---|---|
| El Xef | equilibrat | cap | Ona de calor: esclat de foc al voltant que fa mal, empeny i esborra els trets (10 s) |
| El Carnisser | 4 cors i +1 de dany | més lent i dispara més a poc a poc | Ganivetada: cop a terra amb mal crític enorme que glaça (9 s) |
| El Pastisser | dispara molt ràpid i el dash es recarrega abans | només 2 cors | Glassa: glaça els clients del voltant i el terra (13 s) |
| El Sushiman | 3 trets en ventall des del principi | dispara més a poc a poc, i els trets dels costats fan menys mal | Tall de katana: travessa la sala d'una estrebada (8 s) |
| El Pizzer | pizzes que travessen els clients i tornen a la mà | llança molt més a poc a poc | Forn de llenya: un anell de foc et segueix i acaba en fogonada (14 s) |

L'habilitat fa més mal com més nivell tens, i als nivells 5, 10 i 15 millora (II, III i IV): per exemple, l'Ona de calor II en fa dues, i la Katana III fa tres talls en estrella.

### Experiència

Com a Vampire Survivors: cada client despatxat deixa **monedes de propina** a terra (els grossos i els especials, més; els caps, un munt). Passa-hi a prop i l'imant les atrau. Quan s'omple la barra de baix, **puges de nivell** i el joc s'atura per triar un plat. En acabar cada onada, les monedes que queden venen soles. Entre onades ja no hi ha plats, però **cada cap deixa un cofre** amb dos plats de regal.

### Plats: especialitats, complements i plats estrella

Com a Vampire Survivors o Brotato, no pots tenir-ho tot:
- **Especialitats** (com les armes): plats que canvien com es juga (ventall, explosions, olives, sopa, fuet, truites...). En caben **6**.
- **Complements** (com els objectes passius): millores simples (mal, velocitat, crítics, àrea...). En caben **6**.
- Tornar a triar un plat el **puja de nivell**. Amb una taula plena només surten millores dels que tens. Els de curar i de punts no ocupen espai.
- Cada plat té una **raresa** (comú, poc comú, rar o llegendari), i de tant en tant surt una **carta brillant**, que dona un nivell de regal.
- **Plats estrella**: una especialitat al nivell màxim + el seu complement (a qualsevol nivell) fan sortir una carta daurada que la transforma (per exemple, Paella mixta + Cafè sol → Paella gegant). N'hi ha 19 (cada una de les 19 especialitats en té un, i gairebé tots els complements en fan evolucionar alguna); al Receptari es veu la recepta de cada un.
- Dos plats de tipus que combinen completen un **conjunt**. N'hi ha 19.

### El Rebost

Al menú principal, el **Rebost** ven 14 millores permanents amb propines: fins a +2 cors, més crítics, llançar i caminar més ràpid, dash que es recarrega abans, més invulnerabilitat, més propines, més experiència, imant més gran, més canvis de cartes, una carta més, començar amb un complement, i +1 espai a la taula de complements i +1 a la d'especialitats.

### El Receptari

També al menú principal, el **Receptari i Bestiari** guarda tot el que has descobert entre partides, en 6 pestanyes (es canvia amb Q/E o LB/RB):
- **Plats**: els que has triat (els altres surten com a silueta amb "???") i els plats estrella amb la seva recepta.
- **Conjunts**: els que has completat, i dels altres, quins dos tipus de plat cal combinar.
- **Clients** (el **Bestiari**): tots els clients, els especials i els caps, amb quants n'has despatxat i des de quina onada surten; dels caps, també el punt feble, el millor temps i, en triar-los, tots els atacs que fan i com escapar-se'n (cal haver-los vençut un cop).
- **Receptes**: les receptes perdudes que has trobat.
- **Medalles**: les que tens i les que falten.
- **Xifres**: estadístiques de totes les partides i el millor temps contra cada cap.

### Mode infinit: hores extres

En acabar l'onada 40 pots acabar la partida o fer **hores extres** (mode infinit):
- cada onada és una hora (la 41 és la una de la matinada) i passen la nit i el dia: la llum canvia (nit blava, alba rosa, dia, posta taronja) i al HUD hi ha el rellotge;
- de nit sonen les versions fosques de les músiques de cada sala, i de dia les normals;
- cada 5 onades canvies a una sala a l'atzar (mai la mateixa), amb el cartell "HORES EXTRES · 06:00" i un cartell de pel·lícula muda segons l'hora;
- la dificultat no torna a baixar: parteix de la de la sala més difícil i puja una mica a cada sala nova;
- els caps tornen **enfurismats** (més vida, més ràpids i vermells).

### Onades especials

A partir de l'onada 3, un 30% de les onades (mai la d'un cap ni dues seguides) tenen un d'aquests 9 esdeveniments:

| Esdeveniment | Què passa |
|---|---|
| Hora punta | el doble de clients, que surten el doble de ràpid (×1,5 punts) |
| Tall de llum | se'n va la llum: només veus al teu voltant (no a la Teulada ni al Celler, que ja són foscos) |
| Client VIP | un client daurat amb corona fuig de tu: si el despatxes abans de 15 s, dona molts punts i monedes |
| Happy hour | els clients deixen premis en morir |
| Racions gegants | la meitat de clients, però enormes i resistents (×3 punts) |
| Inspecció sanitària | de tant en tant, 4 s sense poder llançar menjar (el dash i l'habilitat sí) (×1,5 punts) |
| Festa d'aniversari | pastissos per la sala: si els dispares esclaten i esquitxen; si els toques, monedes |
| Hora boja | els clients van més ràpids... i tu també corres i llances més de pressa (×1,5 punts) |
| Ressenya en directe | si acabes l'onada sense que et toquin, propines |

### Clients especials

Com a molt un 35% dels clients d'una onada són especials (es reparteixen entre els que toquen).

A partir de certes onades, alguns clients surten amb un comportament propi:

| Client | Des de | Què fa |
|---|---|---|
| El Nen | onada 3 | Petit i molt ràpid, fa ziga-zagues |
| El Golafre | onada 4 | Gros i resistent. En morir es divideix en dos de petits i ràpids |
| La Iaia | onada 5 | Lenta però amb molta vida; et llança el bolso, que et frena 2 s |
| L'Olla a pressió | onada 6 | Ràpid. A prop teu s'atura, xiula i explota. Si el mates abans, explota igual, però només fa mal als clients |
| El Turista | onada 7 | S'atura i fa una foto: el flaix t'enlluerna si és a prop (el dash ho esquiva) |
| El de la Safata | onada 8 | La safata para els trets pel davant i gira a poc a poc. Ataca'l de costat o per darrere, o trenca-la (6 cops) |
| El Repartidor | onada 9 | Apunta i surt disparat en línia recta |
| El Cambrer | onada 11 | Es queda lluny i cada 3 s cura els clients del voltant. Com a molt n'hi ha 2 alhora |
| L'Influencer | onada 12 | Es queda lluny i crida seguidors (fins a 6). Com a molt n'hi ha 2 alhora |
| El Mim | onada 14 | De tant en tant es fa gairebé invisible |

A partir de l'onada 6, de tant en tant surt un **client d'elit**: més gran, amb corona, el triple de vida i el quàdruple de punts, i amb un atac copiat d'un cap (envestida, ventall de taps, terra glaçat o esclat en morir).

Cada sala té els seus perills: taules a la Sala (es poden bolcar amb E i paren els trets); bassals d'oli que rellisquen i ampolles que esclaten a la Barra; focs a terra a la Cuina; ràfegues de vent a la Terrassa; llamps i foscor a la Teulada; bótes que rodolen i vi que frena al Celler; estalactites i fred que et glaça si et quedes quiet a la Cambra frigorífica; i al Plató, el focus en directe (els clients que hi són reben més mal), el públic que llença tomàquets i focus que cauen del sostre.

## Controls

| Acció | Teclat i ratolí | Comandament (Xbox · PlayStation) |
|---|---|---|
| Moure's | WASD o fletxes | Joystick esquerre |
| Apuntar i disparar | Ratolí + clic esquerre (mantingut) | Joystick dret (o RT · R2), amb una mica d'ajuda a apuntar |
| Dash | Espai | RB · R1 |
| Habilitat del xef | Q o clic dret | LB · L1 |
| Bolcar una taula | E | X · Quadrat |
| Veure els plats que tens | Mantenir Tab | Mantenir View · Share |
| Triar plat | Clic o 1–5 · H cura · R canvia les opcions | Creu o joystick per triar · A · Creu per agafar · X · Quadrat cura · Y · Triangle canvia |
| Triar xef | Fletxes esquerra/dreta (o A/D) o 1–5 · Fletxes amunt/avall o V vestit · Tab dificultat · R reptes · Enter o Espai per jugar · Esc enrere | Creu (amunt/avall vestit) · LB/RB dificultat · Y reptes · A o Start per jugar · B enrere |
| Hores extres, després de l'onada 40 | Enter continuar · Esc acabar | A o Start continuar · B acabar |
| Unir-se a la sala del cooperatiu local (J2) | — | Start · Select (Share) · A (Creu) al comandament del J2 |
| Pausa | Esc | Start · Options (B · Cercle per tornar) |
| Menús | Ratolí · Esc per tornar (al Receptari, Q/E canvia de pestanya) | Creu o joystick i A · Creu · B · Cercle per tornar (al Receptari, LB/RB canvia de pestanya) |

Amb comandament:
- els textos d'ajuda diuen els botons del comandament que tens connectat (Xbox, PlayStation o Switch);
- el cursor del ratolí s'amaga;
- davant del xef hi ha una mira que indica cap on apuntes;
- el comandament vibra (es pot treure al menú de pausa o a Opcions).

### Pantalla tàctil (mòbil)

Al telèfon els controls surten a la pantalla, sempre dins de la zona segura:
- a baix a l'esquerra, el joystick de moure (com més l'empenys, més corre);
- a baix a la dreta, el d'apuntar; mentre l'empenys, dispara (amb la mateixa ajuda a apuntar que el comandament). Es pot canviar per un botó;
- a la cantonada dreta, **DASH** i **HABILITAT** (s'hi veu la recàrrega) i **BOLCAR** (només amb una taula a prop);
- a dalt, **PAUSA** a la dreta i **PLATS** a l'esquerra (mantenir).

A **Opcions → Controls tàctils** (només al mòbil): com es dispara (amb el joystick; amb un botó **DISPARAR** que, mentre el mantens, apunta sol al client més proper; o tot sol, sense tocar res), mida, transparència, controls per a esquerrans i vibració. La manera de disparar també es canvia al menú de pausa. Si connectes un comandament i el fas servir, els controls s'amaguen; tornen en tocar la pantalla.

Tots els menús es fan servir amb el dit, i el botó d'enrere de l'Android torna a la pantalla anterior. Els plats es trien amb dos tocs: el primer els marca i el segon els tria. Al cooperatiu local, el J2 necessita un comandament Bluetooth.

A **Opcions → Pantalla i rendiment** es pot triar la mida dels personatges (normal, grans o molt grans: com més grans, menys tros de sala es veu), entre 60 i 30 fotogrames per segon, la resolució del joc (100% o 80%) i un mesurador a la pantalla. Al mòbil, el filtre de pel·lícula antiga comença apagat; es pot encendre a Opcions o a la pausa.

Si surts del joc, et truquen o bloqueges el mòbil, la partida es pausa sola. En línia no: els altres continuen jugant, i si trigues més d'uns 10 segons es perd la connexió (si ets l'amfitrió, la partida s'acaba per a tothom: millor que la sala la creï un ordinador). Al menú principal, el botó d'enrere dues vegades tanca el joc.

### Opcions i accessibilitat

A **Opcions** (menú principal) hi ha: volum general, música i efectes de so per separat, filtre de pel·lícula antiga, vibració del comandament, pantalla completa, dificultat i tutorial, i les pàgines de Controls, Accessibilitat i Crèdits.

A la pàgina d'**Accessibilitat**:
- **Sacseig de pantalla**: normal, la meitat o cap.
- **Flaixos de pantalla**: si es treuen, els flaixos (el del Turista, els de les presentacions dels caps...) són molt més suaus.
- **Textos flotants grans**: avisos, frases dels caps i números de mal més grans.
- **Avisos dels atacs més marcats**: els cercles d'avís dels atacs es veuen més.

El menú de pausa també permet canviar el filtre i la vibració i tornar a veure el tutorial.

### Mode de prova (només a l'Editor i a les *Development Build*)

| Tecla | Què fa |
|---|---|
| F1 | Mostra / amaga el quadre |
| F2 | Salta l'onada |
| F3 | Salta al proper cap |
| F4 | Llista de plats (clica'n un per agafar-lo) |
| F5 | Cura tots els cors |
| F6 | Invencible sí / no |
| F7 | Obre ara la pantalla de triar plat |
| F8 | Fa sortir un client especial de cada tipus |
| F9 | La propera onada tindrà un esdeveniment (cada cop que el prems, en tria un altre) |
| F10 | +500 propines |
| F11 | Puja un nivell (amb Shift, cinc) |
| F12 | Diagnòstic del comandament (botons i joysticks que detecta) |
| Maj+F12 | Controls tàctils a l'ordinador sí / no, amb el ratolí fent d'un dit (funciona a totes les pantalles) |

## Obrir el projecte

1. Instal·la **Unity 6000.6.0f1** amb Unity Hub (la versió és a `ProjectSettings/ProjectVersion.txt`).
2. A Unity Hub: *Add → Add project from disk* i tria aquesta carpeta.
3. Obre l'escena `Assets/Scenes/MainMenu.unity` i prem Play.

Per fer el build: *File → Build Profiles*. Les escenes ja estan a la llista en aquest ordre: MainMenu, Story, Game, GameOver i Win.

### Versió web (iPhone)

Cada cop que es fusiona a `main` un canvi del joc, `.github/workflows/web.yml` el publica a <https://ikpe920.github.io/Estem-Tancats/>. A l'iPhone: obre'l amb Safari, toca el botó de compartir i **Afegir a la pantalla d'inici**. En línia, només s'hi pot jugar per internet (amb codi).

### APK automàtic (Android)

Cada cop que es fusiona a `main` un canvi del joc, GitHub genera l'APK (`.github/workflows/apk-android.yml`) i el penja a la release **mobil**: <https://github.com/Ikpe920/Estem-Tancats/releases/tag/mobil>. També es pot llançar a mà a *Actions → APK d'Android → Run workflow*.

Necessita quatre secrets del repositori (*Settings → Secrets and variables → Actions*); si en falta algun, no genera res i ho avisa:

| Secret | Què és |
|---|---|
| `UNITY_LICENSE` | Tot el text del fitxer `C:\ProgramData\Unity\Unity_lic.ulf` |
| `UNITY_EMAIL` i `UNITY_PASSWORD` | El compte de Unity |
| `ANDROID_KEYSTORE_BASE64` | La clau que signa l'APK, en base64: contrasenya `android` i àlies `androiddebugkey`. Si es canvia, cal desinstal·lar el joc del mòbil un cop. Un APK fet amb Unity en un ordinador té una altra clau i no s'instal·la a sobre |
| `ANDROID_PLAY_KEYSTORE_BASE64` i `ANDROID_PLAY_KEYSTORE_PASS` | Opcionals: la clau de pujada de Google Play (àlies `pujada`), per generar l'AAB |

Al menú principal, a dalt a la dreta, surt la versió i, a l'Android, el número de compilació (la data i l'hora UTC): el més gran és el més nou.

Per publicar una versió bona (v1.1...): *Actions → Publicar una versió → Run workflow*. Com repartir el joc i com pujar-lo a Google Play: [docs/PUBLICAR.md](docs/PUBLICAR.md). Política de privacitat: [docs/PRIVADESA.md](docs/PRIVADESA.md).

### Windows, Linux i Mac automàtics

Alhora que l'APK, GitHub genera també el joc per a ordinador (`.github/workflows/ordinador.yml`) i el penja a la release **ordinador**: <https://github.com/Ikpe920/Estem-Tancats/releases/tag/ordinador>. Fa servir els mateixos secrets de Unity, i també es pot llançar a mà a *Actions → Joc per a ordinador → Run workflow*. Windows i Linux es pengen alhora; el de Mac, una mica després, quan GitHub té un Mac lliure per signar-lo.

Cal descomprimir el fitxer sencer abans d'obrir el joc. El primer cop, el Windows i el Mac avisen que no en coneixen l'autor: al Windows, *Més informació → Executa igualment*; al Mac, *Configuració del Sistema → Privacitat i seguretat → Obrir igualment*.

## Estructura

```
Assets/
  Scenes/      MainMenu → Story → Game → GameOver / Win
  Mirror/      la llibreria de xarxa Mirror 96.11.6 (sense els exemples ni les proves; no s'ha de tocar)
  Scripts/     tot el codi del joc (en general, un sistema per fitxer)
  Prefabs/     clients, caps i projectils
  Resources/   fons dels actes (Actes/), plats (Dishes/), xefs (Chefs/), retrats (Portraits/), clients especials (Enemies/),
               caps afegits per codi (Bosses/), fotogrames de caminar (Walk/), so i música (Audio/)
               i efectes, perills i decorat (Fx/, DishFx/, Hazards/, Decor/...)
  Sprites/     la resta de gràfics
```

Scripts principals:

- `WaveSpawner`: les onades, els caps (els de les onades 5 a 25 són a l'escena; el Sommelier, el Gelater, la Crítica de la tele i el Fantasma s'afegeixen per codi) i el final de la partida.
- `ActManager`: el canvi d'acte (fons, dificultat i clients de cada sala).
- `BoonManager`: els plats (tries un plat cada cop que puges de nivell; els caps deixen un cofre amb dos plats) i la pantalla de triar-los. `NewDishes`: les especialitats noves i els plats estrella (`Evo`). `XpCoin`: les monedes d'experiència que deixen els clients.
- `SetBonuses`: els conjunts de plats.
- `PlayerMovement`, `PlayerShooting` i `PlayerHealth`: el xef (amb la caiguda i el reviure del cooperatiu). `PlayerRef` dona accés ràpid al jugador principal i a la llista de tots els jugadors (`All`, `Nearest`...). `PlayerControls`: els controls de cada jugador; `FontsControls`: d'on surten (teclat i ratolí, comandament, pantalla tàctil). `ControlsTactils`: els joysticks i els botons de la pantalla del mòbil; `Vibracio`: la vibració del telèfon. `CicleVida`: què passa en sortir del joc i tornar-hi (desar, pantalla encesa, connexió). `XarxaLocal`: l'adreça Wi-Fi del telèfon. `Versio`: la versió que es veu al menú; la icona (`Assets/Icona`) es genera amb `python3 Tools/SpriteGen/icona.py`.
- `CoopLobbyScreen`, `CoopLocal` i `CoopPlayerUI`: el cooperatiu al mateix ordinador (la sala on s'uneix el J2, fer-lo sortir en començar la partida, i els cors, l'etiqueta i la recàrrega de l'habilitat del company). Els plats del J2 els porta un segon `BoonManager` (`BoonManager.CreateFor`).
- `NetRelay`: el transport de Mirror de les sales per internet.
- `NetGame`, `EstemNetworkManager`, `NetPlayer` i `NetLobbyScreen`: el cooperatiu en línia (la porta d'entrada que fan servir els menús, el gestor de xarxa de Mirror, el xef de cada jugador a la xarxa i la sala d'espera).
- `Enemy`: els clients. `EnemyVariants` en fa els clients especials.
- `BossBrain`: el comportament de cada cap (atacs, 2a fase i punt feble), una classe per cap (`BossCriticBrain`, `BossDrunkBrain`...). `BossProves` en té les proves (els seus números són a `ProvaXifres`). `BossIntroScreen` és el cartell de presentació i `BossManager`, la barra de vida. Els scripts antics `BossMelee`, `BossCharger`, `BossSummoner`, `BossTeleporter` i `BossPhases` ja no es fan servir.
- `HazardManager` i `NewRoomHazards`: els perills de cada sala.
- `ScoreManager` i `RunStats`: els punts, les ratxes i el rècord.
- `AudioManager`: els efectes de so (`AudioManager.Play("nom")`) i la música de cada escena i cada acte. Els sons i la música es generen amb `Tools/AudioGen` (necessita `numpy`, i `ffmpeg` per a la música): `python3 cartoon_sfx.py ../../Assets/Resources/Audio/Sfx` i `python3 swing.py ../../Assets/Resources/Audio/Music` des d'aquella carpeta (més detalls al seu `README.md`).
- Personatges: tots els xefs, clients i caps es dibuixen amb `Tools/SpriteGen/characters.py` (i els projectils i els cors amb `items.py`) (estil dibuixos animats dels anys 30, 64x64). Per canviar-ne un, toca el seu diccionari a `CHARACTERS` i torna a executar l'script: `python3 Tools/SpriteGen/characters.py` (necessita Pillow). A la mateixa carpeta hi ha els generadors dels plats (`dishes.py`), els retrats (`portraits.py`), els fons (`backgrounds.py`) i la resta de gràfics; la majoria accepten un nom de fitxer `.png` com a argument per fer, a més, una làmina per veure'ls.
- `Iris`: la transició del cercle negre entre escenes (i al voltant del xef quan mor). Per canviar d'escena, fes servir `Iris.LoadScene(...)` en lloc de `SceneManager.LoadScene`.
- `CartoonAnim` (`Squash` i `CartoonDeath`): les animacions de dibuix animat. `Squash.Kick(objecte, x, y)` aixafa i estira amb una molla (només visualment, no toca la física); els clients surten volant girant en morir.
- `Intertitle`: els cartells de pel·lícula muda (en començar, en canviar de sala, al torn de nit, en morir i en guanyar). Els textos són a `Intertitle.ActIntro`, `Opening`, `GameOverText` i `WinText`.
- `OptionsScreen` i `GameSettings`: la pantalla d'Opcions del menú principal (volum general, música i efectes per separat, filtre, vibració, pantalla completa, dificultat i tutorial) i les pàgines de Controls, Accessibilitat (`Accessibility`) i Crèdits.
- `FilmFilter`: el filtre de pel·lícula antiga (sèpia a la càmera; gra, ratlles, pols i parpelleig per sobre de tot). S'encén i s'apaga al menú de pausa o a Opcions.
- `StoryBackdrop`: el fons animat de la pantalla de la història (el restaurant de nit, el cartell "TANCAT", els llums i els clients que envolten el xef).
- `WalkAnimator`: l'animació de caminar (alterna l'sprite amb els fotogrames de `Resources/Walk/<sprite>_1` i `_2`).
- `GamepadInput`: detecta si es juga amb comandament, els noms dels botons, la vibració i la selecció de botons als menús.
- `ChefRoster` i `ChefSelectScreen`: els xefs que es poden triar (i els vestits) i la pantalla per triar-los. `ChefAbility`: l'habilitat de cada xef.
- `ModeSelectScreen`, `BossRush` i `DailyChallenge`: la tria de mode, el Menú degustació i el Repte del dia.
- `Progression`, `Rebost`, `Achievements`, `Codex` i `LostRecipes`: propines, reptes i xefs desbloquejats, el Rebost, les medalles, el Receptari i les receptes perdudes.
- `WaveEvents`, `EnemyVariants`, `NewClients` i `EliteClients`: els esdeveniments de les onades i els clients especials i d'elit.
- `PauseMenu`, `TutorialHints`, `OffscreenIndicators`, `DebugMode`, `HitStop` i `CameraFX`: es creen sols o es criden des de qualsevol lloc. No cal posar-los a cap escena.

Els noms de les escenes són a `SceneNames.cs`. Si en reanomenes una, canvia-la allà i a la llista del build.

## Problemes coneguts i millores futures

- **La càmera no és *pixel-perfect***: els sprites són a 64 píxels per unitat i la càmera té mida ortogràfica 5, de manera que l'escala en pantalla no és un nombre enter i, segons la resolució, alguns píxels es veuen una mica desiguals. Es podria arreglar amb el component *Pixel Perfect Camera*.
- **No hi ha capes de física separades**: tot és a la capa *Default* i els xocs es filtren per codi. Fer capes (jugador, clients, trets...) i configurar-ne la matriu de col·lisions seria més net i més ràpid.
- **No hi ha tests automàtics**: les comprovacions de compilació s'han fet fora de l'Editor, i cal obrir el projecte a Unity per confirmar que compila net abans de fer el build.
