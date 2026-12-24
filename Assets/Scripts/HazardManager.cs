using UnityEngine;
using UnityEngine.SceneManagement;

// crea i canvia els perills i l'ambient de cada acte (no cal posar-lo a cap escena)
public class HazardManager : MonoBehaviour
{
    public static Vector2 ArenaSize = new Vector2(30f, 20f);
    public static Vector2 ArenaCenter = Vector2.zero;

    // mentre un cap fa una prova, els perills de la sala esperen: no en comença cap de nou ni molesten els que
    // ja hi són (cada perill mira 'Paused'). L'allarga el cap a cada fotograma; s'acaba sol
    public static float pausedUntil;
    public static bool Paused => Time.time < pausedUntil;
    // i mentre crida QUIETS! res no fa mal a cap jugador, ni els cops que ja estaven avisats (PlayerHealth.TakeDamage)
    public static float quietUntil;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetPause() { pausedUntil = quietUntil = 0f; }

    private int applied = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Init()
    {
        // amb un mètode amb nom (i no una lambda) es pot treure abans de tornar-lo a posar:
        // sense recàrrega del domini a l'editor, si no, s'acumularia a cada Play
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneNames.Game) return;
        EnsureExists();
    }

    // crea els perills (taules, caixes...) i les portes si encara no hi són. El WaveSpawner també ho
    // demana en començar: així no depèn que l'avís de l'escena carregada arribi fins aquí
    public static void EnsureExists()
    {
        if (FindAnyObjectByType<HazardManager>() == null) new GameObject("Perills").AddComponent<HazardManager>();
        if (DoorManager.Instance == null) new GameObject("Portes").AddComponent<DoorManager>();
    }

    void Awake()
    {
        ArenaWalls walls = FindAnyObjectByType<ArenaWalls>();
        if (walls != null)
        {
            ArenaSize = walls.size;
            ArenaCenter = walls.transform.position;
        }
    }

    void OnEnable()
    {
        ActManager.OnActChanged += Apply;
    }

    void OnDisable()
    {
        ActManager.OnActChanged -= Apply;
    }

    void Start()
    {
        ActManager am = FindAnyObjectByType<ActManager>();
        Apply(am != null ? am.currentAct : 0);
    }

    void Apply(int act)
    {
        act = ((act % 8) + 8) % 8;
        if (act == applied) return;
        applied = act;

        Clear();

        if (NetGame.IsPuppetWorld)
        {
            // en línia, al client: els perills de debò són a l'amfitrió (els seus objectes arriben per xarxa);
            // aquí només l'aspecte i el que és de cada pantalla
            switch (act)
            {
                case 3: Add<WindHazard>().visualOnly = true; break;   // les ratlles del vent (l'empenta la posa l'amfitrió)
                case 4: Add<DarknessHazard>(); break;                  // la foscor al voltant del jugador d'aquí
                case 6: Add<ColdAirHazard>().visualOnly = true; break; // la neu que cau
            }
            int lk = ActManager.LookOf(act);
            if (ArenaWalls.Instance != null) ArenaWalls.Instance.SetSkin(WallSkin.Get(lk), Color.white);
            if (DoorManager.Instance != null) DoorManager.Instance.SetAct(lk);
            return;
        }

        switch (act)
        {
            case 0: Add<TableHazard>(); break;
            case 1: Add<SlipperyHazard>(); Add<BottleHazard>(); break;
            case 2: Add<FireHazard>(); break;
            case 3: Add<WindHazard>(); break;
            case 4: Add<LightningHazard>(); Add<DarknessHazard>(); break;
            case 5: Add<BarrelRollHazard>(); Add<WineLeakHazard>(); break;                        // el celler: bótes que rodolen i vi vessat
            case 6: Add<IcicleHazard>(); Add<ColdAirHazard>(); break;                             // la cambra: estalactites i el fred
            case 7: Add<LiveSpotHazard>(); Add<TomatoHazard>(); Add<FallingLightHazard>(); break; // el plató: focus en directe, tomàquets i focus que cauen
        }

        // les caixes destructibles surten a tots els actes
        int look = ActManager.LookOf(act);
        Add<PropsHazard>().act = look;

        // l'aspecte de l'acte: parets i portes
        if (ArenaWalls.Instance != null) ArenaWalls.Instance.SetSkin(WallSkin.Get(look), Color.white);
        if (DoorManager.Instance != null) DoorManager.Instance.SetAct(look);
    }

    T Add<T>() where T : Component
    {
        GameObject go = new GameObject(typeof(T).Name);
        go.transform.SetParent(transform, false);
        return go.AddComponent<T>();
    }

    void Clear()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
            Destroy(transform.GetChild(i).gameObject);

        // cooperatiu: el vent i el terra relliscós es netegen a tots els jugadors
        foreach (PlayerHealth ph in PlayerRef.All)
        {
            if (ph == null) continue;
            PlayerMovement pm = ph.GetComponent<PlayerMovement>();
            if (pm == null) continue;
            pm.externalPush = Vector2.zero;
            pm.slipUntil = 0f;
        }
    }
}