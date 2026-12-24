using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Enemy : MonoBehaviour
{
    public static float speedMultiplier = 1f;
    public static int Alive;   // enemics vius a l'escena (el WaveSpawner el fa servir en lloc de FindObjectsByType)

    // reseteja els estàtics a l'inici i cada cop que es carrega una escena
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        speedMultiplier = 1f;
        Alive = 0;
        All.Clear();
        obstacleCache.Clear();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        obstacleCache.Clear(); // els col·lisionadors de l'escena anterior ja no hi són
        speedMultiplier = 1f; // els boons de lentitud no s'arrosseguen entre partides
    }

    [Header("Estadístiques")]
    public float speed = 2f;
    public int maxHealth = 3;
    public float damageCooldown = 1f;
    public int points = 10;
    public float damageMultiplier = 1f;
    [HideInInspector] public DmgKind weakness = DmgKind.None; // el posa el WaveSpawner als caps
    [HideInInspector] public float lastBlastTime = -10f;      // l'última explosió que l'ha tocat (una cada 0,25 s)

    [Header("Tirador (opcional)")]
    public bool isShooter = false;
    public float stopDistance = 6f;
    public float fireInterval = 2f;
    public float shotSpeed = 6f;
    public GameObject shotPrefab;

    public Sprite spriteFront;
    public Sprite spriteBack;

    private int health;
    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private Transform player;          // el jugador que persegueix (en cooperatiu, el dret més proper)
    private static int retargetCounter; // per repartir els canvis d'objectiu entre clients (sense Random)
    private int retargetJitter;
    private PlayerHealth targetHealth;
    private float retargetAt;
    private float nextDamageTime;
    private float nextShotTime;
    public int CurrentHealth => health;
    public bool canBeKnockedBack = true;
    [HideInInspector] public bool isBoss;   // el posa el WaveSpawner: els caps tenen més "suc" als impactes
    [HideInInspector] public bool externalMovement;
    // les proves dels caps (BossProves):
    [System.NonSerialized] public bool isDecoy;         // un doble del cap: ho sembla en tot, però no compta com a cap viu
    [System.NonSerialized] public float harmlessUntil;  // fins llavors, tocar-lo no fa mal
    public bool Invisible => spriteRenderer != null && !spriteRenderer.enabled; // un cap que ha desaparegut: ni fletxa
    // rep cada cop ja calculat; si torna true, el cop es veu i se sent igual, però no treu vida
    [System.NonSerialized] public System.Func<Enemy, int, bool> hitFilter;
    private Vector2 knockbackVelocity;
    private float knockbackUntil;
    private float frozenUntil;
    private bool mirarAmunt = false;

    public static event System.Action<Enemy> OnKilled;

    // en línia, al client: és una marioneta (la mou l'amfitrió; el mal que rep s'envia a l'amfitrió)
    [System.NonSerialized] public bool IsPuppet;
    // la clau del Bestiari que ha calculat l'amfitrió (la marioneta no té els components per saber-la)
    [System.NonSerialized] public string NetKey;

    private float slowUntil;
    private float slowFactor = 1f;
    private Color baseColor = Color.white;
    private bool hasBaseColor;
    private bool dead;
    private float hitFlashUntil;

    private enum ColorState { Unset, Base, Flash, Slow }
    private ColorState colorState = ColorState.Unset;

    private readonly List<SpriteRenderer> spriteRenderers = new List<SpriteRenderer>();
    private readonly List<Color> baseColors = new List<Color>();
    private bool renderersCached;

    void Awake()
    {
        retargetJitter = retargetCounter++ & 7;
        if (GetComponent<WalkAnimator>() == null) gameObject.AddComponent<WalkAnimator>(); // animació de caminar
        rb = GetComponent<Rigidbody2D>();
        if (rb != null) rb.interpolation = RigidbodyInterpolation2D.Interpolate; // moviment suau
        health = maxHealth;
        CacheRenderers();
    }

    // tots els clients vius (les fletxes de la vora de la pantalla els fan servir)
    public static readonly List<Enemy> All = new List<Enemy>();

    void OnEnable()  { Alive++; All.Add(this); }
    void OnDisable() { Alive--; All.Remove(this); }

    void CacheRenderers()
    {
        if (renderersCached && spriteRenderers.Count > 0) return;
        spriteRenderers.Clear();
        baseColors.Clear();
        GetComponentsInChildren<SpriteRenderer>(true, spriteRenderers);
        for (int i = 0; i < spriteRenderers.Count; i++)
        {
            if (spriteRenderers[i] != null)
            {
                baseColors.Add(spriteRenderers[i].color);
                if (!hasBaseColor)
                {
                    baseColor = spriteRenderers[i].color;
                    hasBaseColor = true;
                }
                if (spriteRenderer == null)
                    spriteRenderer = spriteRenderers[i];
            }
            else
            {
                baseColors.Add(Color.white);
            }
        }
        renderersCached = spriteRenderers.Count > 0;
    }

    void Start()
    {
        if (IsPuppet) { Squash.Pop(gameObject); return; }
        if (NetGame.IsHost) NetWorld.RegisterEnemy(this); // en línia: els clients en veuran una marioneta
        RefreshTarget(true);
        if (rb != null) lastProgressPos = rb.position;
        lastProgressTime = Time.time;
        nextShotTime = Time.time + Random.Range(0.5f, fireInterval);
        Squash.Pop(gameObject); // apareix amb un "boing"
    }

    // cooperatiu: persegueix el jugador dret més proper. No el revisa cada fotograma (cada ~0,45 s),
    // així no tremola entre dos jugadors que són a la mateixa distància; si el seu cau, en busca un altre de seguida
    void RefreshTarget(bool force = false)
    {
        float now = Time.time;
        bool lost = targetHealth == null || (targetHealth.IsDown && PlayerRef.StandingCount > 0);
        if (!force && !lost && now < retargetAt) return;
        retargetAt = now + 0.4f + retargetJitter * 0.0125f; // sense Random: no toca la llavor de les partides diàries
        targetHealth = PlayerRef.NearestHealth(transform.position);
        if (targetHealth != null) player = targetHealth.transform;
        else
        {
            GameObject p = PlayerRef.Root; // sense cap jugador registrat: el de sempre
            player = p != null ? p.transform : null;
        }
    }

    // el jugador que té de víctima ara mateix (els clients especials el fan servir per apuntar)
    public Transform Target { get { RefreshTarget(); return player; } }
    public PlayerHealth TargetHealth { get { RefreshTarget(); return targetHealth; } }

    // de quin jugador és el cos que ha tocat (o null). Barat: com a molt 4 comparacions i cap GetComponent
    public static PlayerHealth PlayerOfBody(Collision2D c)
    {
        Rigidbody2D r = c.rigidbody;
        GameObject go = r != null ? r.gameObject : c.gameObject;
        IReadOnlyList<PlayerHealth> all = PlayerRef.All;
        for (int i = 0; i < all.Count; i++)
            if (all[i] != null && all[i].gameObject == go) return all[i];
        return null;
    }

    public void Freeze(float duration)
    {
        if (IsPuppet) { NetWorld.SendEffect(this, NetWorld.EffFreeze, Vector2.zero, duration, 0f); return; }
        frozenUntil = Mathf.Max(frozenUntil, Time.time + duration);
    }

    public void Slow(float factor, float duration)
    {
        if (IsPuppet) { NetWorld.SendEffect(this, NetWorld.EffSlow, Vector2.zero, factor, duration); return; }
        // si ja està frenat, es queda el frenat més fort i el que dura més (així una zona gelada
        // no afluixa el frenat d'un projectil de Sorbet, ni al revés)
        if (Time.time < slowUntil)
        {
            slowFactor = Mathf.Min(slowFactor, factor);
            slowUntil = Mathf.Max(slowUntil, Time.time + duration);
        }
        else
        {
            slowFactor = factor;
            slowUntil = Time.time + duration;
        }
    }

    public void ApplyActDifficulty(float healthMultiplier, float speedBonus)
    {
        if (healthMultiplier != 1f)
        {
            maxHealth = Mathf.Max(1, Mathf.RoundToInt(maxHealth * healthMultiplier));
            health = maxHealth;
        }
        if (speedBonus != 0f) speed += speedBonus;
    }

    public void OverrideStats(int newMaxHealth, float newSpeed)
    {
        maxHealth = Mathf.Max(1, newMaxHealth);
        health = maxHealth;
        speed = newSpeed;
    }

    public void SetTint(Color color)
    {
        baseColor = color;
        hasBaseColor = true;
        if (!renderersCached || spriteRenderers.Count == 0)
            CacheRenderers();
        if (baseColors.Count == 0 && spriteRenderers.Count > 0)
        {
            for (int i = 0; i < spriteRenderers.Count; i++)
                baseColors.Add(spriteRenderers[i] != null ? spriteRenderers[i].color : color);
        }
        for (int i = 0; i < spriteRenderers.Count; i++)
        {
            if (spriteRenderers[i] != null)
            {
                if (baseColors.Count > i) baseColors[i] = color;
                spriteRenderers[i].color = color;
            }
        }
        colorState = ColorState.Unset;
    }

    void FixedUpdate()
    {
        if (dead || IsPuppet) return; // ja surt volant (CartoonDeath): no cal moure'l més
        if (Time.time < knockbackUntil)
        {
            rb.linearVelocity = knockbackVelocity;
            lastProgressTime = Time.time; // empès o glaçat no vol dir encallat
            return;
        }
        if (Time.time < frozenUntil)
        {
            rb.linearVelocity = Vector2.zero;
            lastProgressTime = Time.time;
            return;
        }
        RefreshTarget();
        if (player == null)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        Vector2 toPlayer = (Vector2)player.position - rb.position;
        UpdateFacingSprite(toPlayer);

        if (externalMovement) { lastProgressTime = Time.time; return; }

        if (isShooter && toPlayer.magnitude <= stopDistance)
        {
            rb.linearVelocity = Vector2.zero;
        }
        else
        {
            float slow = Time.time < slowUntil ? slowFactor : 1f;
            Vector2 dir = SteerAround(toPlayer.normalized, toPlayer.magnitude);
            rb.linearVelocity = dir * speed * speedMultiplier * slow;
            return;
        }
        lastProgressTime = Time.time; // quiet a propòsit (tirador): no compta com encallat
    }

    // ---------- ESQUIVAR CAIXES, TAULES I PARETS ----------
    // Abans anaven en línia recta cap al jugador i, si hi havia una caixa al mig, s'hi quedaven enganxats.
    // Ara miren una mica endavant: si hi ha un obstacle, el voregen pel costat que els queda més a prop.
    // I si tot i així porten una estona sense avançar, fan un pas de costat per desencallar-se.

    [Header("Esquivar obstacles")]
    public float avoidLookAhead = 1.4f;   // fins on miren endavant (unitats)

    static readonly List<RaycastHit2D> castHits = new List<RaycastHit2D>(8);
    static readonly Dictionary<Collider2D, bool> obstacleCache = new Dictionary<Collider2D, bool>(); // col·lisionador -> és obstacle?

    private float bodyRadius = -1f;
    private int avoidSide;              // per quin costat el voregem (1 o -1), perquè no dubti a cada pas
    private float avoidUntil;
    private Vector2 lastProgressPos;
    private float lastProgressTime;
    private float unstickUntil;
    private Vector2 unstickDir;

    Vector2 SteerAround(Vector2 desired, float distToPlayer)
    {
        float now = Time.time;
        if (now < unstickUntil) return unstickDir;

        // fa estona que no avança? un pas de costat
        if ((rb.position - lastProgressPos).sqrMagnitude > 0.04f)
        {
            lastProgressPos = rb.position;
            lastProgressTime = now;
        }
        else if (now - lastProgressTime > 0.6f)
        {
            lastProgressTime = now;
            float side = Random.value < 0.5f ? 1f : -1f;
            unstickDir = (new Vector2(desired.y, -desired.x) * side - desired * 0.3f).normalized;
            unstickUntil = now + 0.45f;
            return unstickDir;
        }

        if (bodyRadius < 0f) bodyRadius = BodyRadius();
        float look = Mathf.Min(avoidLookAhead, distToPlayer - bodyRadius);
        if (look <= 0.05f) return desired; // ja és a sobre del jugador

        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = false;
        int n = Physics2D.CircleCast(rb.position, bodyRadius * 0.9f, desired, filter, castHits, look);

        for (int i = 0; i < n; i++)
        {
            RaycastHit2D hit = castHits[i];
            if (!IsObstacle(hit.collider)) continue;

            // per quin costat: el contrari d'on queda el centre de l'obstacle (i sense canviar a mig camí)
            if (avoidSide == 0 || now > avoidUntil)
            {
                Vector2 toCenter = (Vector2)hit.collider.bounds.center - rb.position;
                float cross = desired.x * toCenter.y - desired.y * toCenter.x; // > 0: el centre queda a l'esquerra
                avoidSide = cross > 0f ? 1 : -1;                               // 1 = cap a la dreta
            }
            avoidUntil = now + 0.4f;

            // llisquem per la cara de l'obstacle cap al costat triat
            Vector2 sidePerp = new Vector2(desired.y, -desired.x) * avoidSide;
            Vector2 tangent = new Vector2(-hit.normal.y, hit.normal.x);
            if (Vector2.Dot(tangent, sidePerp) < 0f) tangent = -tangent;

            float closeness = 1f - Mathf.Clamp01(hit.distance / look);
            return (tangent + desired * (1f - closeness) * 0.5f).normalized;
        }

        return desired;
    }

    // un obstacle és qualsevol cosa sòlida que no sigui un client ni el jugador
    bool IsObstacle(Collider2D c)
    {
        if (c == null || c.isTrigger) return false;
        if (c.attachedRigidbody != null && c.attachedRigidbody == rb) return false; // ell mateix

        if (obstacleCache.TryGetValue(c, out bool cached)) return cached;

        bool obstacle = c.GetComponentInParent<Enemy>() == null && c.GetComponentInParent<PlayerHealth>() == null;
        obstacleCache[c] = obstacle;
        return obstacle;
    }

    float BodyRadius()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col == null) return 0.3f;
        Vector3 ext = col.bounds.extents;
        float r = Mathf.Min(ext.x, ext.y);
        return r > 0.01f ? r : 0.3f;
    }

    void UpdateFacingSprite(Vector2 toPlayer)
    {
        if (!renderersCached || spriteRenderers.Count == 0)
            CacheRenderers();
        if (spriteRenderers.Count == 0) return;
        SpriteRenderer targetSr = spriteRenderer != null ? spriteRenderer : spriteRenderers[0];
        float dist = toPlayer.magnitude;
        if (dist < 0.001f) return;
        float relY = toPlayer.y / dist;
        if (relY > 0.35f) mirarAmunt = true;
        else if (relY < -0.35f) mirarAmunt = false;
        Sprite target = mirarAmunt ? spriteBack : spriteFront;
        if (target != null && targetSr.sprite != target) targetSr.sprite = target;
    }

    void Update()
    {
        if (IsPuppet) return; // la marioneta: el dibuix i el color arriben de l'amfitrió
        if (!renderersCached || spriteRenderers.Count == 0)
            CacheRenderers();

        UpdateColor();
        RefreshTarget();
        UpdateShooting(); // abans el "return" del flaix/frenat se saltava el tir

        AttackTell();

        // frenat pel gel: li cauen flocs de neu
        if (Time.time < slowUntil && Random.value < Time.deltaTime * 7f)
            Fx.Snowflake((Vector2)transform.position + new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(0.1f, 0.6f)));
    }

    // ---------- L'AVÍS D'ATAC (dibuix animat) ----------
    // quan un client és a tocar del xef, aixeca la forquilla i el ganivet i s'arronsa per agafar embranzida
    static Sprite attackIcon;
    private float nextTell;
    private SpriteRenderer tellIcon;
    private float tellUntil;

    void AttackTell()
    {
        if (isBoss || isShooter || dead || player == null || Time.time < harmlessUntil) return;
        if (tellIcon != null && tellIcon.enabled)
        {
            float left = tellUntil - Time.time;
            if (left <= 0f) tellIcon.enabled = false; // s'amaga i es torna a fer servir (no es crea i destrueix cada cop)
            else tellIcon.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 40f) * 12f);
        }
        if (Time.time < nextTell) return;
        if (((Vector2)player.position - (Vector2)transform.position).sqrMagnitude > 1.8f * 1.8f) return;
        nextTell = Time.time + Random.Range(1.2f, 1.8f);
        Squash.Kick(gameObject, -0.2f, 0.25f); // s'arronsa i s'estira, com qui agafa embranzida
        if (attackIcon == null) attackIcon = Resources.Load<Sprite>("Decor/Atac");
        if (attackIcon == null || (tellIcon != null && tellIcon.enabled)) return;
        if (tellIcon == null)
        {
            GameObject go = new GameObject("AvisAtac");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            tellIcon = go.AddComponent<SpriteRenderer>();
            tellIcon.sprite = attackIcon;
            tellIcon.sortingOrder = 30;
        }
        float inv = transform.localScale.x != 0f ? 1f / Mathf.Abs(transform.localScale.x) : 1f;
        tellIcon.transform.localScale = Vector3.one * 0.55f * inv;
        tellIcon.enabled = true;
        tellUntil = Time.time + 0.45f;
    }

    // només toca els sprites quan canvia l'estat (abans els reescrivia cada frame)
    void UpdateColor()
    {
        float now = Time.time;
        ColorState wanted = now < hitFlashUntil ? ColorState.Flash
                          : now < slowUntil ? ColorState.Slow
                          : ColorState.Base;
        if (wanted == colorState) return;
        colorState = wanted;

        Color slowColor = new Color(0.5f, 0.8f, 1f);
        for (int i = 0; i < spriteRenderers.Count; i++)
        {
            if (spriteRenderers[i] == null) continue;

            if (wanted == ColorState.Flash)
            {
                spriteRenderers[i].color = Color.white;
                continue;
            }

            Color baseCol = baseColors.Count > i ? baseColors[i] : (hasBaseColor ? baseColor : spriteRenderers[i].color);
            spriteRenderers[i].color = wanted == ColorState.Slow ? Color.Lerp(baseCol, slowColor, 0.6f) : baseCol;
        }
    }

    void UpdateShooting()
    {
        if (!isShooter || player == null || shotPrefab == null) return;
        if (dead || Time.time < frozenUntil || PlayerHealth.IsDying) return; // glaçat no dispara, ni quan el xef ja cau
        float d = Vector2.Distance(transform.position, player.position);
        if (d <= stopDistance + 1f && Time.time >= nextShotTime)
        {
            nextShotTime = Time.time + fireInterval;
            Shoot();
        }
    }

    void Shoot()
    {
        Vector2 dir = ((Vector2)player.position - (Vector2)transform.position).normalized;
        GameObject s = EnemyProjectile.Spawn(shotPrefab, (Vector2)transform.position + dir * 0.6f, Quaternion.identity); // de la reserva de trets
        if (s == null) return;
        Rigidbody2D srb = s.GetComponent<Rigidbody2D>();
        if (srb != null) srb.linearVelocity = dir * shotSpeed;
    }

    public void TakeDamage(int amount, bool crit = false)
    {
        if (dead) return;
        if (IsPuppet) { NetWorld.SendHit(this, amount, crit); return; } // el mal el posa l'amfitrió
        int dealt = Mathf.RoundToInt(amount * damageMultiplier);
        // punt feble dels caps: el tipus de mal que no suporten fa el doble
        if (weakness != DmgKind.None && (DamageKind.Current == weakness || (weakness == DmgKind.Crit && crit)))
        {
            dealt *= 2;
            DamageKind.ShowWeak(this);
        }
        bool absorbed = hitFilter != null && hitFilter(this, dealt);
        if (!absorbed) health -= dealt;
        ForceHitFlash();
        if (health > 0) AudioManager.Play(crit ? "crit" : "hit"); // si mor, ja sona la mort

        // "suc" de l'impacte: número de dany (groc als crítics) i una mica de pausa als crítics
        DamageNumber.Spawn((Vector2)transform.position + Vector2.up * 0.7f, dealt, crit);
        if (crit) HitStop.Do(0.045f, false, 0.5f); // amb molts crítics seguits, no s'encalla el joc a pausetes

        // els caps trontollen una mica a cada cop
        if (isBoss && health > 0) CameraFX.Shake(0.07f, crit ? 0.1f : 0.05f);

        // dibuix animat: s'aixafa amb el cop i rebota
        if (health > 0) Squash.Hit(gameObject, isBoss ? (crit ? 0.18f : 0.1f) : (crit ? 0.4f : 0.28f));

        if (health <= 0 && !dead)
        {
            dead = true;
            AudioManager.Play(isBoss ? "explosion" : "enemy_die");
            if (isBoss) Fx.Explosion(transform.position, 2.2f, 2f);
            // dibuix animat: surt volant girant i fa "puf" a dalt de tot
            Transform from = PlayerRef.Nearest(transform.position); // surt volant lluny del jugador més proper
            Vector2 fromPos = from != null ? (Vector2)from.position : (Vector2)transform.position + Vector2.down;
            NetWorld.EnemyDied(this, fromPos); // en línia: els clients en fan la mateixa mort
            CartoonDeath.Launch(this, fromPos);
            if (isBoss) GamepadInput.Rumble(0.8f, 0.8f, 0.45f);
            if (ScoreManager.Instance != null)
                ScoreManager.Instance.AddKill(points, transform.position);
            CameraFX.Shake(0.14f, 0.12f);
            if (isBoss)
            {
                // matar un cap: pausa llarga i un bon xoc de càmera (el de després guanya al de dalt)
                HitStop.Do(0.2f, true);
                CameraFX.Shake(0.6f, 0.35f);
            }
            // si algun subscriptor peta, el client mort s'ha d'esborrar igualment
            try { OnKilled?.Invoke(this); }
            finally { Destroy(gameObject); }
        }
    }

    // ---------- PER ALS CLIENTS ESPECIALS (EnemyVariants) ----------

    public bool IsDead => dead;
    public Color BaseTint => hasBaseColor ? baseColor : Color.white; // el color sense el flaix del cop
    public int MaxHealth => maxHealth;

    // empès o glaçat: no es pot moure pel seu compte
    public bool IsStunned => Time.time < knockbackUntil || Time.time < frozenUntil;

    // la velocitat real ara mateix (amb els boons de lentitud i el gel)
    public float MoveSpeed => speed * speedMultiplier * (Time.time < slowUntil ? slowFactor : 1f);

    public void Heal(int amount)
    {
        if (dead || amount <= 0) return;
        health = Mathf.Min(maxHealth, health + amount);
    }

    // desapareix sense donar punts ni comptar com a baixa (el de l'olla, quan explota sol)
    public void RemoveSilently()
    {
        if (dead) return;
        dead = true;
        Destroy(gameObject);
    }

    // fora el fred, el foc i el flaix que porti a sobre (un cap amb dobles no s'ha de poder reconèixer)
    public void ClearStatus()
    {
        slowUntil = frozenUntil = hitFlashUntil = 0f;
        EnemyBurn burn = GetComponent<EnemyBurn>();
        if (burn != null) Destroy(burn);
    }

    public void ForceHitFlash()
    {
        if (dead) return;
        Flash(Color.white, 0.1f);
    }

    public void Flash(Color color, float duration)
    {
        if (dead) return;
        if (!renderersCached || spriteRenderers.Count == 0)
            CacheRenderers();
        if (spriteRenderers.Count == 0) return;
        for (int i = 0; i < spriteRenderers.Count; i++)
        {
            if (spriteRenderers[i] != null)
                spriteRenderers[i].color = color;
        }
        hitFlashUntil = Time.time + duration;
        colorState = ColorState.Flash;
    }

    private float knockResistUntil;

    public void Knockback(Vector2 direction, float force, float duration)
    {
        if (IsPuppet) { NetWorld.SendEffect(this, NetWorld.EffKnock, direction, force, duration); return; }
        if (!canBeKnockedBack) return;
        if (!isBoss)
        {
            // els clients aguanten l'empenta: com més a prop del xef, menys els empenyen
            // (si no, una pluja de trets no els deixa arribar mai), i si ja els acaben d'empènyer, gairebé gens
            float res = 0.85f;
            if (player != null)
            {
                float d = Vector2.Distance(player.position, transform.position);
                res = d < 2.5f ? 0.2f : d < 5f ? 0.5f : 0.85f;
            }
            if (Time.time < knockResistUntil) res *= 0.3f;
            knockResistUntil = Time.time + 0.35f;
            force *= res;
            duration *= Mathf.Lerp(0.4f, 1f, res);
        }
        knockbackVelocity = direction.normalized * force;
        knockbackUntil = Time.time + duration;
    }

    void OnCollisionStay2D(Collision2D collision)
    {
        // primer les comprovacions barates: aquest mètode es crida a cada pas de física per cada contacte
        if (dead || IsPuppet || Time.time < nextDamageTime || Time.time < harmlessUntil) return;
        PlayerHealth ph = PlayerOfBody(collision); // el jugador que ha tocat (en cooperatiu, pot ser qualsevol)
        if (ph != null && !ph.IsDown)
        {
            ph.TakeDamage();
            nextDamageTime = Time.time + damageCooldown;
        }
    }

    // ---------- EN LÍNIA: LA MARIONETA (client) ----------

    // la vida i si és mort, tal com els té l'amfitrió (la barra del cap, els trets que ja no el toquen)
    public void NetApply(int hp, int max, bool isDead)
    {
        health = hp;
        maxHealth = Mathf.Max(1, max);
        if (isDead) dead = true;
    }

    // el dibuix de la marioneta s'ha refet: tornar a buscar els SpriteRenderers
    public void ResetRenderCache()
    {
        renderersCached = false;
        spriteRenderers.Clear();
        baseColors.Clear();
        spriteRenderer = null;
        hasBaseColor = false;
        CacheRenderers();
    }

    // l'amfitrió diu que ha mort: la mateixa sortida volant i els subscriptors d'aquest ordinador
    // (monedes d'experiència, estadístiques, Bestiari, plats...)
    public void PuppetKilled(Vector2 from, DmgKind kind)
    {
        if (!IsPuppet) return;
        dead = true;
        DmgKind prev = DamageKind.Current;
        DamageKind.Current = kind;
        try
        {
            CartoonDeath.Launch(this, from);
            OnKilled?.Invoke(this);
        }
        catch (System.Exception ex) { Debug.LogException(ex); }
        finally { DamageKind.Current = prev; }
        NetEnemy ne = GetComponent<NetEnemy>();
        if (ne != null) ne.HidePuppet(); // ara ja vola la còpia; la marioneta desapareix tot seguit
    }
}
