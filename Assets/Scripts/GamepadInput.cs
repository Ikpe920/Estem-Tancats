using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// =====================================================================
//  COMANDAMENTS
// =====================================================================
// Es crea sol i viu entre escenes. S'encarrega de:
//  - saber si ara s'està jugant amb comandament, amb teclat i ratolí o amb la pantalla tàctil (Mode, UsingGamepad)
//  - els noms dels botons segons el comandament (Xbox: A B X Y · PlayStation: Creu Cercle Quadrat Triangle
//    · Switch: B A Y X), perquè els textos d'ajuda diguin el botó que toca
//  - la vibració (Rumble), que es pot treure al menú de pausa
//  - als menús, seleccionar sol el primer botó quan es toca el comandament (si no, no es pot fer res)
//  - amagar el cursor del ratolí mentre es juga amb comandament
public class GamepadInput : MonoBehaviour
{
    const string VibrationKey = "vibration";

    public static GamepadInput Instance { get; private set; }
    public enum ControlMode { Teclat, Comandament, Tactil }
    public static ControlMode Mode { get; private set; } // l'últim que ha tocat el jugador 1
    public static bool UsingGamepad => Mode == ControlMode.Comandament;
    public static event System.Action OnModeChanged; // per refrescar els textos d'ajuda

    // pantalles que es controlen soles amb el comandament (no hi seleccionem botons)
    public static int CustomScreens;

    private Coroutine rumbleStop;

    public static bool Vibration
    {
        get { return PlayerPrefs.GetInt(VibrationKey, 1) == 1; }
        set { PlayerPrefs.SetInt(VibrationKey, value ? 1 : 0); PlayerPrefs.Save(); if (!value) StopRumble(); }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Create()
    {
        if (Instance != null) return;
        Mode = ModeInicial;
        CustomScreens = 0;
        GameObject go = new GameObject("GamepadInput");
        DontDestroyOnLoad(go);
        go.AddComponent<GamepadInput>();
        go.AddComponent<MenuHighlight>(); // el marc que indica el botó seleccionat als menús
        ControlsTactils.Sincronitza(); // al mòbil, els controls a la pantalla
    }

    void Awake()
    {
        Instance = this;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        StopRumble();
        if (Instance == this) Instance = null;
    }

    void OnApplicationQuit() { StopRumble(); }

    void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        StopRumble();
        CustomScreens = 0;
    }

    void Update()
    {
        DetectMode();
        AutoSelectInMenus();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Keyboard.current != null && Keyboard.current.f12Key.wasPressedThisFrame)
        {
            if (Keyboard.current.shiftKey.isPressed) Plataforma.CanviaProva(); // controls tàctils a l'ordinador, per provar-los
            else showDiagnostics = !showDiagnostics;
        }
#endif
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // ---------- DIAGNÒSTIC (F12) ----------
    // Mostra quins comandaments veu el joc i què marquen, per saber per què un comandament no funciona.
    private bool showDiagnostics;

