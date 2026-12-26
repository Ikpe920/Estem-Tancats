using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// =====================================================================
//  PLATS NOUS I PLATS ESTRELLA
// =====================================================================
// Especialitats noves (com les armes de Vampire Survivors): cada una és un component al jugador.
//   Pernil tallat a ganivet  (PlayerShooting.backShots)  ganivets cap enrere
//   Sopa de galets           SoupTrail                   tolls que fan mal
//   Pastís de nata           PieRain                     pastissos que cauen del cel
//   Cava                     CavaPop                     esclat de bombolles al teu voltant
//   Escalivada               Flamethrower                flames davant teu
//   Bombes de la Barceloneta BombDropper                 bombes al terra
//   Fuet                     FuetWhip                    cop de fuet als costats
//   Truita de patates        TortillaThrower             truites que van i tornen
// Complements nous: Regen (RegenHeal), Area (DishArea.Mul) i els altres són números de
// PlayerShooting / PlayerHealth.
//
// PLATS ESTRELLA: una especialitat al nivell màxim + el seu complement (a qualsevol nivell) fan sortir
// una carta daurada que la transforma. Evo.Has(EvoId.X) diu si està activa.

public enum EvoId
{
    None,
    PaellaGegant, Calcotada, OlivesAnxova, Granissat, BunyolsEmporda, MandonguillesGegants,
    CastanyadaEterna, CocaSantJoan, RomescoTarragona, PernilDeGla, EscudellaNadal, PastisCasament,
    CavaCapDAny, EscalivadaCaliu, TracaBombes, FuetVic, TruitaIaia,
    PollastreSafra, BotifarraFestaMajor
}

public static class Evo
{
    public class Def
    {
        public EvoId id;
        public string name, desc;
        public BoonType baseType, partner;
    }

    // els textos expliquen el codi de cada efecte (PlayerShooting, Projectile, DishEffects i aquí sota):
    // si en canvies un número, canvia'l també al text. "o més": hi suma el dany del xef
    public static readonly Def[] All =
    {
        D(EvoId.PaellaGegant, "Paella gegant", "Cada 3 trets, en surten 10 més en cercle, en totes direccions.", BoonType.MultiShot, BoonType.FireRate),
        D(EvoId.Calcotada, "Calçotada", "La meitat de les explosions en provoquen una altra en un dels clients que toquen.", BoonType.Explosive, BoonType.Area),
        D(EvoId.OlivesAnxova, "Olives farcides d'anxova", "Les olives fan el triple de dany, giren un 50% més de pressa i una mica més lluny de tu.", BoonType.Orbit, BoonType.Damage),
        D(EvoId.Granissat, "Granissat", "Els teus trets congelen els clients: es queden quiets 0,8 s.", BoonType.SlowOnHit, BoonType.SlowEnemies),
        D(EvoId.BunyolsEmporda, "Bunyols de l'Empordà", "Els teus trets travessen tots els clients i fan 1 més de dany.", BoonType.Pierce, BoonType.ProjectileSpeed),
        D(EvoId.MandonguillesGegants, "Mandonguilles gegants", "Els teus trets reboten 3 cops més a les parets i són força més grans.", BoonType.Ricochet, BoonType.ProjectileSize),
        D(EvoId.CastanyadaEterna, "Castanyada eterna", "A més de sortir amb el dash, els panellets surten sols cada 2,5 s.", BoonType.DashRing, BoonType.DashCooldown),
        D(EvoId.CocaSantJoan, "Coca de Sant Joan", "Tots els clients que despatxes esclaten, i l'explosió és un 50% més gran.", BoonType.KillBurst, BoonType.Crit),
        D(EvoId.RomescoTarragona, "Romesco de Tarragona", "L'ona també surt sola cada 5 s, sense que t'hagin de tocar.", BoonType.HitWave, BoonType.Invulnerability),
        D(EvoId.PernilDeGla, "Pernil de gla", "Els ganivets surten cap enrere i també cap als dos costats.", BoonType.BackKnives, BoonType.CritDamage),
        D(EvoId.EscudellaNadal, "Escudella de Nadal", "Els tolls de sopa són un 60% més grans i duren 5 s en lloc de 3.", BoonType.Soup, BoonType.Regen),
        D(EvoId.PastisCasament, "Pastís de casament", "Cada vegada cauen 3 pastissos en lloc d'1.", BoonType.PieRain, BoonType.Rerolls),
        D(EvoId.CavaCapDAny, "Cava de Cap d'Any", "Les bombolles surten el doble de sovint i arriben un 50% més lluny.", BoonType.Cava, BoonType.Knockback),
        D(EvoId.EscalivadaCaliu, "Escalivada al caliu", "Les flames arriben un 50% més lluny i són un 60% més amples.", BoonType.Flame, BoonType.MoveSpeed),
        D(EvoId.TracaBombes, "Traca de bombes", "Cada vegada deixes 3 bombes al teu voltant en lloc d'1.", BoonType.Bombs, BoonType.Dodge),
        D(EvoId.FuetVic, "Fuet de Vic", "El fuet pica als dos costats alhora i arriba un 40% més lluny.", BoonType.Whip, BoonType.MaxLives),
        D(EvoId.TruitaIaia, "Truita de la iaia", "Cada vegada llances 3 truites en lloc d'1, i són un 50% més grans.", BoonType.Tortilla, BoonType.MoreChoices),
        D(EvoId.PollastreSafra, "Pollastre al safrà", "El dash deixa foc a terra durant 1,5 s: fa 2 de dany (o més) cada 0,3 s a qui el trepitja.", BoonType.DashDamage, BoonType.ScoreBoost),
        D(EvoId.BotifarraFestaMajor, "Botifarra de festa major", "Quan la Botifarra et cura, una explosió fa 6 de dany (o més) al teu voltant. I et pot curar 1 cop més per onada.", BoonType.HealOnKills, BoonType.FlawlessHeal),
    };

