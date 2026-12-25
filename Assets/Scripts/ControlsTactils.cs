using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// =====================================================================
//  CONTROLS TÀCTILS (mòbil)
// =====================================================================
// Dos joysticks fixos a baix: l'esquerre mou el xef i el dret apunta i dispara (o, segons l'opció "Disparar", el botó
// DISPARAR, que apunta sol, o res si el xef dispara tot sol). Al voltant del dret hi ha els botons:
// DASH, HABILITAT i BOLCAR. A dalt, PAUSA i PLATS (mantenir).
// L'objecte només existeix si Plataforma.Tactil; FontTactil llegeix d'aquí el que fan els dits.
//
// Cada dit se segueix pel seu número (touchId): el que fa es decideix on toca, i ho fa fins que s'aixeca. Un dit que
// ha tocat amb els controls amagats (per tancar una pantalla, per exemple) no fa res fins que es torna a posar.
// Va abans que tots els altres scripts (-200) però després de l'EventSystem (-1000): el que es prem aquest
// fotograma ho veuen tots, un sol cop.
[DefaultExecutionOrder(-200)]
public class ControlsTactils : MonoBehaviour
{
    public enum Boto { Dash, Habilitat, Bolcar, Pausa, Plats, Disparar }
    const int NumBotons = 6;

    // com es dispara (els números es desen: no els canviïs)
    public enum ModeDispar { Joystick = 0, Sol = 1, Boto = 2 }
    const int MaxDits = 11;             // els 10 de la pantalla i, en mode de prova, el ratolí
    const float RadiPalanca = 120f;     // en píxels de referència (1920x1080)
    const float MargePalanca = 1.7f;    // el joystick s'agafa fins a aquesta distància del centre (en radis): amb el dit no s'afina

    static ControlsTactils instancia;
    static int tocFrame = -1;
    static readonly int[] premutFrame = new int[NumBotons];

    // ---------- EL QUE LLEGEIX EL JOC ----------

    // el joystick de moure (0 a 1, ja sense la zona morta) i el d'apuntar (0 a 1, tal com és)
    public static Vector2 Moviment { get; private set; }
    public static Vector2 Punteria { get; private set; }
    public static bool PlatsMantingut { get; private set; }
    public static bool Premut(Boto b) { return instancia != null && premutFrame[(int)b] == Time.frameCount; }

    // la pausa no s'obre durant una pausa d'impacte: el toc s'espera una mica perquè no es perdi
    static float pausaFins;
    public static bool PausaPremuda(bool menuObert)
    {
        if (menuObert) pausaFins = 0f;
        return Time.unscaledTime < pausaFins;
    }

    // un dit acaba de tocar la pantalla: a les pantalles que passen amb un clic (sempre fals si no és tàctil)
    public static bool Toc => tocFrame == Time.frameCount;

    // el xef apunta i dispara sol
    public static bool ApuntaSol => Tactil(ModeDispar.Sol);
    // el xef apunta sol, però només dispara mentre es manté el botó DISPARAR
    public static bool ApuntaAmbBoto => Tactil(ModeDispar.Boto);
    public static bool DisparMantingut { get; private set; }
    static bool Tactil(ModeDispar m) { return instancia != null && instancia.dispar == m && GamepadInput.Mode == GamepadInput.ControlMode.Tactil; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instancia = null;
        tocFrame = -1;
        pausaFins = 0f;
        for (int i = 0; i < NumBotons; i++) premutFrame[i] = -1;
        Moviment = Punteria = Vector2.zero;
        PlatsMantingut = DisparMantingut = false;
    }

    // crea o treu els controls segons Plataforma.Tactil (en arrencar, i en canviar el mode de prova)
    public static void Sincronitza()
    {
        if (Plataforma.Tactil == (instancia != null)) return;
        if (instancia != null)
        {
            instancia.Allibera();
            Destroy(instancia.gameObject);
            instancia = null;
            return;
        }
        GameObject go = new GameObject("ControlsTactils");
        DontDestroyOnLoad(go);
        instancia = go.AddComponent<ControlsTactils>();
    }

