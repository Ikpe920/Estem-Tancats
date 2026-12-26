using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// PLATS DE CONJUNT
// Quan tens dos plats que fan parella, s'activa un bonus propi que cap dels dos té per separat.
// Les parelles són les mateixes que ja fan sortir més el plat company al sorteig (Synergies del BoonManager).
// Per afegir un conjunt nou: una entrada a All, i consulta SetBonuses.Has(SetId.X) allà on calgui l'efecte.

public enum SetId
{
    FrostBlast,   // Calçots + Sorbet: les explosions deixen una zona gelada
    Shockwave,    // Calçots + Paella: les explosions empenyen els clients
    FullFan,      // Cafè + Paella: el ventall fa tot el dany
    DashRefund,   // Pollastre + Xurros: cremar amb el dash recarrega el dash
    Carajillo,    // Ratafia + Cafè: un crític et deixa tornar a disparar de seguida
    CritBlast,    // Ratafia + Calçots: les explosions crítiques són més grans
    Dart,         // Pa amb tomàquet + Bunyols: travessen 1 client més
    Aftermeal,    // Botifarra + Cafè: en curar-te per clients, tret ràpid
    BounceDamage, // Mandonguilles + Bunyols: cada rebot fa el tret +1 de dany
    SpicyOlives,  // Olives + Pollastre: les olives fan el doble de mal
    Castanyada,   // Panellets + Xurros: el dash llença 4 panellets més
    Revenge,      // Romesco + Croquetes: l'ona és el doble de gran
    Revetlla,     // Coca + Calçots: els clients sempre esclaten
    PicaPica,     // Pernil + Paella: un ganivet més cap enrere
    SopaPedra,    // Sopa + Bombes: els tolls frenen els clients
    Brindis,      // Cava + Ratafia: les bombolles fan el doble de mal
    Barbacoa,     // Escalivada + Pollastre: les flames fan el doble de mal
    Berenar,      // Pastís + Truita: els pastissos fan el doble de mal
    Embotits      // Fuet + Pernil: el fuet fa el doble de mal i empeny
}

public class SetBonus
{
    public SetId id;
    public string name;     // el nom del conjunt
    public string effect;   // què fa (curt: surt en un avís al joc)
    public BoonType a;      // un dels dos tipus de plat
    public BoonType b;      // l'altre

    public SetBonus(SetId id, string name, string effect, BoonType a, BoonType b)
    {
        this.id = id;
        this.name = name;
        this.effect = effect;
        this.a = a;
        this.b = b;
    }
}

public static class SetBonuses
{
    // ---------- CONJUNTS CONTRARIS: no es poden tenir alhora ----------
    // Una explosió que glaça (Calçots gelats) no té sentit amb les explosions de foc: els Calçots gelats no
    // conviuen amb la Revetlla, la Calçotada crítica ni la Traca. El picant sí que hi pot anar (Dash picant,
    // Aperitiu picant, Barbacoa...). El primer conjunt que completes guanya.
    static readonly SetId[] Gel = { SetId.FrostBlast };
    static readonly SetId[] Foc = { SetId.Revetlla, SetId.CritBlast, SetId.Shockwave };

    public static SetId[] ConflictsOf(SetId id)
    {
        if (System.Array.IndexOf(Gel, id) >= 0) return Foc;
        if (System.Array.IndexOf(Foc, id) >= 0) return Gel;
        return new SetId[0];
    }

    // algun conjunt ja actiu és contrari a aquest?
    public static SetBonus BlockedBy(SetId id, int player = 0)
    {
        foreach (SetId c in ConflictsOf(id))
            if (Has(c, player))
                foreach (SetBonus s in All) if (s.id == c) return s;
        return null;
    }