    void OnGUI()
    {
        if (!showDiagnostics) return;
        float s = Mathf.Max(1f, Screen.height / 720f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        GUILayout.BeginArea(new Rect(10, 10, 520, 680), GUI.skin.box);
        GUILayout.Label("<b>DIAGNÒSTIC DE COMANDAMENTS (F12)</b>", Rich());

        int pads = 0;
        foreach (InputDevice d in InputSystem.devices)
        {
            if (!(d is Gamepad) && !(d is Joystick)) continue;
            pads++;
            bool current = d == ActivePad;
            GUILayout.Label((current ? "▶ " : "   ") + d.displayName + "  [" + d.layout + "]" + (d.enabled ? "" : "  (DESACTIVAT)") + (d is Gamepad && IsClaimed((Gamepad)d) ? "  (company, cooperatiu)" : ""), Rich());
        }
        foreach (InputDevice d in InputSystem.disconnectedDevices)
            if (d is Gamepad || d is Joystick) GUILayout.Label("   (desconnectat) " + d.displayName + "  [" + d.layout + "]", Rich());
        if (pads == 0)
        {
            GUILayout.Label("<color=#ff8080>Cap comandament detectat.</color>", Rich());
            GUILayout.Label("Prova: cable USB · tancar Steam (o treure-hi el suport de PlayStation) · tancar DS4Windows", Rich());
        }

        Gamepad g = ActivePad;
        if (g != null)
        {
            GUILayout.Space(6);
            GUILayout.Label("Joystick esquerre: " + g.leftStick.ReadValue().ToString("F2") + "   dret: " + g.rightStick.ReadValue().ToString("F2"), Rich());
            GUILayout.Label("Gallets: L " + g.leftTrigger.ReadValue().ToString("F2") + "  R " + g.rightTrigger.ReadValue().ToString("F2"), Rich());
            string pressed = "";
            foreach (var c in g.allControls)
                if (c is UnityEngine.InputSystem.Controls.ButtonControl b && b.isPressed && !(c.parent is UnityEngine.InputSystem.Controls.StickControl))
                    pressed += c.name + " ";
            GUILayout.Label("Botons premuts: " + (pressed.Length > 0 ? pressed : "cap"), Rich());
        }

        // els dispositius que el sistema veu però no sap què són (per exemple, un comandament per Bluetooth mal reconegut)
        GUILayout.Space(6);
        GUILayout.Label("Altres dispositius:", Rich());
        foreach (InputDevice d in InputSystem.devices)
            if (!(d is Gamepad) && !(d is Joystick) && !(d is Keyboard) && !(d is Mouse))
                GUILayout.Label("   " + d.displayName + "  [" + d.layout + "]", Rich());
        GUILayout.Label("Mode actual: " + (UsingGamepad ? "comandament" : Mode == ControlMode.Tactil ? "tàctil" : "teclat i ratolí"), Rich());
        GUILayout.EndArea();
    }

    static GUIStyle rich;
    static GUIStyle Rich()
    {
        if (rich == null) { rich = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true }; }
        return rich;
    }
#endif

    // ---------- AMB QUÈ S'ESTÀ JUGANT ----------

    // ---------- EL COMANDAMENT QUE S'ESTÀ FENT SERVIR ----------
    // Amb Steam o DS4Windows, un comandament de PS4 apareix dues vegades: el de veritat i un d'Xbox "virtual".
    // Gamepad.current salta d'un a l'altre cada fotograma, i els textos (X / Quadrat) tremolaven.
    // Aquí se'n tria un i no es canvia mentre es faci servir; si n'hi ha un de PlayStation, té preferència.
    static Gamepad activePad;
    static float activePadLastInput;

    // si cada comandament és de PlayStation (es mira per nom; així no es munta el text a cada fotograma)
    static readonly System.Collections.Generic.Dictionary<int, bool> playStationCache = new System.Collections.Generic.Dictionary<int, bool>();