    static Def D(EvoId id, string n, string d, BoonType b, BoonType p) { return new Def { id = id, name = n, desc = d, baseType = b, partner = p }; }

    // cada jugador té els seus plats estrella (cooperatiu local); sense dir de qui, són els del jugador 1
    static readonly HashSet<EvoId>[] active = DishOwner.NewSets<EvoId>();
    public static bool Has(EvoId id) { return active[0].Contains(id); }
    public static bool Has(EvoId id, int player) { return active[DishOwner.Clamp(player)].Contains(id); }
    public static bool Has(EvoId id, Component who) { return Has(id, DishOwner.Index(who)); }
    public static void Activate(EvoId id, int player = 0) { active[DishOwner.Clamp(player)].Add(id); }
    public static void ResetAll() { foreach (HashSet<EvoId> a in active) a.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init()
    {
        ResetAll();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m) { ResetAll(); DishArea.ResetAll(); }
}

// de quin jugador són els plats d'un objecte (cooperatiu local: cadascú té els seus plats)
public static class DishOwner
{
    public static int Clamp(int player) { return Mathf.Clamp(player, 0, PlayerRef.MaxPlayers - 1); }

    public static HashSet<T>[] NewSets<T>()
    {
        HashSet<T>[] sets = new HashSet<T>[PlayerRef.MaxPlayers];
        for (int i = 0; i < sets.Length; i++) sets[i] = new HashSet<T>();
        return sets;
    }

    // 0 = el jugador 1 (també si no se sap, en una partida sola i en línia, on cada ordinador té els seus plats)
    public static int Index(Component who)
    {
        if (who == null || NetGame.Active || PlayerRef.Count <= 1) return 0;
        PlayerHealth h = PlayerRef.Of(who.gameObject);
        return h != null ? Clamp(h.PlayerIndex) : 0;
    }
}

// la mida de les àrees (explosions, olives, ones, tolls...): el Vermut la fa créixer (cada jugador la seva)
public static class DishArea
{
    static readonly float[] muls = { 1f, 1f, 1f, 1f };

    // la del jugador 1
    public static float Mul { get { return muls[0]; } set { muls[0] = value; } }
    public static float Of(int player) { return muls[DishOwner.Clamp(player)]; }
    public static float Of(Component who) { return Of(DishOwner.Index(who)); }
    public static void Add(int player, float v) { muls[DishOwner.Clamp(player)] += v; }
    public static void ResetAll() { for (int i = 0; i < muls.Length; i++) muls[i] = 1f; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init() { ResetAll(); }
}

// una mica d'ajuda per a tots els plats nous
static class DishUtil
{
    public static int Bonus { get { PlayerShooting s = PlayerRef.Shooting; return s != null ? Mathf.Max(0, s.damage - 1) : 0; } }

    // el dany de més del jugador que fa servir el plat (en cooperatiu, cadascú el seu)
    public static int BonusOf(Component who)
    {
        PlayerShooting s = who != null && DishOwner.Index(who) > 0 ? who.GetComponent<PlayerShooting>() : null;
        if (s == null) return Bonus;
        return Mathf.Max(0, s.damage - 1);
    }

