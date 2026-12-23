# Com repartir i publicar el joc

Dos camins: ara, **un APK per als amics**; més endavant, **Google Play**.

Els requisits de Google es van consultar el **23 de desembre de 2026** i canvien sovint. Els marcats amb ⚠️ no s'han pogut comprovar a la pàgina oficial (o només en un resum del cercador): mira'ls abans de refiar-te'n.

## 1. Un APK per als amics

### Quin APK passar

| | On és | Quan canvia |
|---|---|---|
| **De prova** | [release *mobil*](https://github.com/Ikpe920/Estem-Tancats/releases/tag/mobil) | sol, cada cop que es fusiona un canvi del joc a `main` |
| **Versió bona** (v1.1, v1.2...) | [releases/latest](https://github.com/Ikpe920/Estem-Tancats/releases/latest) | quan la publiques tu |

Per publicar una versió bona: *Actions → Publicar una versió → Run workflow*, escriu el número (p. ex. `1.1`, sense la v) i espera uns 20 minuts. El número ha de ser nou. Després, aquest enllaç baixa sempre l'última versió bona:

`https://github.com/Ikpe920/Estem-Tancats/releases/latest/download/EstemTancats.apk`

### Què han de fer els amics

1. Obrir l'enllaç amb el mòbil (Android 8 o més nou, de 64 bits) i baixar l'APK.
2. Obrir-lo. El primer cop, l'Android demana permís per instal·lar aplicacions des del navegador: *Configuració → Permetre*.
3. Si Play Protect avisa que no coneix l'aplicació, *Més detalls → Instal·la igualment*.

Per actualitzar, el mateix: s'instal·la a sobre i **la partida es conserva**. Si desinstal·len el joc, es perd.

### ⏰ El 2027 això canvia: la verificació de desenvolupadors

A partir del **gener de 2027**, i de mica en mica a tots els països, els Android amb Google només deixaran instal·lar **i actualitzar** aplicacions registrades per un desenvolupador verificat, també les de fora de Google Play ([anunci de Google, 19/11/2026](https://developer.android.com/blog/posts/android-developer-verification-2027)). No diu quin dia toca a cada país. Opcions:

- **Compte de distribució limitada** (gratuït, per a estudiants i aficionats, sense document d'identitat): fins a **50 mòbils**, i cada amic ha d'autoritzar el seu amb un QR o un enllaç. Cal un compte de Google amb verificació en dos passos i un perfil de pagaments. [Com funciona](https://developer.android.com/developer-verification/guides/limited-distribution). És el que encaixa ara mateix, i després es pot passar a un compte complet.
- **Compte de Google Play** (25 $): serveix també per registrar els APK de fora de la botiga.
- Sense registrar res: cada amic ha d'activar el «flux avançat» del seu mòbil, que fa esperar 24 hores.

Cal registrar el nom del paquet (`com.estemtancats.joc`) i la clau que signa l'APK. Un paquet pot tenir més d'una clau. ⚠️ No s'ha pogut comprovar si accepten una clau de proves (*Android Debug*) com la d'ara: val la pena provar-ho aviat.

### Els números de versió

Al menú principal, a dalt a la dreta, surt per exemple **v1.1 (261223140)**:

- **v1.1** és la versió. Els APK de prova porten la del projecte (*Project Settings → Player → Version*, ara 1.0).
- **(261223140)** és el número de compilació: la data i l'hora UTC en què es va generar (any 26, mes 12, dia 23, les 14 h i la desena de minuts). Per saber quin APK és més nou, mira aquest.

L'Android no deixa instal·lar un APK amb un número més petit que el que ja hi ha. Com que el número és la data, els de GitHub sempre s'instal·len a sobre dels anteriors, també dels primers, que tenien l'1.

**Els APK fets amb Unity al teu ordinador** porten el número 1, i no s'instal·len a sobre d'un de GitHub: ni pel número ni, normalment, per la clau. Cal desinstal·lar el joc abans (i es perd la partida). Per provar coses al teu mòbil, fes servir l'APK de prova. No posis a Unity un número més gran que el de GitHub: després els de GitHub no s'hi instal·larien.

### La clau dels amics

Els APK de prova i les versions bones se signen amb la mateixa clau (secret `ANDROID_KEYSTORE_BASE64`), i per això l'un actualitza l'altre. **Guarda'n una còpia fora de GitHub**: un secret no es pot tornar a llegir. Si es perd, tothom haurà de desinstal·lar el joc per poder actualitzar-lo.

## 2. Google Play

Ordre recomanat: compte → clau de pujada → AAB → fitxa → prova tancada → producció. Compta, com a mínim, **tres o quatre setmanes**.

### 2.1 El compte de desenvolupador

- A [play.google.com/console](https://play.google.com/console), compte **personal**. Costa **25 $ un sol cop**.
- Google verifica la identitat amb un document oficial, i als comptes personals nous els demana comprovar que tenen un mòbil Android. ⚠️ Cal tenir 18 anys.
- A la botiga es veuen el **nom legal**, el país i un correu de contacte del titular; si guanyes diners amb l'aplicació, també l'adreça completa. Decideix abans qui serà el titular i obre un correu només per a això.

### 2.2 La clau de pujada

Hi ha dues claus:

- La **clau de signatura** la crea i la guarda Google (*Play App Signing*). És la que porten els jocs instal·lats des de Play.
- La **clau de pujada** la crees tu, i demostra que l'AAB és teu. Si es perd, es pot demanar canviar-la des de la Play Console.

No facis servir la clau dels amics: és una clau de proves, amb una contrasenya que sap tothom. Crea'n una de nova en un ordinador amb Java (Unity en porta un: `...\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe`):

```
keytool -genkeypair -keystore pujada.keystore -alias pujada -keyalg RSA -keysize 2048 -validity 10000
```

- Contrasenya: llarga, només amb lletres i números, i la mateixa per a la clau i el magatzem.
- El nom que et demana queda dins del certificat: pots posar-hi «Estem Tancats».
- L'àlies ha de ser `pujada`.

Passa-la a base64 (PowerShell):

```
[Convert]::ToBase64String([IO.File]::ReadAllBytes("pujada.keystore")) | Set-Clipboard
```

Crea dos secrets a *Settings → Secrets and variables → Actions*:

| Secret | Què és |
|---|---|
| `ANDROID_PLAY_KEYSTORE_BASE64` | el text que acabes de copiar |
| `ANDROID_PLAY_KEYSTORE_PASS` | la contrasenya |

Guarda `pujada.keystore` i la contrasenya en dos llocs segurs. **No els posis mai al repositori: és públic.**

### 2.3 L'AAB

Google Play no vol APK, sinó AAB. Amb els dos secrets posats, *Publicar una versió* el genera després de l'APK: és al final de la pàgina de l'execució, a *Artifacts → aab* (es guarda 14 dies). Descomprimeix el zip i puja l'`.aab` a la Play Console. Cada pujada necessita un número de compilació nou, i d'això se n'encarrega el workflow.

- **Nivell d'API**: des del 31/8/2026, les aplicacions noves han d'apuntar a l'**API 36** (Android 16) o més ([requisit](https://developer.android.com/google/play/requirements/target-sdk)). El joc ja hi apunta: comprovat a l'APK del 23/12/2026. Està fixat a la 36 (*Project Settings → Player → Target API Level*), i Google n'acostuma a demanar una de nova cada agost. **Abans de pujar-lo a la 37:** a l'Android 17, el joc haurà de demanar el permís `ACCESS_LOCAL_NETWORK`, i sense això el mode en línia deixarà de funcionar ([detalls](https://developer.android.com/privacy-and-security/local-network-permission)).
- **Pes**: l'APK ocupa uns 40 MB, molt per sota del límit.

El joc de Play i l'APK dels amics porten claus diferents: **no s'actualitzen l'un a l'altre**. Per passar a la versió de Play cal desinstal·lar l'APK, i es perd la partida.

### 2.4 La prova tancada (obligatòria)

Als comptes personals creats després del 13/11/2023, abans de publicar per a tothom cal una prova tancada amb **12 persones com a mínim, apuntades 14 dies seguits** ([requisit](https://support.google.com/googleplay/android-developer/answer/14151465)).

1. *Testing → Closed testing*: puja l'AAB i afegeix els correus de Google dels provadors.
2. Passa'ls l'enllaç. S'hi han d'apuntar i instal·lar el joc des de Play. Busca'n uns quants més de 12, per si algú se'n va.
3. Als 14 dies, *Apply for production*: Google et pregunta què t'han dit i què has canviat. Apunta-ho mentre dura la prova.

### 2.5 Els formularis (*App content*)

- **Política de privacitat**: cal un enllaç públic, encara que el joc no reculli res. Serveix [`docs/PRIVADESA.md`](PRIVADESA.md) a GitHub, **després d'omplir-hi el contacte**.
- **Seguretat de les dades**: abans, decideix què fas amb el diagnòstic de Unity (just a sota). Amb el diagnòstic apagat, la resposta prevista és que el joc no recull ni comparteix dades: el que es guarda es queda al mòbil, i el joc en línia va directament d'un dispositiu a l'altre, sense servidor. Si es queda encès, cal declarar informes d'error i diagnòstics. ⚠️ Llegeix les definicions del formulari abans de contestar: el responsable de la resposta ets tu.
- **Anuncis**: no. **Compres**: no (les propines es guanyen jugant).
- **Classificació per edats**: un qüestionari (IARC). Digues la veritat: violència de dibuixos animats, sense sang; referències a l'alcohol (el Borratxo, el Sommelier, la Barra, el Celler, i plats com el Vermut o la Ratafia); es pot jugar amb altres persones en xarxa, sense xat, però amb un nom de sala que escriu l'amfitrió.
- **Públic objectiu**: si marques edats de menys de 13 anys, s'apliquen també les normes per a famílies, més estrictes.

**El diagnòstic de Unity.** El projecte té el diagnòstic del motor activat i està vinculat a Unity Cloud: el joc pot enviar informes d'error i dades tècniques del mòbil a Unity. Ningú no ho fa servir. Per apagar-ho: *Project Settings → Diagnostics*, desactiva-ho (o posa `m_EngineDiagnosticsEnabled: 0` a `ProjectSettings/UnityConnectSettings.asset`), genera un APK nou i treu l'apartat «Dades tècniques per a Unity» de la política de privacitat.

### 2.6 La fitxa de la botiga

**Nom** (màxim 30 caràcters): `Estem Tancats`

**Descripció breu** (màxim 80):

```
El restaurant ja ha tancat, però els clients no marxen. Fes-los fora a cops!
```

**Descripció completa** (màxim 4000):

```
Ets el xef d'un restaurant que ja ha tancat. Però els clients no marxen. Te'ls has de treure de sobre a cops de menjar, sala per sala, fins a la teulada.

Estem Tancats és un joc d'acció 2D d'onades, en català, amb aire de dibuixos animats dels anys 30 i música de swing.

UN SERVEI QUE NO S'ACABA MAI
• 40 onades repartides en 8 sales: la Sala, la Barra, la Cuina, la Terrassa, la Teulada, el Celler, la Cambra frigorífica i el Plató. Cada una té els seus perills.
• 8 caps, amb atacs propis, una segona fase i un punt feble: del Crític gastronòmic a la Crítica de la tele.
• Clients de tota mena: el Nen que fa ziga-zagues, la Iaia que llança el bolso, el Turista que t'enlluerna amb el flaix, l'Influencer que crida seguidors...
• Onades especials: hora punta, tall de llum, inspecció sanitària, festa d'aniversari...
• I, si en vols més, les hores extres: un mode infinit on passen la nit i el dia.

CUINA LA TEVA PARTIDA
• Cada cop que puges de nivell tries un plat: paella, fuet, olives farcides, sopa de galets, truita de patates...
• Combina plats per completar 19 conjunts amb efectes especials.
• Porta una especialitat al màxim i ajunta-la amb el seu complement per aconseguir un dels 19 plats estrella.

CINC XEFS
El Xef, el Carnisser, el Pastisser, el Sushiman i el Pizzer. Cadascun amb el seu punt fort, el seu punt feble, una habilitat pròpia i vestits per desbloquejar.

MÉS MODES
• Menú degustació: només caps, l'un darrere l'altre i contra rellotge.
• Repte del dia: 15 onades amb una regla que canvia cada dia i és la mateixa per a tothom.
• Cooperatiu per a 2 jugadors al mateix dispositiu (el segon jugador necessita un comandament).

SEMPRE HI HA ALGUNA COSA PER DESCOBRIR
• Millores permanents al Rebost.
• Un Receptari i Bestiari que s'omple amb tot el que vas trobant.
• 38 medalles, 10 reptes i 8 receptes perdudes. I diuen que qui en troba prou rep una visita...

COM VULGUIS
• Controls tàctils amb mida i transparència ajustables, mode per a esquerrans i apuntat automàtic.
• Compatible amb comandament.
• Tres dificultats i opcions d'accessibilitat: menys sacseig, flaixos més suaus, textos més grans i avisos més marcats.

Sense anuncis i sense compres. Les propines es guanyen jugant.
```

El joc en línia no hi surt: afegeix-lo quan l'hagis provat bé entre mòbils.

⚠️ No s'ha pogut comprovar que la fitxa es pugui fer en català com a idioma principal: mira-ho a la llista d'idiomes en crear l'aplicació.

### 2.7 Les imatges

| Imatge | Mida i format | Estat |
|---|---|---|
| Icona | 512 × 512, PNG de 32 bits, fins a 1 MB | feta: [`docs/botiga/icona-512.png`](botiga/icona-512.png) |
| Gràfic destacat | 1024 × 500, JPEG o PNG sense transparència | **falta** |
| Captures de mòbil | mínim 2 (recomanat, 4 o més), apaïsades 16:9, p. ex. 1920 × 1080, JPEG o PNG sense transparència, fins a 8 MB | **falten** |
| Captures de plegables | mínim 3: una d'1:1, una de 4:3 i una de 16:10, de 960 a 3840 px per costat. **Obligatòries des de l'abril de 2027** ([anunci](https://developer.android.com/blog/posts/elevating-game-quality-foldables-large-screens-google-play)) | **falten** |
| Captures de tauleta | 16:9, de 1080 a 7680 px per costat | opcionals |
| Vídeo de YouTube | apaïsat | opcional |

Idees per a les captures: una onada plena de clients, un cap amb el seu cartell, la tria de plats, la tria de xef, el mode de nit i el Receptari. Es poden fer amb el mateix mòbil o amb la vista *Game* de Unity a la mida exacta.

Des de l'**agost de 2027**, a més, els jocs hauran de complir uns mínims en pantalles grans i plegables (pantalla completa, res tapat i que no es perdi la partida en plegar el mòbil).

## Abans de repartir una versió

- [ ] L'APK de prova funciona al teu mòbil: menú, una partida, sortir i tornar.
- [ ] Al menú surt el número nou, i la icona és la del xef.
- [ ] S'ha instal·lat a sobre de l'anterior i la partida hi és.
