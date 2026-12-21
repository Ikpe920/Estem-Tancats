using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// =====================================================================
//  COOPERATIU LOCAL (tots al mateix ordinador, sense xarxa)
// =====================================================================
// Es tria al menú, abans de la partida: "JUGAR COOPERATIU" obre la sala (CoopLobbyScreen), on el J2 s'uneix amb
// un comandament. El J1 juga amb teclat i ratolí i el J2 amb aquell comandament (com a molt 2 jugadors).
// En començar la partida (BoonManager.Start del J1, o el Start d'aquí, el primer que arribi) surt el J2:
// una còpia del jugador 1 (el mateix xef, amb la seva habilitat), amb un tint de color, l'etiqueta "J2",
// els cors i la recàrrega de l'habilitat a sobre del cap (CoopPlayerUI) i els seus propis plats (BoonManager.CreateFor).
// Ja no es pot entrar enmig de la partida.
// El crea sol el jugador principal (PlayerHealth.Start) i desapareix amb l'escena.
[DefaultExecutionOrder(-50)]
public class CoopLocal : MonoBehaviour
{
    public static CoopLocal Instance { get; private set; }

    // ---------- EL QUE HA TRIAT LA SALA (sobreviu entre escenes: reintentar segueix en cooperatiu) ----------
    public const int MaxLocalPlayers = 2;
    public static bool LobbyActive { get; private set; }
    static Gamepad lobbyPad;
    static readonly List<Gamepad> lobbyTwins = new List<Gamepad>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; JoinFrame = -1; ClearLobby(); }

    // la sala ha començat la partida amb aquest comandament per al J2
    public static void SetLobby(Gamepad pad, IList<Gamepad> twins)
    {
        LobbyActive = true;
        lobbyPad = pad;
        lobbyTwins.Clear();
        if (twins != null) foreach (Gamepad g in twins) if (g != null && g != pad) lobbyTwins.Add(g);
    }

    // es torna al menú o es comença una partida d'un sol jugador (o en línia)
    public static void ClearLobby()
    {
        LobbyActive = false;
        lobbyPad = null;
        lobbyTwins.Clear();
    }

    // abans es podia entrar prement Select (el menú de pausa encara ho mira); ara no canvia mai
    public static int JoinFrame = -1;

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
        SpawnLobbyPlayers();
    }

    // ---------- ELS JUGADORS DE LA SALA ----------

    // si la partida ve de la sala del cooperatiu, fa sortir el J2 (una sola vegada per escena)
    public static void SpawnLobbyPlayers()
    {
        if (!LobbyActive || NetGame.Active) return;
        PlayerHealth main = PlayerRef.Health;
        if (main == null || PlayerRef.Count >= MaxLocalPlayers) return;

        Gamepad pad = lobbyPad != null && lobbyPad.added ? lobbyPad : null;
        if (pad == null)
        {
            // el de la sala s'ha desconnectat: el primer comandament que hi hagi
            foreach (Gamepad g in Gamepad.all) if (g != null && !GamepadInput.IsClaimed(g)) { pad = g; break; }
        }
        Join(pad, lobbyTwins);
    }

    // per unir-se a la sala serveixen els botons del mig (Start · Options, Select · Share · Create, i el clic
    // del panell tàctil dels de PlayStation) i el botó de baix (A / Creu)
    public static bool JoinPressed(Gamepad g)
    {
        if (g == null) return false;
        if (g.startButton != null && g.startButton.wasPressedThisFrame) return true;
        if (g.selectButton != null && g.selectButton.wasPressedThisFrame) return true;
        if (g.buttonSouth != null && g.buttonSouth.wasPressedThisFrame) return true;
        UnityEngine.InputSystem.DualShock.DualShockGamepad ds = g as UnityEngine.InputSystem.DualShock.DualShockGamepad;
        return ds != null && ds.touchpadButton != null && ds.touchpadButton.wasPressedThisFrame;
    }

    // el comandament que s'uneix aquest fotograma (o null). Amb Steam / DS4Windows el mateix comandament surt
    // dos cops (el de veritat i un d'Xbox virtual) i tots dos premen alhora: el de PlayStation és el de veritat,
    // i els altres van a 'twins' (queden agafats pel mateix jugador)
    public static Gamepad DetectJoin(List<Gamepad> twins)
    {
        if (twins != null) twins.Clear();
        Gamepad chosen = null;
        foreach (Gamepad g in Gamepad.all)
        {
            if (g == null || GamepadInput.IsClaimed(g) || !JoinPressed(g)) continue;
            if (twins != null) twins.Add(g);
            if (chosen == null || (IsPlayStation(g) && !IsPlayStation(chosen))) chosen = g;
        }
        if (twins != null && chosen != null) twins.Remove(chosen);
        return chosen;
    }

    public static bool IsPlayStation(Gamepad g)
    {
        string l = (g.layout ?? "") + " " + (g.name ?? "") + " " + (g.displayName ?? "");
        return l.Contains("DualShock") || l.Contains("DualSense") || l.Contains("PlayStation") || l.Contains("PS4") || l.Contains("PS5");
    }

    // el primer número de jugador lliure (1..)
    static int FreeIndex()
    {
        for (int i = 1; i < MaxLocalPlayers; i++)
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

    static PlayerHealth Join(Gamepad pad, IList<Gamepad> twins)
    {
        PlayerHealth main = PlayerRef.Health;
        if (main == null) return null;
        int index = FreeIndex();
        if (index < 0) return null;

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
        IgnorePlayerCollisions(h);

        // l'habilitat del mateix xef (amb la seva recàrrega i els seus controls) i els seus plats
        ChefAbility mainAbility = main.GetComponent<ChefAbility>();
        ChefAbility.Attach(clone, mainAbility != null ? mainAbility.Chef : ChefRoster.Selected);
        BoonManager.CreateFor(h);
        clone.AddComponent<CoopPlayerUI>();

        Squash.Pop(clone);
        Fx.Sparkles(pos + Vector2.up * 0.3f, PlayerControls.LabelColorFor(index), 12, 0.8f);
        Fx.Dust(pos);
        GamepadInput.Rumble(pad, 0.3f, 0.4f, 0.2f);
        return h;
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
}