    // fa mal a tots els clients d'un cercle; torna quants n'ha tocat
    public static int HitCircle(Vector2 pos, float radius, int damage, float push = 0f, DmgKind kind = DmgKind.None)
    {
        int n = 0;
        List<Collider2D> hits = Phys.Circle(pos, radius); // sense crear llistes noves
        for (int i = 0; i < hits.Count; i++)
        {
            Enemy e = hits[i] != null ? hits[i].GetComponentInParent<Enemy>() : null;
            if (e == null || e.IsDead) continue;
            DamageKind.Hit(e, damage, kind);
            if (push > 0f && !e.IsDead) e.Knockback((Vector2)e.transform.position - pos, push, 0.15f);
            n++;
        }
        Phys.Release(hits);
        return n;
    }

    public static Enemy RandomEnemyNear(Vector2 pos, float range)
    {
        List<Enemy> list = new List<Enemy>();
        foreach (Enemy e in Enemy.All)
            if (e != null && !e.IsDead && Vector2.Distance(e.transform.position, pos) <= range) list.Add(e);
        return list.Count > 0 ? list[Random.Range(0, list.Count)] : null;
    }

    public static Enemy NearestEnemy(Vector2 pos, float range)
    {
        Enemy best = null; float bd = range;
        foreach (Enemy e in Enemy.All)
        {
            if (e == null || e.IsDead) continue;
            float d = Vector2.Distance(e.transform.position, pos);
            if (d < bd) { bd = d; best = e; }
        }
        return best;
    }

    public static bool Active => !PlayerHealth.IsDying && Time.timeScale > 0f;
}

// ---------- POLLASTRE AL SAFRÀ (plat estrella): el dash deixa un rastre de foc ----------
public class DashFireTrail : MonoBehaviour
{
    private PlayerMovement movement;
    private float nextDrop;

    void Awake() { movement = GetComponent<PlayerMovement>(); }

    void Update()
    {
        if (movement == null || !movement.IsDashing || Time.time < nextDrop) return;
        nextDrop = Time.time + 0.06f;
        StartCoroutine(Fire(transform.position));
    }

    IEnumerator Fire(Vector2 pos)
    {
        float radius = 0.7f * DishArea.Of(this);
        SpriteRenderer sr = Draw(pos, radius);
        NetDish.Send(DishFx.FocDash, this, pos, default, radius);
        for (float t = 0f; t < 1.5f; t += 0.3f)
        {
            Animate(sr, pos, radius, t);
            DishUtil.HitCircle(pos, radius, 2 + DishUtil.BonusOf(this), 0f, DmgKind.Fire);
            yield return new WaitForSeconds(0.3f);
        }
        if (sr != null) Destroy(sr.gameObject);
    }

    // el dibuix (en línia també el fan els altres ordinadors: NetDish)
    public static SpriteRenderer Draw(Vector2 pos, float radius) { return HazardFx.MakeCircle(pos, radius, new Color(1f, 0.55f, 0.15f, 0.4f), -2); }
    public static void Animate(SpriteRenderer sr, Vector2 pos, float radius, float t)
    {
        using (NetFx.LocalOnly()) Fx.Flames(pos, radius * 0.6f, 0.4f);
        if (sr != null) sr.color = new Color(1f, 0.55f, 0.15f, 0.4f * (1f - t / 1.5f));
    }
}

// ---------- MEL I MATÓ: cures 1 cor cada tants segons ----------
public class RegenHeal : MonoBehaviour
{
    public float every = 50f;
    private float timer;
    private PlayerHealth health;
    private MelMatoComptador comptador;

    void Awake() { health = GetComponent<PlayerHealth>(); }

    void Update()
    {
        if (health == null) return;
        bool full = health.CurrentLives >= health.maxLives;
        // en pausa o mentre el xef cau, el compte s'espera
        if (DishUtil.Active)
        {
            if (health.IsDown || full) timer = 0f; // a terra no cura
            else timer += Time.deltaTime;
            if (timer >= every)
            {
                timer = 0f;
                health.Heal(1);
                HazardFx.Popup((Vector2)transform.position + Vector2.up * 1.6f, "MEL I MATÓ! +1 cor", new Color(1f, 0.85f, 0.45f), 1.2f);
            }
        }
        if (comptador == null) comptador = MelMatoComptador.Crea(health);
        if (comptador != null) comptador.Mostra(timer, every, full);
    }

    void OnDestroy() { if (comptador != null) Destroy(comptador.gameObject); }
}

// el comptador petit del Mel i mató, a la dreta dels cors: s'omple fins a la propera cura i diu els segons que falten
// ("ple" amb tots els cors). Només el del jugador que té els cors al HUD.
public class MelMatoComptador : MonoBehaviour
{
    const float Mida = 32f;
    private LifeHearts cors;
    private UnityEngine.UI.Image anell;
    private TMPro.TextMeshProUGUI text;
    private int mostrat = int.MinValue;

