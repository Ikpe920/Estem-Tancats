using System.Collections.Generic;
using UnityEngine;

public class EnemyProjectile : MonoBehaviour
{
    public int damage = 10; // ja no compta: cada cop que toca, el jugador perd un cor
    public float lifetime = 4f;

    // ---------- RESERVA DE TRETS ----------
    // Els caps disparen anelles de molts trets (i cada tret són 3 objectes amb el contorn i el halo),
    // així que no es destrueixen: es desactiven i es tornen a fer servir al tret següent.
    static readonly Dictionary<GameObject, Stack<EnemyProjectile>> pools = new Dictionary<GameObject, Stack<EnemyProjectile>>();

    // els trets actius ara mateix (en lloc de buscar-los amb FindObjectsByType)
    static readonly List<EnemyProjectile> active = new List<EnemyProjectile>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetPools() { pools.Clear(); active.Clear(); } // sense recàrrega de domini, que no quedin restes de l'altre Play

    private GameObject sourcePrefab;  // de quin prefab ve (null = no ve de la reserva, es destrueix com abans)
    private bool alive;
    private bool registered;
    private bool pendingSetup = true; // el contorn i el temps de vida es preparen al primer fotograma (com feia Start)
    private float dieAt = float.MaxValue;
    private Rigidbody2D rb;

    // el contorn i el halo: es creen un sol cop per tret i es reaprofiten
    private SpriteRenderer outlineSr, haloSr;

    // en línia: el número del tret (el mateix a l'amfitrió i als clients) i si és una còpia de client
    // (només es veu: no fa mal ni gasta escuts; el treu l'amfitrió amb EnemyShotKillMsg)
    [System.NonSerialized] public uint NetShotId;
    [System.NonSerialized] public bool cosmetic;

    // l'estat del prefab, per deixar-lo net cada cop que es reaprofita
    private bool defaultsSaved;
    private int defaultDamage;
    private float defaultLifetime;
    private Vector3 defaultScale;
    private SpriteRenderer[] renderers;
    private Color[] defaultColors;
    private Sprite[] defaultSprites;
    private int[] defaultOrders;
    private Collider2D[] colliders;
    private bool[] defaultColliderEnabled;
    private CircleCollider2D circle;
    private float defaultRadius;

    // una còpia dels trets actius (es pot destruir/desactivar mentre es recorre)
    public static List<EnemyProjectile> ActiveCopy()
    {
        return new List<EnemyProjectile>(active);
    }

    // treu un tret del joc (torna a la reserva); cridar-ho dos cops no fa res
    public static void Kill(EnemyProjectile ep)
    {
        if (ep != null) ep.Despawn();
    }

    // agafa un tret de la reserva (o en crea un) a la posició donada.
    // Si el prefab no té EnemyProjectile, es crea com sempre amb Instantiate.
    public static GameObject Spawn(GameObject prefab, Vector2 position, Quaternion rotation)
    {
        if (prefab == null) return null;
        if (prefab.GetComponent<EnemyProjectile>() == null) return Instantiate(prefab, position, rotation);

        Stack<EnemyProjectile> pool;
        if (!pools.TryGetValue(prefab, out pool))
        {
            pool = new Stack<EnemyProjectile>();
            pools[prefab] = pool;
        }

        EnemyProjectile p = null;
        while (pool.Count > 0 && p == null) p = pool.Pop(); // els de l'escena anterior ja no existeixen

        if (p == null)
        {
            GameObject go = Instantiate(prefab, position, rotation);
            p = go.GetComponent<EnemyProjectile>();
            p.sourcePrefab = prefab;
        }
        else
        {
            p.transform.SetPositionAndRotation(position, rotation);
            p.gameObject.SetActive(true);
            p.ResetState();
            if (p.rb != null) { p.rb.position = position; p.rb.rotation = rotation.eulerAngles.z; }
        }

        p.alive = true;
        p.cosmetic = false;
        p.NetShotId = 0;
        p.pendingSetup = true;
        p.dieAt = float.MaxValue;
        return p.gameObject;
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        alive = true;
        SaveDefaults();
    }

    // es desa abans que existeixin el contorn i el halo (només els del prefab)
    void SaveDefaults()
    {
        if (defaultsSaved) return;
        defaultsSaved = true;
        defaultDamage = damage;
        defaultLifetime = lifetime;
        defaultScale = transform.localScale;
        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        defaultColors = new Color[renderers.Length];
        defaultSprites = new Sprite[renderers.Length];
        defaultOrders = new int[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            defaultColors[i] = renderers[i].color;
            defaultSprites[i] = renderers[i].sprite;
            defaultOrders[i] = renderers[i].sortingOrder;
        }
        colliders = GetComponents<Collider2D>();
        defaultColliderEnabled = new bool[colliders.Length];
        for (int i = 0; i < colliders.Length; i++) defaultColliderEnabled[i] = colliders[i].enabled;
        circle = GetComponent<CircleCollider2D>();
        if (circle != null) defaultRadius = circle.radius;
    }

