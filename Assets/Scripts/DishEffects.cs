using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  EFECTES DELS PLATS NOUS (el BoonManager els afegeix al jugador)
// =====================================================================
//   Olives farcides    -> OrbitingOlives: olives que giren al teu voltant i fan mal
//   Romesco            -> RomescoWave: quan et toquen, una ona empeny i fa mal als clients de prop
//   Panellets          -> PanelletsRing: en fer el dash, llences panellets en cercle
//   Coca de recapte    -> KillBurst: els clients de vegades esclaten en morir
// (Les Mandonguilles, que fan rebotar els trets, són a Projectile.)

// ---------- OLIVES FARCIDES ----------
public class OrbitingOlives : MonoBehaviour
{
    public int count = 0;            // olives que giren
    public float radius = 1.6f;
    public float degreesPerSecond = 200f;
    public int damage = Damage1;
    public const int Damage1 = 1;

    private readonly List<Transform> olives = new List<Transform>();
    private readonly Dictionary<Enemy, float> nextHit = new Dictionary<Enemy, float>();
    private static readonly List<Enemy> buffer = new List<Enemy>();
    private static readonly List<Enemy> stale = new List<Enemy>(); // per netejar 'nextHit' sense crear llistes
    private float angle;

    public void AddOlives(int n)
    {
        count += n;
        while (olives.Count < count)
        {
            olives.Add(Draw(transform));
        }
        nextNet = 0f;
    }

    public const float NetEvery = 1f; // en línia: cada quant es diu als altres quantes olives hi ha i on són
    private float nextNet;

    public static Transform Draw(Transform parent)
    {
        GameObject go = new GameObject("Oliva");
        go.transform.SetParent(parent, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = PropArt.Olive();
        sr.sortingOrder = 4;
        return go.transform;
    }

    // les olives, repartides en cercle
    public static void Place(List<Transform> olives, Vector3 center, float angle, float r)
    {
        for (int i = 0; i < olives.Count; i++)
        {
            if (olives[i] == null) continue;
            float a = (angle + i * 360f / olives.Count) * Mathf.Deg2Rad;
            olives[i].position = center + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * r;
            olives[i].rotation = Quaternion.identity;
        }
    }

    void Update()
    {
        if (olives.Count == 0) return;
        bool evo = Evo.Has(EvoId.OlivesAnxova, this); // plat estrella: triple de mal, més de pressa i més lluny
        angle += degreesPerSecond * (evo ? 1.5f : 1f) * Time.deltaTime;
        int dmg = SetBonuses.Has(SetId.SpicyOlives, this) ? damage * 2 : damage; // Aperitiu picant
        if (evo) dmg *= 3;
        float r = (radius + (evo ? 0.6f : 0f)) * DishArea.Of(this);

        Place(olives, transform.position, angle, r);
        if (Time.unscaledTime >= nextNet)
        {
            nextNet = Time.unscaledTime + NetEvery;
            NetDish.Send(DishFx.Olives, this, transform.position,
                new Vector2(degreesPerSecond * (evo ? 1.5f : 1f), Mathf.Repeat(angle, 360f)) / 100f, olives.Count, r);
        }

        // cada client pot rebre una olivada cada 0,5 s
        // (sobre una còpia, feta un cop per fotograma: un client que mor pot fer-ne sortir d'altres, com el Golafre)
        buffer.Clear();
        buffer.AddRange(Enemy.All);

        for (int i = 0; i < olives.Count; i++)
        {
            Vector3 world = olives[i].position;

            foreach (Enemy e in buffer)
            {
                if (e == null || e.IsDead) continue;
                if (((Vector2)e.transform.position - (Vector2)world).sqrMagnitude > 0.55f * 0.55f) continue;
                if (nextHit.TryGetValue(e, out float t) && Time.time < t) continue;
                nextHit[e] = Time.time + 0.5f;
                e.TakeDamage(dmg);
            }
        }

        // que la llista no creixi amb clients que ja no hi són: es treuen els morts i els que ja poden tornar a rebre
        // (abans es buidava sencera, i els clients de prop rebien una olivada de més)
        if (nextHit.Count > 64)
        {
            stale.Clear();
            foreach (KeyValuePair<Enemy, float> kv in nextHit)
                if (kv.Key == null || kv.Key.IsDead || Time.time >= kv.Value) stale.Add(kv.Key);
            for (int k = 0; k < stale.Count; k++) nextHit.Remove(stale[k]);
            stale.Clear();
        }
    }
}

// ---------- ROMESCO ----------
public class RomescoWave : MonoBehaviour
{
    public float radius = Radius1;
    public int damage = Damage1;
    public const float Radius1 = 2.5f, RadiusStep = 0.6f; // el nivell 1, i el que suma cada nivell
    public const int Damage1 = 2, DamageStep = 1;

    private PlayerHealth health;
    private int lastLives = -1;

    void Awake() { health = GetComponent<PlayerHealth>(); }

    void OnEnable()
    {
        if (health == null) health = GetComponent<PlayerHealth>();
        if (health != null) { health.OnLivesChanged += Changed; lastLives = health.CurrentLives; }
    }

    void OnDisable() { if (health != null) health.OnLivesChanged -= Changed; }

    private float nextAuto;