    public static MelMatoComptador Crea(PlayerHealth health)
    {
        LifeHearts lh = LifeHearts.Actual;
        if (lh == null || lh.playerHealth != health) return null;
        GameObject go = new GameObject("MelMatoComptador", typeof(RectTransform));
        go.transform.SetParent(lh.transform, false);
        MelMatoComptador c = go.AddComponent<MelMatoComptador>();
        c.cors = lh;
        go.AddComponent<CanvasGroup>().alpha = 0.65f; // discret
        c.Cercle("Fons", Mida, new Color(0.1f, 0.07f, 0.05f, 0.7f));
        c.anell = c.Cercle("Mel", Mida - 4f, new Color(0.9f, 0.62f, 0.15f, 1f));
        c.anell.type = UnityEngine.UI.Image.Type.Filled;
        c.anell.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360;
        c.anell.fillOrigin = (int)UnityEngine.UI.Image.Origin360.Top;

        GameObject t = new GameObject("Text", typeof(RectTransform));
        t.transform.SetParent(go.transform, false);
        c.text = t.AddComponent<TMPro.TextMeshProUGUI>();
        if (TMPro.TMP_Settings.defaultFontAsset != null) c.text.font = TMPro.TMP_Settings.defaultFontAsset;
        c.text.fontSize = 16f;
        c.text.alignment = TMPro.TextAlignmentOptions.Center;
        c.text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        c.text.color = Color.white;
        c.text.raycastTarget = false;
        c.text.rectTransform.sizeDelta = new Vector2(Mida, Mida);
        return c;
    }

    UnityEngine.UI.Image Cercle(string nom, float mida, Color color)
    {
        GameObject go = new GameObject(nom, typeof(RectTransform));
        go.transform.SetParent(transform, false);
        UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
        img.sprite = HazardFx.Circle();
        img.color = color;
        img.raycastTarget = false;
        img.rectTransform.sizeDelta = new Vector2(mida, mida);
        return img;
    }

    public void Mostra(float fet, float total, bool ple)
    {
        ((RectTransform)transform).anchoredPosition = cors.DespresDelsCors(Mida);
        anell.fillAmount = ple ? 0f : Mathf.Clamp01(fet / total);
        int n = ple ? -1 : Mathf.CeilToInt(total - fet);
        if (n == mostrat) return; // el text només es refà quan canvia
        mostrat = n;
        text.text = ple ? "ple" : n.ToString();
    }
}

// ---------- SOPA DE GALETS: tolls que fan mal ----------
public class SoupTrail : MonoBehaviour
{
    public int level = 1;
    private float next;

    // els números de cada nivell (les cartes també els fan servir, a DishText)
    public const float Life = 3f;
    public static float Every(int level) { return Mathf.Max(1.8f, 4f - 0.5f * (level - 1)); }
    public static float Radius(int level) { return 1.2f + 0.2f * (level - 1); }
    public static int Damage(int level, int bonus) { return 1 + (level >= 3 ? 1 : 0) + bonus / 2; }

    static Sprite soup;

    void Update()
    {
        if (!DishUtil.Active || Time.time < next) return;
        next = Time.time + Every(level);
        bool evo = Evo.Has(EvoId.EscudellaNadal, this);
        float radius = Radius(level) * DishArea.Of(this) * (evo ? 1.6f : 1f);
        StartCoroutine(Puddle(transform.position, radius, evo ? 5f : Life));
    }

    // el dibuix (en línia també el fan els altres ordinadors: NetDish)
    public static SpriteRenderer Draw(Vector2 pos, float radius)
    {
        if (soup == null) soup = Resources.Load<Sprite>("DishFx/Sopa");
        SpriteRenderer sr = HazardFx.MakeCircle(pos, radius, new Color(0.95f, 0.7f, 0.3f, 0.35f), -2);
        if (soup != null)
        {
            sr.sprite = soup; // el toll de sopa de galets (1 unitat de diàmetre, com el cercle)
            sr.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        }
        return sr;
    }

    public static void Animate(SpriteRenderer sr, Vector2 pos, float radius, float t, float life)
    {
        if (sr != null) sr.color = soup != null ? new Color(1f, 1f, 1f, Mathf.Clamp01((life - t) / 1f) * 0.9f)
                                                : new Color(0.95f, 0.7f, 0.3f, 0.35f * (1f - t / life) + 0.1f);
        if (Random.value < 0.3f) Fx.Ripple(pos + Random.insideUnitCircle * radius * 0.6f, 0.6f, new Color(1f, 0.9f, 0.6f));
        if (Random.value < 0.6f) Fx.Sparkle(pos + Random.insideUnitCircle * radius * 0.8f, new Color(1f, 0.9f, 0.6f));
    }