    // deixa el tret com el prefab (mida, dibuix, color, dany, temps de vida, efectes de cap)
    void ResetState()
    {
        SaveDefaults();
        damage = defaultDamage;
        lifetime = defaultLifetime;
        transform.localScale = defaultScale;
        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null)
            {
                renderers[i].color = defaultColors[i];
                renderers[i].sprite = defaultSprites[i];
                renderers[i].sortingOrder = defaultOrders[i];
            }
        for (int i = 0; i < colliders.Length; i++)
            if (colliders[i] != null) colliders[i].enabled = defaultColliderEnabled[i];
        if (circle != null) circle.radius = defaultRadius;
        // el contorn i el halo s'amaguen fins que Highlight els refà amb el dibuix nou (com un tret acabat de crear)
        if (outlineSr != null) outlineSr.gameObject.SetActive(false);
        if (haloSr != null) haloSr.gameObject.SetActive(false);
        if (rb != null) { rb.linearVelocity = Vector2.zero; rb.angularVelocity = 0f; }
        // els efectes de cap (gir, rastre, esclat...) tornen a zero i s'apaguen; SpawnShot els torna a encendre
        BossShotFx fx = GetComponent<BossShotFx>();
        if (fx != null) fx.ResetForReuse();
    }

    void OnEnable()
    {
        if (!registered) { active.Add(this); registered = true; }
    }

    void OnDisable()
    {
        if (registered) { active.Remove(this); registered = false; }
    }

    void Update()
    {
        if (!alive) return;
        if (pendingSetup)
        {
            // com abans a Start: ja s'hi han posat el dibuix, la mida i el temps de vida
            pendingSetup = false;
            dieAt = Time.time + lifetime;
            Highlight();
            if (!cosmetic && NetGame.IsHost) NetWorld.AnnounceShot(this); // en línia: els clients en fan una còpia
        }
        if (Time.time >= dieAt) Despawn(false);
    }

    // en lloc de Destroy: torna a la reserva (o es destrueix si no en ve de cap).
    // notify: en línia, l'amfitrió avisa els clients (no cal quan s'acaba sol o topa amb la paret: ells també ho veuen)
    void Despawn(bool notify = true)
    {
        if (!alive) return;
        alive = false;
        if (NetShotId != 0)
        {
            if (cosmetic) NetWorld.ForgetShot(this);
            else if (notify) NetWorld.ShotKilled(this);
        }

        if (sourcePrefab == null) { Destroy(gameObject); return; }

        if (rb != null) { rb.linearVelocity = Vector2.zero; rb.angularVelocity = 0f; }
        gameObject.SetActive(false);
        Stack<EnemyProjectile> pool;
        if (pools.TryGetValue(sourcePrefab, out pool)) pool.Push(this);
        else Destroy(gameObject);
    }

    // els trets dels enemics, per sobre de tot: contorn negre i un halo vermell al darrere
    void Highlight()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr == null) sr = GetComponentInChildren<SpriteRenderer>();
        if (sr == null || sr.sprite == null)
        {
            // sense dibuix, sense contorn (si ja en tenia d'un ús anterior, s'amaga)
            if (outlineSr != null) outlineSr.gameObject.SetActive(false);
            if (haloSr != null) haloSr.gameObject.SetActive(false);
            return;
        }
        sr.sortingOrder = 50;
        if (outlineSr == null)
        {
            GameObject o = new GameObject("Contorn");
            o.transform.SetParent(sr.transform, false);
            o.transform.localScale = Vector3.one * 1.3f;
            outlineSr = o.AddComponent<SpriteRenderer>();
            outlineSr.color = new Color(0.08f, 0.03f, 0.03f, 1f);
            outlineSr.sortingOrder = 49;
        }
        outlineSr.gameObject.SetActive(true);
        outlineSr.sprite = sr.sprite;
        if (haloSr == null)
        {
            GameObject h = new GameObject("Halo");
            h.transform.SetParent(sr.transform, false);
            haloSr = h.AddComponent<SpriteRenderer>();
            haloSr.sprite = HazardFx.Circle();
            haloSr.color = new Color(1f, 0.15f, 0.1f, 0.35f);
            haloSr.sortingOrder = 48;
        }
        haloSr.gameObject.SetActive(true);
        float size = Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y) * 1.9f;
        haloSr.transform.localScale = Vector3.one * size;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!alive) return; // ja ha tornat a la reserva aquest mateix fotograma

        if (other.GetComponentInParent<ArenaWalls>() != null) { Despawn(false); return; }

        BlocksShots shield = other.GetComponent<BlocksShots>();
        if (shield != null)
        {
            if (!cosmetic) shield.OnShotBlocked(); // la còpia del client no gasta la taula: ho fa l'amfitrió
            Despawn();
            return;
        }

        if (cosmetic) return; // en línia, qui decideix si toca un jugador és l'amfitrió
        PlayerHealth ph = PlayerRef.Of(other.gameObject); // el jugador que ha tocat (en cooperatiu, qualsevol)
        if (ph != null)
        {
            if (ph.IsDown) return; // un xef caigut no para els trets: li passen per sobre
            // la bola de gel del Gelater alenteix: ho fem aquí perquè, en tornar a la reserva, l'objecte
            // es desactiva i potser BossShotFx ja no rep el seu OnTriggerEnter2D
            BossShotFx fx = GetComponent<BossShotFx>();
            if (fx != null && fx.enabled && fx.slowOnHit > 0f) PlayerSlow.Apply(ph.GetComponent<PlayerMovement>(), fx.slowOnHit, 1.4f, "GLAÇAT!");
            ph.TakeDamage(); // cada cop que toca el jugador, perdi un cor
            Despawn();
        }
    }
}