    // els números dels textos són els del codi de cada efecte (busca SetBonuses.Has(SetId.X)): si en canvies un, canvia l'altre
    public static readonly SetBonus[] All =
    {
        new SetBonus(SetId.FrostBlast, "Calçots gelats", "Les explosions deixen gel a terra 3 s: qui el trepitja va més a poc a poc", BoonType.Explosive, BoonType.SlowOnHit),
        new SetBonus(SetId.Shockwave, "Traca", "Les explosions també empenyen els clients", BoonType.Explosive, BoonType.MultiShot),
        new SetBonus(SetId.FullFan, "Paella exprés", "Els trets dels costats del ventall fan un 60% més de dany", BoonType.FireRate, BoonType.MultiShot),
        new SetBonus(SetId.DashRefund, "Dash picant", "Per cada client que toques amb el dash, el recuperes 0,4 s abans", BoonType.DashDamage, BoonType.DashCooldown),
        new SetBonus(SetId.Carajillo, "Cigaló", "Després d'un crític, el tret següent surt gairebé a l'instant", BoonType.Crit, BoonType.FireRate),
        new SetBonus(SetId.CritBlast, "Calçotada crítica", "Si explota un tret crític, l'explosió és un 60% més gran", BoonType.Crit, BoonType.Explosive),
        new SetBonus(SetId.Dart, "Bunyols exprés", "Cada tret travessa 1 client més", BoonType.ProjectileSpeed, BoonType.Pierce),
        new SetBonus(SetId.Aftermeal, "Sobretaula", "Quan la Botifarra et cura, dispares un 40% més ràpid durant 4 s", BoonType.HealOnKills, BoonType.FireRate),
        new SetBonus(SetId.BounceDamage, "Mandonguilles amb sípia", "Cada cop que un tret rebota, fa 1 més de dany", BoonType.Ricochet, BoonType.Pierce),
        new SetBonus(SetId.SpicyOlives, "Aperitiu picant", "Les olives fan el doble de dany", BoonType.Orbit, BoonType.DashDamage),
        new SetBonus(SetId.Castanyada, "Castanyada", "Cada dash llança 4 panellets més", BoonType.DashRing, BoonType.DashCooldown),
        new SetBonus(SetId.Revenge, "Salsa de revenja", "L'ona del Romesco arriba el doble de lluny", BoonType.HitWave, BoonType.Invulnerability),
        new SetBonus(SetId.Revetlla, "Revetlla", "Tots els clients que despatxes esclaten, no només alguns", BoonType.KillBurst, BoonType.Explosive),
        new SetBonus(SetId.PicaPica, "Pica-pica", "Cada tret llança un ganivet més cap enrere", BoonType.BackKnives, BoonType.MultiShot),
        new SetBonus(SetId.SopaPedra, "Sopa de pedra", "Els clients que trepitgen la sopa van a la meitat de velocitat", BoonType.Soup, BoonType.Bombs),
        new SetBonus(SetId.Brindis, "Brindis", "Les bombolles del Cava fan el doble de dany", BoonType.Cava, BoonType.Crit),
        new SetBonus(SetId.Barbacoa, "Barbacoa", "Les flames de l'Escalivada fan el doble de dany", BoonType.Flame, BoonType.DashDamage),
        new SetBonus(SetId.Berenar, "Berenar", "Els pastissos fan el doble de dany", BoonType.PieRain, BoonType.Tortilla),
        new SetBonus(SetId.Embotits, "Embotits", "El fuet fa el doble de dany i empeny els clients", BoonType.Whip, BoonType.BackKnives),
    };

    // cada jugador té els seus conjunts (cooperatiu local); sense dir de qui, són els del jugador 1
    static readonly HashSet<SetId>[] active = DishOwner.NewSets<SetId>();

    public static bool Has(SetId id) { return active[0].Contains(id); }
    public static bool Has(SetId id, int player) { return active[DishOwner.Clamp(player)].Contains(id); }
    public static bool Has(SetId id, Component who) { return Has(id, DishOwner.Index(who)); }
    public static void Activate(SetId id, int player = 0) { active[DishOwner.Clamp(player)].Add(id); }
    public static void ResetAll() { foreach (HashSet<SetId> a in active) a.Clear(); }

    public static SetBonus Get(SetId id)
    {
        foreach (SetBonus s in All)
            if (s.id == id) return s;
        return null;
    }

    // els conjunts actius no s'arrosseguen entre partides
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        ResetAll();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ResetAll();
    }
}

// zona gelada que deixen els Calçots gelats: frena els clients que hi trepitgen
public class FrostZone : MonoBehaviour
{
    private float radius;
    private float slowFactor;
    private float duration;
    private float born;
    private float nextTick;
    private SpriteRenderer sr;
    private Color baseColor = new Color(0.55f, 0.85f, 1f, 0.38f);
    private bool visualOnly; // només es veu (la còpia de l'habilitat d'un altre jugador en línia): no frena ningú

    public static void Spawn(Vector2 pos, float radius, float slowFactor, float duration, bool visualOnly = false)
    {
        GameObject go = new GameObject("ZonaGelada");
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * radius * 2f;

        FrostZone z = go.AddComponent<FrostZone>();
        z.radius = radius;
        z.slowFactor = slowFactor;
        z.duration = duration;
        z.born = Time.time;
        z.visualOnly = visualOnly;

        z.sr = go.AddComponent<SpriteRenderer>();
        z.sr.sprite = Fx.FrostGround(); // terra glaçat amb esquerdes
        z.baseColor = new Color(1f, 1f, 1f, 0.85f);
        z.sr.color = z.baseColor;
        NetDish.Send(DishFx.Gel, null, pos, default, radius, duration); // en línia: els altres també la veuen
        using (NetFx.LocalOnly()) Fx.FrostBurst(pos, radius * 0.6f);
        z.sr.sortingOrder = -2;
    }

    void Update()
    {
        float k = (Time.time - born) / Mathf.Max(0.1f, duration);
        if (k >= 1f) { Destroy(gameObject); return; }

        // es veu clara i s'esvaeix al final
        if (sr != null)
        {
            float fade = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f;
            Color c = baseColor;
            c.a = baseColor.a * fade;
            sr.color = c;
        }

        if (Time.time < nextTick) return;
        nextTick = Time.time + 0.15f;
        if (Random.value < 0.6f) Fx.Sparkle((Vector2)transform.position + Random.insideUnitCircle * radius * 0.9f, new Color(0.8f, 0.95f, 1f)); // lluentons de gel
        if (visualOnly) return;

        List<Collider2D> hits = Phys.Circle(transform.position, radius); // sense crear llistes noves
        try
        {
            for (int i = 0; i < hits.Count; i++)
            {
                Collider2D h = hits[i];
                if (h == null) continue;
                Enemy e = h.GetComponent<Enemy>();
                if (e == null) e = h.GetComponentInParent<Enemy>();
                if (e != null) e.Slow(slowFactor, 0.4f);
            }
        }
        finally { Phys.Release(hits); }
    }
}