    IEnumerator Puddle(Vector2 pos, float radius, float life)
    {
        SpriteRenderer sr = Draw(pos, radius);
        NetDish.Send(DishFx.Sopa, this, pos, default, radius, life);
        int dmg = Damage(level, DishUtil.BonusOf(this));
        bool slow = SetBonuses.Has(SetId.SopaPedra, this); // conjunt Sopa de pedra: els tolls frenen
        for (float t = 0f; t < life; t += 0.5f)
        {
            DishUtil.HitCircle(pos, radius, dmg, 0f, DmgKind.Fire);
            if (slow)
            {
                List<Collider2D> hits = Phys.Circle(pos, radius); // sense crear llistes noves
                try
                {
                    for (int i = 0; i < hits.Count; i++)
                    {
                        Enemy e = hits[i] != null ? hits[i].GetComponentInParent<Enemy>() : null;
                        if (e != null && !e.IsDead) e.Slow(0.5f, 0.6f);
                    }
                }
                finally { Phys.Release(hits); }
            }
            Animate(sr, pos, radius, t, life);
            yield return new WaitForSeconds(0.5f);
        }
        if (sr != null) Destroy(sr.gameObject);
    }
}

// ---------- PASTÍS DE NATA: cau del cel sobre un client ----------
public class PieRain : MonoBehaviour
{
    public int level = 1;
    private float next;

    // els números de cada nivell (les cartes també els fan servir, a DishText)
    public static float Every(int level) { return Mathf.Max(1.4f, 3.2f - 0.45f * (level - 1)); }
    public static int Damage(int level, int bonus) { return 3 + level + bonus; }


    void Update()
    {
        if (!DishUtil.Active || Time.time < next) return;
        next = Time.time + Every(level);
        int n = Evo.Has(EvoId.PastisCasament, this) ? 3 : 1;
        for (int i = 0; i < n; i++)
        {
            Enemy target = DishUtil.RandomEnemyNear(transform.position, 10f);
            if (target == null) return;
            StartCoroutine(Drop(target.transform.position));
        }
    }

    static Sprite pie, splat;

    IEnumerator Drop(Vector2 pos)
    {
        float radius = 1.4f * DishArea.Of(this);
        NetDish.Send(DishFx.Pastis, this, pos, default, radius);
        yield return Fall(pos, radius, this);
        AudioManager.Play("table", 0.6f, 1.3f);
        int dmg = Damage(level, DishUtil.BonusOf(this));
        if (SetBonuses.Has(SetId.Berenar, this)) dmg *= 2; // conjunt Berenar: els pastissos fan el doble de mal
        DishUtil.HitCircle(pos, radius, dmg);
    }

    // el dibuix: el pastís que cau, l'esclat i la taca (en línia també el fan els altres ordinadors: NetDish)
    public static IEnumerator Fall(Vector2 pos, float radius, MonoBehaviour host)
    {
        if (pie == null) pie = Resources.Load<Sprite>("DishFx/Pastis");
        if (splat == null) splat = Resources.Load<Sprite>("DishFx/Nata");
        SpriteRenderer shadow = HazardFx.MakeCircle(pos, radius, new Color(0f, 0f, 0f, 0.15f), -2);
        SpriteRenderer falling = null;
        if (pie != null)
        {
            falling = new GameObject("PastisQueCau").AddComponent<SpriteRenderer>();
            falling.sprite = pie;
            falling.sortingOrder = 20;
            falling.transform.localScale = Vector3.one * 1.3f * Mathf.Sqrt(radius / 1.4f);
            Destroy(falling.gameObject, 1f);
        }
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            float k = t / 0.6f;
            if (shadow != null) shadow.color = new Color(0f, 0f, 0f, Mathf.Lerp(0.1f, 0.35f, k));
            if (falling != null) falling.transform.position = pos + Vector2.up * (7f * (1f - k * k) + 0.3f);
            yield return null;
        }
        if (shadow != null) Destroy(shadow.gameObject);
        if (falling != null) Destroy(falling.gameObject);
        if (splat != null) host.StartCoroutine(Splat(pos, radius));
        using (NetFx.LocalOnly()) // cada ordinador ja fa els seus
        {
            Fx.Shockwave(pos, radius * 0.6f, new Color(1f, 0.97f, 0.9f));
            Fx.Sparkles(pos, new Color(1f, 0.95f, 0.9f), 8, radius);
        }
    }