    // a l'editor sense recàrrega de domini, els estàtics es queden de l'última partida
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Mode = ControlMode.Teclat;
        activePad = null;
        activePadLastInput = 0f;
        playStationCache.Clear();
        claimed.Clear();
        rumblingPads.Clear();
    }

    // el comandament del jugador 1 (mai un dels que fan servir els jugadors 2-4 en cooperatiu)
    public static Gamepad ActivePad
    {
        get
        {
            if (activePad != null && activePad.added && !IsClaimed(activePad)) return activePad;
            Gamepad cur = Gamepad.current;
            if (cur == null || !IsClaimed(cur)) return cur;
            // l'últim tocat és d'un company: el jugador 1 es queda amb el primer lliure (si n'hi ha)
            foreach (Gamepad g in Gamepad.all) if (!IsClaimed(g)) return g;
            return null;
        }
    }

    // ---------- COOPERATIU: COMANDAMENTS AGAFATS PELS JUGADORS 2-4 ----------
    // Un comandament agafat ja no és mai el del jugador 1: no el mou, no canvia el mode ni els textos d'ajuda.
    static readonly System.Collections.Generic.HashSet<Gamepad> claimed = new System.Collections.Generic.HashSet<Gamepad>();

    public static bool IsClaimed(Gamepad g) { return g != null && claimed.Contains(g); }
    public static int ClaimedCount => claimed.Count;

    public static void Claim(Gamepad g)
    {
        if (g == null || !claimed.Add(g)) return;
        if (activePad == g) activePad = null; // el jugador 1 en buscarà un altre
    }

    public static void Release(Gamepad g)
    {
        if (g == null || !claimed.Remove(g)) return;
        if (rumblingPads.Remove(g) && !IsPlayStation(g) && g.added) g.SetMotorSpeeds(0f, 0f);
    }

    static bool HasInput(Gamepad g)
    {
        if (g == null) return false;
        if (g.leftStick.ReadValue().sqrMagnitude > 0.09f || g.rightStick.ReadValue().sqrMagnitude > 0.09f) return true;
        if (!g.wasUpdatedThisFrame) return false;
        foreach (var c in g.allControls)
            if (c is UnityEngine.InputSystem.Controls.ButtonControl b && b.isPressed && !(c.parent is UnityEngine.InputSystem.Controls.StickControl)) return true;
        return false;
    }

    static bool IsPlayStation(Gamepad g)
    {
        if (g == null) return false;
        bool ps;
        if (playStationCache.TryGetValue(g.deviceId, out ps)) return ps;
        string l = (g.layout ?? "") + " " + (g.name ?? "") + " " + (g.displayName ?? "");
        ps = l.Contains("DualShock") || l.Contains("DualSense") || l.Contains("PlayStation") || l.Contains("PS4") || l.Contains("PS5");
        playStationCache[g.deviceId] = ps;
        return ps;
    }

    // torna true si algun comandament ha fet alguna cosa aquest fotograma
    bool TrackActivePad()
    {
        bool any = false;
        Gamepad candidate = null;
        foreach (Gamepad g in Gamepad.all)
        {
            if (IsClaimed(g)) continue; // el d'un company no compta per al jugador 1
            if (!HasInput(g)) continue;
            any = true;
            if (g == activePad) { activePadLastInput = Time.unscaledTime; return true; }
            if (candidate == null || (IsPlayStation(g) && !IsPlayStation(candidate))) candidate = g;
        }
        if (candidate == null) return any;

        // només es canvia de comandament si l'actual fa estona que no es fa servir
        // (o si el nou és el de PlayStation i l'actual no: és el de veritat, el virtual és una còpia)
        bool stale = activePad == null || !activePad.added || Time.unscaledTime - activePadLastInput > 1.5f;
        bool better = IsPlayStation(candidate) && !IsPlayStation(activePad);
        if (stale || better)
        {
            bool kindChanged = activePad == null || IsPlayStation(activePad) != IsPlayStation(candidate);
            activePad = candidate;
            activePadLastInput = Time.unscaledTime;
            if (kindChanged && UsingGamepad) OnModeChanged?.Invoke(); // els textos han de dir els botons nous
        }
        return true;
    }

    void DetectMode()
    {
        bool pad = TrackActivePad(), kbm = false;

        // al mòbil només es passa del comandament a la pantalla (i ho diu ControlsTactils quan la toquen):
        // l'Android pot tenir un teclat i un ratolí virtuals que no són de ningú
        if (Plataforma.Tactil)
        {
            if (pad && !UsingGamepad) SetMode(ControlMode.Comandament);
            return;
        }

        Keyboard k = Keyboard.current;
        if (k != null && k.anyKey.wasPressedThisFrame) kbm = true;
        Mouse ms = Mouse.current;
        if (ms != null && (ms.delta.ReadValue().sqrMagnitude > 4f || ms.leftButton.wasPressedThisFrame || ms.rightButton.wasPressedThisFrame)) kbm = true;

        if (pad && !UsingGamepad) SetMode(ControlMode.Comandament);
        else if (kbm && !pad && UsingGamepad) SetMode(ControlMode.Teclat);
    }

    static ControlMode ModeInicial => Plataforma.Tactil ? ControlMode.Tactil : ControlMode.Teclat;

    // han tocat la pantalla
    public static void PassaATactil()
    {
        if (Instance != null && Mode != ControlMode.Tactil) Instance.SetMode(ControlMode.Tactil);
    }

    // s'ha engegat o s'ha tret el mode de prova tàctil
    public static void TornaAlModeInicial()
    {
        if (Instance != null) Instance.SetMode(ModeInicial);
    }

    void SetMode(ControlMode mode)
    {
        Mode = mode;
        bool gamepad = UsingGamepad;
        Cursor.visible = !gamepad; // amb comandament, el cursor només fa nosa
        if (!gamepad && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        OnModeChanged?.Invoke();
    }

    // ---------- MENÚS: SELECCIONAR UN BOTÓ ----------

    void AutoSelectInMenus()
    {
        if (CustomScreens > 0) return;
        // amb teclat només quan es prem una fletxa (per poder navegar els menús sense ratolí)
        if (!UsingGamepad && !ArrowPressed()) return;
        EventSystem es = EventSystem.current;
        if (es == null) return;

        GameObject cur = es.currentSelectedGameObject;
        if (cur != null && cur.activeInHierarchy)
        {
            Selectable sel = cur.GetComponent<Selectable>();
            if (sel == null || sel.IsInteractable()) return; // ja hi ha un botó bo seleccionat
        }

        Selectable best = null;
        float bestScore = float.MinValue;
        foreach (Selectable s in Selectable.allSelectablesArray)
        {
            if (s == null || !s.IsInteractable() || !s.gameObject.activeInHierarchy) continue;
            if (s.navigation.mode == Navigation.Mode.None) continue;
            Canvas c = s.GetComponentInParent<Canvas>();
            if (c == null) continue; // fora d'un canvas no es veu: no s'hi pot anar
            int order = c.rootCanvas.sortingOrder;
            // el canvas de més amunt, i dins seu el botó de més amunt i a l'esquerra
            Vector3 p = s.transform.position;
            float score = order * 100000f + p.y * 10f - p.x * 0.01f;
            if (score > bestScore) { bestScore = score; best = s; }
        }
        if (best != null) es.SetSelectedGameObject(best.gameObject);
    }

    static bool ArrowPressed()
    {
        Keyboard k = Keyboard.current;
        if (k == null) return false;
        return k.upArrowKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame
            || k.leftArrowKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame;
    }

    // ---------- NOMS DELS BOTONS ----------

    enum PadKind { Xbox, PlayStation, Switch }

    static PadKind Kind()
    {
        Gamepad g = ActivePad;
        if (g == null) return PadKind.Xbox;
        if (IsPlayStation(g)) return PadKind.PlayStation;
        // si hi ha un comandament de PlayStation connectat (encara que l'actiu sigui la còpia d'Xbox), és aquest
        foreach (Gamepad other in Gamepad.all) if (IsPlayStation(other)) return PadKind.PlayStation;
        string l = (g.layout ?? "") + " " + (g.name ?? "");
        if (l.Contains("Switch")) return PadKind.Switch;
        return PadKind.Xbox;
    }

    public static string South() { switch (Kind()) { case PadKind.PlayStation: return "Creu"; case PadKind.Switch: return "B"; } return "A"; }
    public static string East() { switch (Kind()) { case PadKind.PlayStation: return "Cercle"; case PadKind.Switch: return "A"; } return "B"; }
    public static string West() { switch (Kind()) { case PadKind.PlayStation: return "Quadrat"; case PadKind.Switch: return "Y"; } return "X"; }
    public static string North() { switch (Kind()) { case PadKind.PlayStation: return "Triangle"; case PadKind.Switch: return "X"; } return "Y"; }
    public static string RightShoulder() { switch (Kind()) { case PadKind.PlayStation: return "R1"; case PadKind.Switch: return "R"; } return "RB"; }
    public static string LeftShoulder() { switch (Kind()) { case PadKind.PlayStation: return "L1"; case PadKind.Switch: return "L"; } return "LB"; }
    public static string RightTrigger() { switch (Kind()) { case PadKind.PlayStation: return "R2"; case PadKind.Switch: return "ZR"; } return "RT"; }
    public static string SelectButton() { switch (Kind()) { case PadKind.PlayStation: return "Share"; case PadKind.Switch: return "-"; } return "Select"; }
    public static string StartButton() { switch (Kind()) { case PadKind.PlayStation: return "Options"; case PadKind.Switch: return "+"; } return "Start"; }

    // ---------- VIBRACIÓ ----------

    // la vibració està engegada ara mateix (només s'atura si s'ha engegat: cada ordre s'envia al comandament)
    static bool rumbling;

    // es pot fer vibrar aquest comandament? Amb els de PlayStation, al Windows (sobretot per Bluetooth),
    // enviar-los ordres de vibració pot fer petar Unity: no se n'hi envia cap.
    public static bool CanRumble
    {
        get
        {
            Gamepad g = ActivePad;
            return g != null && Kind() != PadKind.PlayStation;
        }
    }

    // low = motor gros (cops sords), high = motor petit (vibració fina), seconds = durada
    public static void Rumble(float low, float high, float seconds)
    {
        if (Mode == ControlMode.Tactil) // el telèfon
        {
            if (Vibration) Vibracio.Toc(Mathf.Clamp01(Mathf.Max(low, high)));
            return;
        }
        if (Instance == null || !Vibration || !UsingGamepad || !CanRumble) return;
        Gamepad g = ActivePad;
        rumbling = true;
        g.SetMotorSpeeds(Mathf.Clamp01(low), Mathf.Clamp01(high));
        if (Instance.rumbleStop != null) Instance.StopCoroutine(Instance.rumbleStop);
        Instance.rumbleStop = Instance.StartCoroutine(Instance.StopAfter(seconds));
    }

    IEnumerator StopAfter(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        StopRumble(false);
        rumbleStop = null;
    }

    // cooperatiu: fer vibrar el comandament d'un jugador concret
    // (si és el del jugador 1, com sempre; si és d'un company, només el seu)
    static readonly System.Collections.Generic.HashSet<Gamepad> rumblingPads = new System.Collections.Generic.HashSet<Gamepad>();
    private readonly System.Collections.Generic.Dictionary<Gamepad, Coroutine> padRumbleStops = new System.Collections.Generic.Dictionary<Gamepad, Coroutine>();

    public static void Rumble(Gamepad pad, float low, float high, float seconds)
    {
        if (pad == null) return;
        if (!IsClaimed(pad))
        {
            if (pad == ActivePad) Rumble(low, high, seconds);
            return;
        }
        // els de PlayStation no reben ordres de vibració (vegeu CanRumble)
        if (Instance == null || !Vibration || !pad.added || IsPlayStation(pad)) return;
        rumblingPads.Add(pad);
        pad.SetMotorSpeeds(Mathf.Clamp01(low), Mathf.Clamp01(high));
        Coroutine old;
        if (Instance.padRumbleStops.TryGetValue(pad, out old) && old != null) Instance.StopCoroutine(old);
        Instance.padRumbleStops[pad] = Instance.StartCoroutine(Instance.StopPadAfter(pad, seconds));
    }

    IEnumerator StopPadAfter(Gamepad pad, float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        padRumbleStops.Remove(pad);
        if (rumblingPads.Remove(pad) && pad.added && !IsPlayStation(pad)) pad.SetMotorSpeeds(0f, 0f);
    }

    public static void StopRumble() { StopRumble(true); }

    // all = també els comandaments dels companys (canvi d'escena, sortir, treure la vibració)
    static void StopRumble(bool all)
    {
        if (all && rumblingPads.Count > 0)
        {
            foreach (Gamepad p in rumblingPads)
                if (p != null && p.added && !IsPlayStation(p)) p.SetMotorSpeeds(0f, 0f);
            rumblingPads.Clear();
        }
        if (!rumbling) return;
        rumbling = false;
        Gamepad g = ActivePad;
        if (g != null && Kind() != PadKind.PlayStation) g.SetMotorSpeeds(0f, 0f);
    }
}