    // ---------- OPCIONS (pàgina "Controls tàctils") ----------

    // la clau és la de l'antic "Apuntat automàtic": qui el tenia posat el conserva
    public static ModeDispar OpcioDispar
    {
        get { return (ModeDispar)Mathf.Clamp(PlayerPrefs.GetInt("tactil_auto", 0), 0, 2); }
        set { Desa("tactil_auto", (int)value); }
    }
    public static string NomDispar => OpcioDispar == ModeDispar.Joystick ? "Amb joystick" : OpcioDispar == ModeDispar.Boto ? "Botó, apunta sol" : "Tot sol";
    // joystick → botó → automàtic
    public static void CanviaDispar()
    {
        OpcioDispar = OpcioDispar == ModeDispar.Joystick ? ModeDispar.Boto : OpcioDispar == ModeDispar.Boto ? ModeDispar.Sol : ModeDispar.Joystick;
    }
    // 0 = petita, 1 = normal, 2 = gran
    public static int OpcioMida
    {
        get { return Mathf.Clamp(PlayerPrefs.GetInt("tactil_mida", 1), 0, 2); }
        set { Desa("tactil_mida", value); }
    }
    // en tant per cent: 0, 25, 50 o 75
    public static int OpcioTransparencia
    {
        get { return Mathf.Clamp(PlayerPrefs.GetInt("tactil_transparencia", 25), 0, 75); }
        set { Desa("tactil_transparencia", value); }
    }
    public static bool OpcioEsquerrans
    {
        get { return PlayerPrefs.GetInt("tactil_esquerrans", 0) == 1; }
        set { Desa("tactil_esquerrans", value ? 1 : 0); }
    }

    static void Desa(string clau, int valor)
    {
        PlayerPrefs.SetInt(clau, valor);
        PlayerPrefs.Save();
        if (instancia != null) instancia.LlegeixOpcions();
    }

    private ModeDispar dispar;
    private bool esquerrans;
    private float mida = 1f;

    void LlegeixOpcions()
    {
        dispar = OpcioDispar;
        esquerrans = OpcioEsquerrans;
        mida = OpcioMida == 0 ? 0.85f : OpcioMida == 2 ? 1.25f : 1f;
        grup.alpha = 1f - OpcioTransparencia / 100f;
        Allibera(); // els costats poden haver canviat
        Colloca();
    }

    // ---------- VIDA DE L'OBJECTE ----------

    private bool escenaJoc;