    // la taca de nata que queda a terra i s'esvaeix
    static IEnumerator Splat(Vector2 pos, float radius)
    {
        SpriteRenderer sr = new GameObject("TacaDeNata").AddComponent<SpriteRenderer>();
        sr.sprite = splat;
        sr.sortingOrder = -2;
        sr.transform.position = pos;
        sr.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        sr.transform.localScale = Vector3.one * radius * 1.8f;
        Destroy(sr.gameObject, 2.6f);
        for (float t = 0f; t < 2.5f; t += Time.deltaTime)
        {
            if (sr == null) yield break;
            sr.color = new Color(1f, 1f, 1f, t < 1.5f ? 1f : 1f - (t - 1.5f));
            yield return null;
        }
    }
}

// ---------- CAVA: esclat de bombolles al teu voltant ----------
public class CavaPop : MonoBehaviour
{
    public int level = 1;
    private float next;

    // els números de cada nivell (les cartes també els fan servir, a DishText)
    public static float Every(int level) { return Mathf.Max(2.5f, 6f - 0.8f * (level - 1)); }
    public static int Damage(int level, int bonus) { return 2 + level + bonus; }


    void Update()
    {
        if (!DishUtil.Active || Time.time < next) return;
        bool evo = Evo.Has(EvoId.CavaCapDAny, this);
        next = Time.time + Every(level) * (evo ? 0.5f : 1f);
        float radius = 2.2f * DishArea.Of(this) * (evo ? 1.5f : 1f);
        Vector2 pos = transform.position;
        Show(pos, radius);
        NetDish.Send(DishFx.Cava, this, pos, default, radius);
        AudioManager.Play("pickup", 0.5f, 0.8f);
        int dmg = Damage(level, DishUtil.BonusOf(this));
        if (SetBonuses.Has(SetId.Brindis, this)) dmg *= 2; // conjunt Brindis: les bombolles fan el doble de mal
        DishUtil.HitCircle(pos, radius, dmg, 9f, DmgKind.Explosion);
    }

    // el dibuix (en línia també el fan els altres ordinadors: NetDish)
    public static void Show(Vector2 pos, float radius)
    {
        using (NetFx.LocalOnly()) Fx.Shockwave(pos, radius * 0.55f, new Color(1f, 0.95f, 0.7f));
        for (int i = 0; i < 6; i++) Fx.Sparkle(pos + Random.insideUnitCircle * radius, new Color(1f, 0.97f, 0.8f));
        Fx.Bubbles(pos, radius, 14); // bombolles de cava de debò
    }
}

// ---------- ESCALIVADA: flames davant teu ----------
public class Flamethrower : MonoBehaviour
{
    public int level = 1;
    private float next;

    // els números de cada nivell (les cartes també els fan servir, a DishText)
    public const float Tick = 0.35f;
    public const float NetEvery = 0.12f; // en línia: cada quant es diu als altres cap on apunta
    private float nextNet;
    public static float Range(int level) { return 2.4f + 0.35f * (level - 1); }
    public static int Damage(int level, int bonus) { return 1 + (level - 1) / 2 + bonus / 2; }


    void Update()
    {
        if (!DishUtil.Active) return;
        PlayerShooting s = GetComponent<PlayerShooting>();
        if (s == null) s = PlayerRef.Shooting;
        Vector2 aim = s != null ? s.LastAim : Vector2.right;
        if (aim.sqrMagnitude < 0.01f) aim = Vector2.right;
        aim.Normalize();
        bool evo = Evo.Has(EvoId.EscalivadaCaliu, this);
        float range = Range(level) * DishArea.Of(this) * (evo ? 1.5f : 1f);
        float half = evo ? 32f : 20f;
        Vector2 pos = transform.position;
        using (NetFx.LocalOnly()) Fx.FlameJet(pos, aim, range, half, 0.8f); // el raig de flames, a cada fotograma
        if (Time.time >= nextNet)
        {
            nextNet = Time.time + NetEvery;
            NetDish.Send(DishFx.Flames, this, pos, aim * range, half, 0.8f); // en línia, els altres fan el seu raig
        }

        if (Time.time < next) return;
        next = Time.time + Tick;
        int dmg = Damage(level, DishUtil.BonusOf(this));
        if (SetBonuses.Has(SetId.Barbacoa, this)) dmg *= 2; // conjunt Barbacoa: les flames fan el doble de mal
        List<Collider2D> hits = Phys.Circle(pos, range);
        for (int i = 0; i < hits.Count; i++)
        {
            Enemy e = hits[i] != null ? hits[i].GetComponentInParent<Enemy>() : null;
            if (e == null || e.IsDead) continue;
            Vector2 to = (Vector2)e.transform.position - pos;
            if (Vector2.Angle(aim, to) > half) continue;
            DamageKind.Hit(e, dmg, DmgKind.Fire);
        }
        Phys.Release(hits);
    }
}

// ---------- BOMBES DE LA BARCELONETA: bombes al terra ----------
public class BombDropper : MonoBehaviour
{
    public int level = 1;
    private float next;