    // Romesco de Tarragona (plat estrella): l'ona surt sola cada 5 s
    void Update()
    {
        if (!Evo.Has(EvoId.RomescoTarragona, this) || PlayerHealth.IsDying || Time.timeScale == 0f) return;
        if (Time.time < nextAuto) return;
        nextAuto = Time.time + 5f;
        Wave();
    }

    void Changed(int lives)
    {
        bool hit = lastLives >= 0 && lives < lastLives;
        lastLives = lives;
        if (!hit || lives <= 0) return;
        Wave();
    }

    void Wave()
    {
        float r = (SetBonuses.Has(SetId.Revenge, this) ? radius * 2f : radius) * DishArea.Of(this); // Salsa de revenja
        Vector2 pos = transform.position;
        Fx.Shockwave(pos, r * 0.5f, new Color(0.95f, 0.45f, 0.2f));
        AudioManager.Play("explosion", 0.6f);
        List<Collider2D> hits = Phys.Circle(pos, r); // sense crear llistes noves
        try
        {
            for (int i = 0; i < hits.Count; i++)
            {
                Enemy e = hits[i] != null ? hits[i].GetComponentInParent<Enemy>() : null;
                if (e == null || e.IsDead) continue;
                e.TakeDamage(damage);
                e.Knockback((Vector2)e.transform.position - pos, 10f, 0.2f);
            }
        }
        finally { Phys.Release(hits); }
    }
}

// ---------- PANELLETS ----------
public class PanelletsRing : MonoBehaviour
{
    public int count = 0; // panellets per dash
    static Sprite panellet;

    private PlayerMovement movement;
    private PlayerShooting shooting;
    private bool wasDashing;
    private float nextAuto;

    void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        shooting = GetComponent<PlayerShooting>();
    }

    void Update()
    {
        if (movement == null || shooting == null || count <= 0) return;
        bool dashing = movement.IsDashing;
        if (dashing && !wasDashing) Throw();
        wasDashing = dashing;
        // Castanyada eterna (plat estrella): també sense dash, cada 2,5 s
        if (Evo.Has(EvoId.CastanyadaEterna, this) && Time.timeScale > 0f && Time.time >= nextAuto) { nextAuto = Time.time + 2.5f; Throw(); }
    }

    void Throw()
    {
        if (shooting.projectilePrefabs == null || shooting.projectilePrefabs.Length == 0) return;
        int n = count + (SetBonuses.Has(SetId.Castanyada, this) ? 4 : 0); // Castanyada
        float offset = Random.Range(0f, 360f);
        for (int i = 0; i < n; i++)
        {
            float a = offset + i * 360f / n;
            Vector2 dir = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
            GameObject prefab = shooting.projectilePrefabs[Random.Range(0, shooting.projectilePrefabs.Length)];
            Projectile p = Projectile.Get(prefab, (Vector2)transform.position + dir * 0.6f, Quaternion.Euler(0f, 0f, a));
            if (p == null) continue;
            p.owner = shooting.transform; // de qui és (en cooperatiu local, els plats i l'àrea del xef que l'ha llançat)
            p.damage += shooting.damage - 1;
            if (panellet == null) panellet = Resources.Load<Sprite>("Projectiles/Panellet");
            p.SetSprite(panellet); // un panellet de debò (Tools/SpriteGen/dish_fx.py)
            p.Launch(dir * shooting.projectileSpeed * 0.8f);
        }
    }
}

// ---------- COCA DE RECAPTE ----------
public class KillBurst : MonoBehaviour
{
    public float chance = 0.3f;
    public static float Chance(int level) { return 0.3f + 0.15f * (level - 1); } // 30%, 45%, 60%, 75%
    public float radius = 1.4f;

    private PlayerShooting shooting;
    private static int depth; // perquè una cadena d'esclats no sigui infinita

    // amb el "domain reload" desactivat, el comptador no es reinicia sol entre partides
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { depth = 0; }

    void Awake() { shooting = GetComponent<PlayerShooting>(); }
    void OnEnable() { Enemy.OnKilled += Killed; }
    void OnDisable() { Enemy.OnKilled -= Killed; }

    void Killed(Enemy dead)
    {
        if (dead == null || depth >= 3) return;
        bool evo = Evo.Has(EvoId.CocaSantJoan, this); // plat estrella: tots esclaten, i més fort
        bool always = SetBonuses.Has(SetId.Revetlla, this) || evo; // Revetlla
        if (!always && Random.value > chance) return;

        float radius = this.radius * DishArea.Of(this) * (evo ? 1.5f : 1f);
        Vector2 pos = dead.transform.position;
        int dmg = shooting != null ? Mathf.Max(1, shooting.damage) : 1;
        Fx.Explosion(pos, radius, 0.6f);
        AudioManager.Play("explosion", 0.35f);

        depth++;
        List<Collider2D> hits = Phys.Circle(pos, radius); // sense crear llistes noves
        try
        {
            for (int i = 0; i < hits.Count; i++)
            {
                Enemy e = hits[i] != null ? hits[i].GetComponentInParent<Enemy>() : null;
                if (e == null || e == dead || e.IsDead) continue;
                DamageKind.Hit(e, dmg, DmgKind.Explosion);
            }
        }
        finally
        {
            Phys.Release(hits);
            depth--; // encara que un cop peti, el comptador no es queda enganxat
        }
    }
}
