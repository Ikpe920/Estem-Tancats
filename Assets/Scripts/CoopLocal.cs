using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

// =====================================================================
//  COOPERATIU LOCAL (fase 1: tots al mateix ordinador, sense xarxa)
// =====================================================================
// Prement Select (Share / -) en un comandament que no és el del jugador 1, s'hi uneix un altre xef (fins a 4).
// El nou jugador és una còpia del jugador 1 (el mateix xef i les mateixes millores numèriques d'aquell moment),
// amb un tint de color, la seva etiqueta "J2"... i els seus cors a sobre del cap (CoopPlayerUI).
// El crea sol el jugador principal (PlayerHealth.Start) i desapareix amb l'escena.
// S'executa abans que GamepadInput: així, el Select que uneix un comandament no el converteix abans en el del jugador 1.
[DefaultExecutionOrder(-50)]
public class CoopLocal : MonoBehaviour
{
    public static CoopLocal Instance { get; private set; }

    const float HintDelay = 1.5f;   // segons de partida abans de l'avís
    const float HintTime = 5f;      // segons que es veu

    private readonly List<Gamepad> pressed = new List<Gamepad>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; JoinFrame = -1; }

    public static void Ensure()
    {
        if (Instance != null) return;
        new GameObject("CoopLocal").AddComponent<CoopLocal>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        StartCoroutine(HintRoutine());
    }

    // ---------- UNIR-SE ----------

    // l'última vegada que el J1 ha jugat amb teclat/ratolí i amb el seu comandament (durant aquesta partida)
    float lastKbm = -1f, lastPad = -1f;

    void TrackP1Input()
    {
        Keyboard kb = Keyboard.current;
        Mouse m = Mouse.current;
        if ((kb != null && kb.anyKey.wasPressedThisFrame)
            || (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame || m.delta.ReadValue().sqrMagnitude > 4f)))
            lastKbm = Time.unscaledTime;

        Gamepad g = GamepadInput.ActivePad;
        if (g == null || GamepadInput.IsClaimed(g)) return;
        // el Select no compta: és justament el botó per unir-se
        if (g.leftStick.ReadValue().sqrMagnitude > 0.16f || g.rightStick.ReadValue().sqrMagnitude > 0.16f
            || g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame
            || g.buttonNorth.wasPressedThisFrame || g.leftShoulder.wasPressedThisFrame || g.rightShoulder.wasPressedThisFrame
            || g.leftTrigger.wasPressedThisFrame || g.rightTrigger.wasPressedThisFrame || g.startButton.wasPressedThisFrame
            || g.dpad.ReadValue().sqrMagnitude > 0.25f)
            lastPad = Time.unscaledTime;
    }

    // el J1 juga amb el comandament si l'ha fet servir a la partida més tard que el teclat o el ratolí
    bool P1UsesPad() { return lastPad >= 0f && lastPad > lastKbm; }

    void Update()
    {
        TrackP1Input();
        if (NetGame.Active) return; // en línia, un jugador per ordinador
        if (PlayerRef.Count >= PlayerRef.MaxPlayers) return;
        // ni en pausa, ni a les pantalles pròpies (triar plat, presentació del cap...), ni mentre es perd
        if (Time.timeScale == 0f || PlayerHealth.IsDying || GamepadInput.CustomScreens > 0 || PauseMenu.IsOpen) return;

        // el comandament que fa servir ara el jugador 1 (si juga amb teclat, cap: el que tingui a la mà pot unir-se)
        // no n'hi ha prou amb GamepadInput.UsingGamepad: si s'ha tocat el comandament als menús es queda marcat,
        // encara que a la partida el J1 jugui amb teclat; per això es mira què ha fet servir el J1 durant la partida
        Gamepad p1 = P1UsesPad() ? GamepadInput.ActivePad : null;
        if (p1 != null && JoinPressed(p1)) return; // el botó del jugador 1 (o de la seva còpia virtual)

        pressed.Clear();
        foreach (Gamepad g in Gamepad.all)
        {
            if (g == null || g == p1 || GamepadInput.IsClaimed(g)) continue;
            if (JoinPressed(g)) pressed.Add(g);
        }
        if (pressed.Count == 0) return;

        // amb Steam / DS4Windows el mateix comandament surt dos cops (el de veritat i un d'Xbox virtual) i
        // tots dos premen alhora: el de PlayStation és el de veritat, i l'altre queda agafat pel mateix jugador
        Gamepad chosen = pressed[0];
        foreach (Gamepad g in pressed) if (IsPlayStation(g) && !IsPlayStation(chosen)) chosen = g;
        Join(chosen, pressed);
        JoinFrame = Time.frameCount; // aquest Start no ha d'obrir també la pausa
    }

    // el fotograma en què algú s'ha unit (el menú de pausa no s'obre amb aquella pulsació)
    public static int JoinFrame = -1;

    // per unir-se serveix qualsevol dels botons del mig: Start · Options, Select · Share · Create
    // i, als de PlayStation, el clic del panell tàctil (molta gent el fa servir de "Select")
    static bool JoinPressed(Gamepad g)
    {
        if (g == null) return false;
        if (g.startButton != null && g.startButton.wasPressedThisFrame) return true;
        if (g.selectButton != null && g.selectButton.wasPressedThisFrame) return true;
        UnityEngine.InputSystem.DualShock.DualShockGamepad ds = g as UnityEngine.InputSystem.DualShock.DualShockGamepad;
        return ds != null && ds.touchpadButton != null && ds.touchpadButton.wasPressedThisFrame;
    }

    static bool IsPlayStation(Gamepad g)
    {
        string l = (g.layout ?? "") + " " + (g.name ?? "") + " " + (g.displayName ?? "");
        return l.Contains("DualShock") || l.Contains("DualSense") || l.Contains("PlayStation") || l.Contains("PS4") || l.Contains("PS5");
    }

    // el primer número de jugador lliure (1..3)
    static int FreeIndex()
    {
        for (int i = 1; i < PlayerRef.MaxPlayers; i++)
        {
            bool used = false;
            foreach (PlayerHealth p in PlayerRef.All) if (p != null && p.PlayerIndex == i) { used = true; break; }
            if (!used) return i;
        }
        return -1;
    }

    // els components que ha de tenir un company; la resta del jugador 1 (l'habilitat del xef amb el seu HUD,
    // els efectes dels plats, l'aixafament...) són del jugador 1 i no es copien
    static bool Keep(MonoBehaviour b)
    {
        return b is PlayerHealth || b is PlayerMovement || b is PlayerShooting || b is PlayerControls
            || b is WalkAnimator || b is PlayerBuffs;
    }

    void Join(Gamepad pad, List<Gamepad> twins)
    {
        PlayerHealth main = PlayerRef.Health;
        if (main == null) return;
        int index = FreeIndex();
        if (index < 0) return;

        Vector2 pos = FreeSpot(main.transform.position);

        GameObject clone = BeginClone(main.gameObject, pos, "Jugador" + (index + 1));
        foreach (MonoBehaviour b in clone.GetComponents<MonoBehaviour>()) if (b != null) b.enabled = true;

        Rigidbody2D rb = clone.GetComponent<Rigidbody2D>();
        if (rb != null) { rb.simulated = true; rb.linearVelocity = Vector2.zero; rb.rotation = 0f; }

        // les bonificacions temporals del jugador 1 no es copien (la còpia no les trauria mai)
        PlayerBuffs mainBuffs = main.GetComponent<PlayerBuffs>();
        if (mainBuffs != null)
        {
            PlayerMovement pm = clone.GetComponent<PlayerMovement>();
            PlayerShooting ps = clone.GetComponent<PlayerShooting>();
            if (pm != null) pm.speed -= mainBuffs.ActiveSpeedBonus;
            if (ps != null) ps.damage -= mainBuffs.ActiveDamageBonus;
        }

        Color tint = PlayerControls.TintFor(index);
        SpriteRenderer sr = clone.GetComponent<SpriteRenderer>();
        if (sr != null) sr.color = tint; // abans de l'Awake: PlayerHealth el pren com a color base

        PlayerHealth h = clone.GetComponent<PlayerHealth>();
        h.PlayerIndex = index;
        PlayerControls c = clone.GetComponent<PlayerControls>();
        if (c == null) c = clone.AddComponent<PlayerControls>();
        c.AssignPad(pad, twins);

        // ara sí: es treu de l'objecte apagat i es desperta (Awake: cors plens, es registra a PlayerRef)
        FinishClone(clone);
        h.SetBaseColor(tint);
        if (h.maxLives != main.maxLives) h.SetMaxLives(main.maxLives);
        clone.AddComponent<CoopPlayerUI>();
        IgnorePlayerCollisions(h);

        Squash.Pop(clone);
        Fx.Sparkles(pos + Vector2.up * 0.3f, PlayerControls.LabelColorFor(index), 12, 0.8f);
        Fx.Dust(pos);
        AudioManager.Play("set");
        GamepadInput.Rumble(pad, 0.3f, 0.4f, 0.2f);
        HazardFx.Popup(pos + Vector2.up * 1.8f, PlayerControls.LabelFor(index) + " s'ha unit!", PlayerControls.LabelColorFor(index), 1.6f);
    }

    // ---------- CÒPIES DEL JUGADOR 1 (també per als fantasmes del cooperatiu en línia) ----------

    // es copia dins d'un objecte apagat: així cap Awake de la còpia s'executa fins que està neta i preparada.
    // Fora els fills (olives que giren, etc.) i els components que només són del jugador 1.
    public static GameObject BeginClone(GameObject main, Vector2 pos, string name)
    {
        GameObject holder = new GameObject("CoopSpawn");
        holder.SetActive(false);
        GameObject clone = Instantiate(main, new Vector3(pos.x, pos.y, main.transform.position.z), Quaternion.identity, holder.transform);
        clone.name = name;

        for (int i = clone.transform.childCount - 1; i >= 0; i--) DestroyImmediate(clone.transform.GetChild(i).gameObject);
        foreach (MonoBehaviour b in clone.GetComponents<MonoBehaviour>())
            if (b != null && !Keep(b)) DestroyImmediate(b);
        return clone;
    }

    // ---------- INTERMEDIARIS DEL COOPERATIU EN LÍNIA (a l'amfitrió) ----------

    // un jugador remot a l'amfitrió: vida, cops, caure i reviscolar com un company, però sense controls
    // ni dispars (ho fa el seu ordinador) i mogut per la xarxa (cos cinemàtic: els enemics hi xoquen igual)
    public static GameObject MakeProxy(GameObject main, Vector2 pos, int slot)
    {
        GameObject clone = BeginClone(main, pos, "Intermediari" + PlayerControls.LabelFor(slot));
        foreach (MonoBehaviour b in clone.GetComponents<MonoBehaviour>())
            if (b is PlayerShooting) DestroyImmediate(b);
        foreach (MonoBehaviour b in clone.GetComponents<MonoBehaviour>()) if (b != null) b.enabled = true;
        PlayerMovement pm = clone.GetComponent<PlayerMovement>();
        if (pm != null) pm.enabled = false; // el mou la xarxa
        Rigidbody2D rb = clone.GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
            // si no, un cos cinemàtic no toca els activadors quiets (premis, tolls, receptes, pastissos)
            rb.useFullKinematicContacts = true;
            rb.simulated = true;
            rb.interpolation = RigidbodyInterpolation2D.None;
            rb.linearVelocity = Vector2.zero;
            rb.rotation = 0f;
        }
        Color tint = PlayerControls.TintFor(slot);
        SpriteRenderer sr = clone.GetComponent<SpriteRenderer>();
        if (sr != null) sr.color = tint;
        PlayerHealth h = clone.GetComponent<PlayerHealth>();
        h.PlayerIndex = slot;
        h.IsProxy = true;
        return clone;
    }

    // després d'afegir-hi els components de xarxa: es desperta i s'hi posen els cors a sobre
    public static void FinishProxy(GameObject clone, int slot)
    {
        FinishClone(clone);
        PlayerHealth h = clone.GetComponent<PlayerHealth>();
        h.SetBaseColor(PlayerControls.TintFor(slot));
        Rigidbody2D rb = clone.GetComponent<Rigidbody2D>();
        if (rb != null) rb.interpolation = RigidbodyInterpolation2D.None; // el PlayerMovement l'activa a l'Awake
        clone.AddComponent<CoopPlayerUI>();
        IgnorePlayerCollisions(h);
    }

    // es treu la còpia de l'objecte apagat (es desperta) i se n'esborra l'objecte
    public static void FinishClone(GameObject clone)
    {
        Transform holder = clone.transform.parent;
        clone.transform.SetParent(null, true);
        if (holder != null) Destroy(holder.gameObject);
    }

    // els xefs no xoquen entre ells (es passen per sobre: si no, es bloquegen als passadissos)
    public static void IgnorePlayerCollisions(PlayerHealth h)
    {
        if (h == null) return;
        Collider2D[] mine = h.GetComponents<Collider2D>();
        foreach (PlayerHealth o in PlayerRef.All)
        {
            if (o == null || o == h) continue;
            foreach (Collider2D a in mine)
                foreach (Collider2D b in o.GetComponents<Collider2D>())
                    if (a != null && b != null) Physics2D.IgnoreCollision(a, b, true);
        }
    }

    // un lloc lliure al costat del jugador 1 (sense parets, mobles ni clients), dins de la sala
    public static Vector2 FreeSpot(Vector2 near)
    {
        Vector2[] dirs =
        {
            Vector2.right, Vector2.left, Vector2.down, Vector2.up,
            new Vector2(1f, 1f).normalized, new Vector2(-1f, 1f).normalized,
            new Vector2(1f, -1f).normalized, new Vector2(-1f, -1f).normalized
        };
        float[] dists = { 1.3f, 2.2f, 3.2f };
        foreach (float d in dists)
            foreach (Vector2 dir in dirs)
            {
                Vector2 p = near + dir * d;
                if (InsideArena(p) && IsFree(p)) return p;
            }
        return near;
    }

    static bool InsideArena(Vector2 p)
    {
        ArenaWalls a = ArenaWalls.Instance;
        if (a == null) return true;
        Vector2 half = a.size * 0.5f - Vector2.one * 0.7f;
        Vector2 c = a.transform.position;
        return Mathf.Abs(p.x - c.x) <= half.x && Mathf.Abs(p.y - c.y) <= half.y;
    }

    static bool IsFree(Vector2 p)
    {
        foreach (Collider2D col in Physics2D.OverlapCircleAll(p, 0.45f))
        {
            if (col == null || col.isTrigger) continue;
            return false; // una paret, un moble, un client o un altre jugador
        }
        return true;
    }

    // ---------- L'AVÍS ----------

    // en començar, si hi ha més d'un comandament connectat, s'explica com unir-se (un cop per partida)
    IEnumerator HintRoutine()
    {
        // que primer s'acabin les pantalles d'inici (triar xef, presentacions...)
        float played = 0f;
        while (played < HintDelay)
        {
            yield return null;
            bool busy = Time.timeScale == 0f || GamepadInput.CustomScreens > 0 || PauseMenu.IsOpen || PlayerHealth.IsDying;
            if (!busy) played += Time.unscaledDeltaTime;
        }
        // amb un sol comandament també, si el J1 juga amb teclat (en línia no es pot unir ningú aquí)
        int pads = Gamepad.all.Count;
        if (NetGame.Active || PlayerRef.IsCoop || pads == 0 || (pads < 2 && P1UsesPad())) yield break;

        GameObject canvasGo = new GameObject("AvisCooperatiu", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 390; // per sota de la pausa i del tutorial
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        CanvasGroup group = canvasGo.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        GameObject box = new GameObject("Fons", typeof(RectTransform), typeof(Image));
        box.transform.SetParent(canvasGo.transform, false);
        RectTransform rt = box.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.25f); // per sobre de la franja del tutorial
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1100f, 70f);
        Image bg = box.GetComponent<Image>();
        bg.color = new Color(0.06f, 0.04f, 0.06f, 0.78f);
        bg.raycastTarget = false;

        TextMeshProUGUI label = EndScreenUI.CreateText(box.transform, "Text",
            "Comandament lliure: prem Share · Select per jugar en cooperatiu", 32f, new Vector2(0.5f, 0.5f),
            new Vector2(1060f, 66f), new Color(1f, 0.95f, 0.85f));
        label.raycastTarget = false;
        label.enableAutoSizing = true;
        label.fontSizeMin = 20f;
        label.fontSizeMax = 32f;

        // apareix, es queda uns segons (només comptant el temps de joc) i se'n va; si algú s'uneix, marxa abans
        float alpha = 0f, shown = 0f;
        while (true)
        {
            bool busy = Time.timeScale == 0f || GamepadInput.CustomScreens > 0 || PauseMenu.IsOpen || PlayerHealth.IsDying;
            if (!busy) shown += Time.unscaledDeltaTime;
            bool visible = !busy && shown < HintTime && !PlayerRef.IsCoop;
            alpha = Mathf.MoveTowards(alpha, visible ? 1f : 0f, Time.unscaledDeltaTime * 3f);
            group.alpha = alpha;
            if (alpha <= 0f && (shown >= HintTime || PlayerRef.IsCoop)) break;
            yield return null;
        }
        Destroy(canvasGo);
    }
}