    // els números de cada nivell (les cartes també els fan servir, a DishText)
    public const float Fuse = 6f; // si ningú s'hi acosta, esclata sola
    public static float Every(int level) { return Mathf.Max(2f, 5f - 0.8f * (level - 1)); }
    public static int Damage(int level, int bonus) { return 5 + 2 * level + bonus; }

    static Sprite bombSprite;

    void Update()
    {
        if (!DishUtil.Active || Time.time < next) return;
        next = Time.time + Every(level);
        int n = Evo.Has(EvoId.TracaBombes, this) ? 3 : 1;
        for (int i = 0; i < n; i++)
        {
            Vector2 pos = (Vector2)transform.position + (n > 1 ? Random.insideUnitCircle.normalized * 1.4f : Vector2.zero);
            StartCoroutine(Bomb(pos));
        }
    }

    // el dibuix (en línia també el fan els altres ordinadors: NetDish)
    public static SpriteRenderer Draw(Vector2 pos)
    {
        if (bombSprite == null) bombSprite = Resources.Load<Sprite>("DishFx/Bomba");
        SpriteRenderer sr;
        if (bombSprite != null)
        {
            sr = new GameObject("Bomba").AddComponent<SpriteRenderer>();
            sr.sprite = bombSprite;
            sr.transform.position = pos;
            sr.transform.localScale = Vector3.one * 0.8f;
            sr.sortingOrder = 3;
        }
        else sr = HazardFx.MakeCircle(pos, 0.3f, new Color(0.25f, 0.18f, 0.15f, 1f), 3);
        return sr;
    }

    public static void Blink(SpriteRenderer sr, Vector2 pos)
    {
        bool on = Mathf.Repeat(Time.time * 4f, 1f) < 0.5f;
        if (bombSprite != null) sr.color = on ? new Color(1f, 0.6f, 0.55f) : Color.white;
        else sr.color = on ? new Color(0.9f, 0.25f, 0.2f) : new Color(0.25f, 0.18f, 0.15f);
        if (bombSprite != null && Random.value < 0.15f) Fx.Sparkle(pos + new Vector2(0.27f, 0.4f), new Color(1f, 0.85f, 0.3f)); // la metxa
    }

    IEnumerator Bomb(Vector2 pos)
    {
        SpriteRenderer sr = Draw(pos);
        NetDish.Send(DishFx.Bomba, this, pos);
        float radius = 2f * DishArea.Of(this);
        float armedAt = Time.time + 0.6f;
        float dieAt = Time.time + Fuse;
        while (Time.time < dieAt)
        {
            if (sr != null && Time.time > armedAt) Blink(sr, pos);
            if (Time.time > armedAt && DishUtil.NearestEnemy(pos, 1.1f) != null) break;
            yield return null;
        }
        if (sr != null) Destroy(sr.gameObject);
        NetDish.Send(DishFx.Bomba, this, pos, default, 0f, 0f, 1);
        Fx.Explosion(pos, radius, 1.2f);
        AudioManager.Play("explosion", 0.5f);
        DishUtil.HitCircle(pos, radius, Damage(level, DishUtil.BonusOf(this)), 6f, DmgKind.Explosion);
    }
}

// ---------- FUET: cop de fuet als costats ----------
public class FuetWhip : MonoBehaviour
{
    public int level = 1;
    private float next;

    // els números de cada nivell (les cartes també els fan servir, a DishText)
    public static float Every(int level) { return Mathf.Max(0.7f, 1.3f - 0.15f * (level - 1)); }
    public static float Width(int level) { return 3.2f + 0.3f * (level - 1); }
    public static int Damage(int level, int bonus) { return 2 + level + bonus; }

    private float side = 1f;
    private readonly HashSet<Enemy> lashed = new HashSet<Enemy>();

    void Update()
    {
        if (!DishUtil.Active || Time.time < next) return;
        next = Time.time + Every(level);
        bool evo = Evo.Has(EvoId.FuetVic, this);
        if (evo) { Lash(1f); Lash(-1f); }
        else { Lash(side); side = -side; }
    }