    void Awake()
    {
        Construeix();
        LlegeixOpcions();
        escenaJoc = SceneManager.GetActiveScene().name == SceneNames.Game;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instancia == this) instancia = null;
    }

    void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        escenaJoc = s.name == SceneNames.Game;
        Allibera();
        Colloca();
    }

    void OnApplicationFocus(bool focused) { if (!focused) Allibera(); }
    void OnApplicationPause(bool paused) { if (paused) Allibera(); }

    // ---------- ELS DITS ----------

    struct Dit
    {
        public int id;          // el touchId de l'últim toc d'aquest lloc
        public bool baix;
        public Vector2 pos;
    }

    private readonly Dit[] dits = new Dit[MaxDits];
    private int ditMou = -1, ditApunta = -1, ditPlats = -1, ditDispara = -1; // quin dit porta cada cosa (-1: cap)
    private int idRatoli;

    // ho deixa anar tot; els dits que encara toquen no tornen a fer res fins que s'aixequen
    void Allibera()
    {
        ditMou = ditApunta = ditPlats = ditDispara = -1;
        pausaFins = 0f;
        for (int i = 0; i < NumBotons; i++) premutFrame[i] = -1;
        Moviment = Punteria = Vector2.zero;
        PlatsMantingut = DisparMantingut = false;
    }

    void Update()
    {
        MiraPantalla();
        MiraEstat();
        LlegeixDits();
        Moviment = Palanca(ditMou, baseMou, pomMou);
        float m = Moviment.magnitude;
        if (m > 0f)
            Moviment = m <= PlayerControls.MoveDeadZone ? Vector2.zero
                : Moviment / m * Mathf.Lerp(0.3f, 1f, Mathf.InverseLerp(PlayerControls.MoveDeadZone, 0.9f, m));
        Punteria = Palanca(ditApunta, baseApunta, pomApunta);
        PlatsMantingut = ditPlats >= 0;
        DisparMantingut = ditDispara >= 0;
        if (visible) Dibuixa();
    }

    void LlegeixDits()
    {
        Touchscreen ts = Touchscreen.current;
        int n = ts != null ? Mathf.Min(ts.touches.Count, MaxDits - 1) : 0;
        for (int i = 0; i < MaxDits - 1; i++)
        {
            if (i >= n) { Mira(i, 0, false, Vector2.zero); continue; }
            TouchControl t = ts.touches[i];
            Mira(i, t.touchId.ReadValue(), t.isInProgress, t.position.ReadValue());
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // mode de prova: el ratolí fa d'un dit
        Mouse ms = Plataforma.Prova ? Mouse.current : null;
        if (ms != null && ms.leftButton.wasPressedThisFrame) idRatoli++;
        Mira(MaxDits - 1, idRatoli, ms != null && ms.leftButton.isPressed, ms != null ? ms.position.ReadValue() : Vector2.zero);
#endif
    }

    // un lloc de la pantalla tàctil: l'Input System hi deixa l'últim toc (acabat) fins que n'hi ha un de nou
    void Mira(int i, int id, bool baix, Vector2 pos)
    {
        bool nou = id != 0 && (id != dits[i].id || (baix && !dits[i].baix));
        if (dits[i].baix && (nou || !baix)) Aixeca(i); // s'ha aixecat, o el sistema l'ha cancel·lat
        if (nou)
        {
            dits[i].id = id;
            Comenca(i, pos);
            if (!baix) Aixeca(i); // ha tocat i s'ha aixecat dins del mateix fotograma: el botó compta igualment
        }
        else if (baix) dits[i].pos = pos;
    }

    void Aixeca(int i)
    {
        dits[i].baix = false;
        if (ditMou == i) ditMou = -1;
        if (ditApunta == i) ditApunta = -1;
        if (ditPlats == i) ditPlats = -1;
        if (ditDispara == i) ditDispara = -1;
    }

    // un dit nou: aquí es decideix què farà fins que s'aixequi
    void Comenca(int i, Vector2 pos)
    {
        dits[i].baix = true;
        dits[i].pos = pos;
        if (!CicleVida.AcabaDeTornar) tocFrame = Time.frameCount;
        if (GamepadInput.Mode != GamepadInput.ControlMode.Tactil) { GamepadInput.PassaATactil(); return; } // aquest toc només torna a treure els controls
        if (!visible) return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (DebugMode.MouseOverPanel) return; // clica el quadre del mode de prova
#endif
        for (int b = 0; b < NumBotons; b++)
        {
            if (!botons[b].Toca(pos, escala)) continue;
            premutFrame[b] = Time.frameCount;
            botons[b].salt = 1f;
            if (b == (int)Boto.Plats) ditPlats = i;
            else if (b == (int)Boto.Disparar) ditDispara = i;
            else if (b == (int)Boto.Pausa) pausaFins = Time.unscaledTime + 0.4f;
            return;
        }
        if (!jugant) return;
        if (ditMou < 0 && TocaPalanca(baseMou, pos)) ditMou = i;
        else if (ditApunta < 0 && dispar == ModeDispar.Joystick && TocaPalanca(baseApunta, pos)) ditApunta = i;
    }

    bool TocaPalanca(RectTransform fons, Vector2 pos)
    {
        float r = RadiPalanca * MargePalanca * mida * escala;
        return (pos - (Vector2)fons.position).sqrMagnitude <= r * r;
    }

    // el valor d'un joystick (0 a 1) i el seu dibuix; la base no es mou mai, i el pom no en surt
    Vector2 Palanca(int dit, RectTransform fons, RectTransform pom)
    {
        Vector2 centre = fons.position;
        float radi = RadiPalanca * mida * escala;
        Vector2 v = dit >= 0 ? Vector2.ClampMagnitude(dits[dit].pos - centre, radi) : Vector2.zero;
        pom.position = centre + v;
        return v / radi;
    }

    static void MostraPalanca(RectTransform fons, RectTransform pom, bool on)
    {
        if (fons.gameObject.activeSelf == on) return;
        fons.gameObject.SetActive(on);
        pom.gameObject.SetActive(on);
    }

    // ---------- QUAN ES VEUEN ----------

    private bool visible; // es veu alguna cosa
    private bool jugant;  // el xef es pot moure i disparar
    private PlayerHealth jugador;
    private PlayerMovement moviment;
    private ChefAbility habilitat;

    void MiraEstat()
    {
        // res de tot això mentre hi ha una altra pantalla (pausa, plats, cartells, canvi d'escena, la mort...)
        bool partida = escenaJoc && GamepadInput.Mode == GamepadInput.ControlMode.Tactil && !PauseMenu.IsOpen
            && GamepadInput.CustomScreens == 0 && !Iris.Busy && !PlayerHealth.IsDying && !NetGame.RunEnded;
        if (partida && jugador == null)
        {
            jugador = PlayerRef.Health;
            moviment = jugador != null ? jugador.GetComponent<PlayerMovement>() : null;
            habilitat = null;
        }
        partida = partida && jugador != null;
        bool enMarxa = partida && Time.timeScale > 0f;
        jugant = enMarxa && !jugador.IsDown;

        // l'habilitat se li posa al jugador quan la partida ja ha començat
        if (jugant && habilitat == null) jugador.TryGetComponent(out habilitat);

        // en línia, si un altre jugador ha aturat la partida encara es pot obrir la pausa (com amb Esc)
        Mostra(Boto.Pausa, enMarxa || (partida && NetPause.PausedByNetOnly));
        Mostra(Boto.Plats, enMarxa);
        Mostra(Boto.Dash, jugant);
        Mostra(Boto.Habilitat, jugant && habilitat != null);
        Mostra(Boto.Bolcar, jugant && Table.J1PotBolcar);
        Mostra(Boto.Disparar, jugant && dispar == ModeDispar.Boto);

        MostraPalanca(baseMou, pomMou, jugant);
        MostraPalanca(baseApunta, pomApunta, jugant && dispar == ModeDispar.Joystick);

        if (!jugant) ditMou = ditApunta = ditDispara = -1;
        if (!enMarxa) ditPlats = -1;
        bool on = botons[(int)Boto.Pausa].visible;
        if (on == visible) return;
        visible = on;
        arrel.SetActive(on);
        if (on) Colloca(); // el menú degustació té el rellotge sota els punts
    }

    void Mostra(Boto b, bool on)
    {
        BotoTactil x = botons[(int)b];
        if (x.visible == on) return;
        x.visible = on;
        x.rt.gameObject.SetActive(on);
    }

    // ---------- EL DIBUIX ----------

    sealed class BotoTactil
    {
        public RectTransform rt;
        public Image cara, fosc; // 'fosc' tapa la part que falta per recarregar
        public TextMeshProUGUI text;
        public bool visible;
        public float salt;       // acabat de prémer (o a punt): fa un salt

        // una mica de marge al voltant: amb el dit no s'afina
        public bool Toca(Vector2 pos, float escala)
        {
            if (!visible) return false;
            Vector2 d = pos - (Vector2)rt.position;
            float mig = rt.sizeDelta.x * 0.5f * escala * 1.08f;
            return Mathf.Abs(d.x) <= mig && Mathf.Abs(d.y) <= mig;
        }
    }

    private readonly BotoTactil[] botons = new BotoTactil[NumBotons];
    private GameObject arrel;
    private CanvasGroup grup;
    private RectTransform segura; // la zona sense osca ni cantonades rodones
    private RectTransform baseMou, pomMou, baseApunta, pomApunta;
    private float escala = 1f;    // píxels de pantalla per píxel de referència
    private Rect zonaVista;
    private int ampleVist, altVist;
    private int segonsVistos;     // els que mostra el botó de l'habilitat (0: a punt)

    void Construeix()
    {
        arrel = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup)); // sense GraphicRaycaster: no tapa res
        arrel.transform.SetParent(transform, false);
        Canvas canvas = arrel.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90; // per sobre del HUD, per sota dels plats, el tutorial i la pausa
        CanvasScaler scaler = arrel.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        grup = arrel.GetComponent<CanvasGroup>();
        grup.blocksRaycasts = false;
        grup.interactable = false;

        segura = MenuScreens.Rect(arrel.transform, "ZonaSegura", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        FesBoto(Boto.Dash, "DASH", new Color(0.55f, 0.40f, 0.15f));
        FesBoto(Boto.Habilitat, "HABILITAT", UIStyle.Grey);
        FesBoto(Boto.Bolcar, "BOLCAR", new Color(0.25f, 0.35f, 0.50f));
        FesBoto(Boto.Pausa, "PAUSA", UIStyle.Grey);
        FesBoto(Boto.Plats, "PLATS", UIStyle.Grey);
        FesBoto(Boto.Disparar, "DISPARAR", new Color(0.65f, 0.22f, 0.16f));
        baseMou = Cercle("BaseMoure", new Color(0.12f, 0.08f, 0.09f, 0.6f));
        pomMou = Cercle("PomMoure", UIStyle.Gold);
        baseApunta = Cercle("BaseApuntar", new Color(0.12f, 0.08f, 0.09f, 0.6f));
        pomApunta = Cercle("PomApuntar", new Color(0.9f, 0.4f, 0.3f));
        arrel.SetActive(false);
    }

    void FesBoto(Boto b, string nom, Color color)
    {
        BotoTactil x = botons[(int)b] = new BotoTactil();
        x.rt = MenuScreens.Rect(segura, nom, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        x.cara = x.rt.gameObject.AddComponent<Image>();
        x.cara.sprite = UIStyle.ButtonSprite();
        x.cara.type = Image.Type.Sliced;
        x.cara.pixelsPerUnitMultiplier = 0.25f;
        x.cara.color = color;
        x.cara.raycastTarget = false;
        x.fosc = MenuScreens.Rect(x.rt, "Recarrega", Vector2.zero, Vector2.one, new Vector2(8f, 8f), new Vector2(-8f, -8f)).gameObject.AddComponent<Image>();
        x.fosc.sprite = SpriteFactory.Square();
        x.fosc.type = Image.Type.Filled;
        x.fosc.fillMethod = Image.FillMethod.Radial360;
        x.fosc.fillOrigin = (int)Image.Origin360.Top;
        x.fosc.fillClockwise = false; // es va destapant en el sentit del rellotge
        x.fosc.fillAmount = 0f;
        x.fosc.color = new Color(0f, 0f, 0f, 0.6f);
        x.fosc.raycastTarget = false;
        x.text = MenuScreens.Text(x.rt, nom, 30f, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(112f, 60f), Color.white, true);
        x.text.textWrappingMode = TextWrappingModes.NoWrap;
        x.rt.gameObject.SetActive(false);
    }

    RectTransform Cercle(string nom, Color color)
    {
        RectTransform rt = MenuScreens.Rect(segura, nom, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = SpriteFactory.Circle();
        img.color = color;
        img.raycastTarget = false;
        rt.gameObject.SetActive(false);
        return rt;
    }

    // si la pantalla gira o canvia de mida (o la zona segura), es torna a col·locar tot
    void MiraPantalla()
    {
        if (Screen.width == ampleVist && Screen.height == altVist && Screen.safeArea == zonaVista) return;
        Allibera(); // les posicions d'abans ja no valen
        Colloca();
    }

    void Colloca()
    {
        ampleVist = Screen.width;
        altVist = Screen.height;
        zonaVista = Screen.safeArea;
        if (ampleVist <= 0 || altVist <= 0) return;
        escala = Mathf.Min(ampleVist / 1920f, altVist / 1080f); // la mateixa que el CanvasScaler (Expand)
        segura.anchorMin = new Vector2(zonaVista.xMin / ampleVist, zonaVista.yMin / altVist);
        segura.anchorMax = new Vector2(zonaVista.xMax / ampleVist, zonaVista.yMax / altVist);

        // el joystick d'apuntar a la cantonada i els botons al seu voltant (amb esquerrans, tot al revés)
        float x = esquerrans ? 0f : 1f, cap = esquerrans ? mida : -mida;
        PosaPalanca(baseMou, pomMou, new Vector2(1f - x, 0f), new Vector2(-240f * cap, 240f * mida));
        PosaPalanca(baseApunta, pomApunta, new Vector2(x, 0f), new Vector2(240f * cap, 240f * mida));
        Posa(Boto.Disparar, new Vector2(x, 0f), new Vector2(240f * cap, 240f * mida), 215f * mida); // al lloc del joystick d'apuntar
        Posa(Boto.Dash, new Vector2(x, 0f), new Vector2(465f * cap, 155f * mida), 170f * mida);
        Posa(Boto.Habilitat, new Vector2(x, 0f), new Vector2(450f * cap, 335f * mida), 155f * mida);
        Posa(Boto.Bolcar, new Vector2(x, 0f), new Vector2(240f * cap, 465f * mida), 155f * mida);
        // (els botons deixen 60 píxels a la vora: hi van les fletxes dels clients de fora, OffscreenIndicators)
        // a dalt: la pausa sota els punts (i el rellotge del menú degustació), i els plats sota els cors
        Posa(Boto.Pausa, Vector2.one, new Vector2(-125f, BossRush.Active ? -315f : -225f), 130f);
        Posa(Boto.Plats, new Vector2(0f, 1f), new Vector2(125f, -190f), 130f);
    }

    void PosaPalanca(RectTransform fons, RectTransform pom, Vector2 ancora, Vector2 pos)
    {
        fons.anchorMin = fons.anchorMax = pom.anchorMin = pom.anchorMax = ancora;
        fons.anchoredPosition = pom.anchoredPosition = pos;
        fons.sizeDelta = Vector2.one * (RadiPalanca * 2f * mida);
        pom.sizeDelta = Vector2.one * (RadiPalanca * 0.9f * mida);
    }

    void Posa(Boto b, Vector2 ancora, Vector2 pos, float costat)
    {
        BotoTactil x = botons[(int)b];
        x.rt.anchorMin = x.rt.anchorMax = ancora;
        x.rt.anchoredPosition = pos;
        x.rt.sizeDelta = Vector2.one * costat;
        x.text.rectTransform.sizeDelta = new Vector2(costat - 18f, 60f);
    }

    void Dibuixa()
    {
        if (moviment != null)
            botons[(int)Boto.Dash].fosc.fillAmount = Mathf.Clamp01(moviment.DashCooldownRemaining / Mathf.Max(0.01f, moviment.dashCooldown));

        if (habilitat != null)
        {
            // el rellotge de l'habilitat: es destapa i diu els segons que falten
            BotoTactil h = botons[(int)Boto.Habilitat];
            int segons = Mathf.CeilToInt(habilitat.CooldownLeft);
            h.fosc.fillAmount = 1f - habilitat.CooldownFraction;
            h.cara.color = habilitat.AbilityColor;
            if (segons != segonsVistos) // el text només es refà quan canvia
            {
                if (segons == 0) h.salt = 1f;
                segonsVistos = segons;
                h.text.text = segons == 0 ? "HABILITAT" : segons.ToString();
            }
        }

        for (int i = 0; i < NumBotons; i++)
        {
            BotoTactil b = botons[i];
            if (!b.visible) continue;
            b.salt = Mathf.MoveTowards(b.salt, 0f, Time.unscaledDeltaTime * 5f);
            float premut = i == (int)Boto.Disparar && ditDispara >= 0 ? 0.92f : 1f; // enfonsat mentre es manté
            b.rt.localScale = Vector3.one * (premut + 0.12f * b.salt);
        }
    }
}