    void Lash(float dir)
    {
        bool evo = Evo.Has(EvoId.FuetVic, this);
        float w = Width(level) * DishArea.Of(this) * (evo ? 1.4f : 1f);
        float h = 0.9f * Mathf.Sqrt(DishArea.Of(this));
        Vector2 center = (Vector2)transform.position + new Vector2(dir * (w * 0.5f + 0.3f), 0.1f);
        StartCoroutine(Show(center, w, h, dir));
        NetDish.Send(DishFx.Fuet, this, center, center - (Vector2)transform.position, w, h);
        lashed.Clear(); // un client amb més d'un collider només rep un cop per fuetada
        foreach (Collider2D c in Physics2D.OverlapBoxAll(center, new Vector2(w, h), 0f))
        {
            Enemy e = c.GetComponentInParent<Enemy>();
            if (e == null || e.IsDead || !lashed.Add(e)) continue;
            bool embotits = SetBonuses.Has(SetId.Embotits, this); // conjunt Embotits: el fuet fa el doble de mal i empeny
            e.TakeDamage(Damage(level, DishUtil.BonusOf(this)) * (embotits ? 2 : 1));
            if (embotits && !e.IsDead) e.Knockback(new Vector2(dir, 0f), 7f, 0.12f);
        }
        AudioManager.Play("dash", 0.35f, 1.6f);
    }

    static Sprite[] frames;

    // el cop de fuet de debò (Tools/SpriteGen/dish_fx.py): s'enrotlla, s'estira i peta
    // (en línia també el fan els altres ordinadors: NetDish)
    public static IEnumerator Show(Vector2 center, float w, float h, float dir)
    {
        if (frames == null)
            frames = new[] { Resources.Load<Sprite>("DishFx/Fuet_0"), Resources.Load<Sprite>("DishFx/Fuet_1"), Resources.Load<Sprite>("DishFx/Fuet_2") };
        if (frames[0] == null) yield break;
        GameObject go = new GameObject("CopDeFuet");
        go.transform.position = center;
        go.transform.localScale = new Vector3(w * dir, Mathf.Max(1.2f, h * 2f), 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sortingOrder = 5;
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            if (go == null) yield break;
            int f = Mathf.Min(2, (int)(t / 0.07f));
            sr.sprite = frames[f] != null ? frames[f] : frames[0];
            if (t > 0.21f) sr.color = new Color(1f, 1f, 1f, 1f - (t - 0.21f) / 0.09f);
            yield return null;
        }
        if (go != null) Destroy(go);
        using (NetFx.LocalOnly()) Fx.Hit(center + new Vector2(dir * w * 0.45f, 0f), new Vector2(-dir, 0f), false);
    }
}

// ---------- TRUITA DE PATATES: truites que van i tornen ----------
public class TortillaThrower : MonoBehaviour
{
    public int level = 1;
    private float next;

    // els números de cada nivell (les cartes també els fan servir, a DishText)
    public static float Every(int level) { return Mathf.Max(1.2f, 2.6f - 0.35f * (level - 1)); }
    public static int Damage(int level, int bonus) { return 2 + level + bonus; }

    static Sprite tortilla;

    void Update()
    {
        if (!DishUtil.Active || Time.time < next) return;
        next = Time.time + Every(level);
        PlayerShooting s = GetComponent<PlayerShooting>();
        if (s == null) s = PlayerRef.Shooting;
        if (s == null || s.projectilePrefabs == null || s.projectilePrefabs.Length == 0) return;
        if (tortilla == null) tortilla = Resources.Load<Sprite>("Projectiles/Truita");

        Enemy target = DishUtil.NearestEnemy(transform.position, 12f);
        Vector2 dir = target != null ? ((Vector2)target.transform.position - (Vector2)transform.position).normalized : s.LastAim.normalized;
        if (dir.sqrMagnitude < 0.01f) dir = Vector2.right;
        bool evo = Evo.Has(EvoId.TruitaIaia, this);
        int n = evo ? 3 : 1;
        for (int i = 0; i < n; i++)
        {
            float a = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + (i - (n - 1) / 2f) * 25f;
            Vector2 d = new Vector2(Mathf.Cos(a * Mathf.Deg2Rad), Mathf.Sin(a * Mathf.Deg2Rad));
            Projectile p = Projectile.Get(s.projectilePrefabs[0], (Vector2)transform.position + d * 0.6f, Quaternion.identity);
            if (p == null) continue;
            p.damage = Damage(level, DishUtil.BonusOf(this));
            p.boomerang = true;
            p.owner = transform; // torna al xef que l'ha llançada (en cooperatiu, no sempre el jugador 1)
            p.SetSprite(tortilla);
            if (evo) p.transform.localScale *= 1.5f;
            p.Launch(d * s.projectileSpeed * 0.9f);
        }
    }
}
