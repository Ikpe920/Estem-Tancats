using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

// =====================================================================
//  ELS TEXTOS DELS PLATS: els números exactes del que fa cada plat
// =====================================================================
// Cada plat té dues parts:
//  - l'explicació (Boon.description, a BoonManager.DefaultDishes): què passa i quan, en català planer.
//  - les xifres (Xifres, aquí): el que val el nivell que agafes, "Dany: 3 → 4".
// Les fan servir la carta (BoonManager.DescribeBoon, amb els valors de debò del jugador) i el Receptari
// (Receptari, amb els d'un xef que comença). Els números surten del codi que els aplica; on no es pot, ho diu el comentari.
//
// Mateixes paraules per al mateix a tot arreu: trets, dany, clients, dash, ona, esclatar, despatxar.
public static class DishText
{
    // ---------- L'ESTAT DEL JUGADOR ----------
    public class Estat
    {
        // els valors d'El Xef en començar (els de l'escena Game)
        public int damage = 1, extraShots, pierce, bounces, maxLives = 3, dashDamage, olives, panellets;
        public int killsPerHeal, flawlessHeal, options = 3, rerolls = 1;
        public float fireRate = 0.3f, moveSpeed = 5f, invulnerability = 1.2f, dashCooldown = 1f, projectileSpeed = 12f;
        public float sideShot = 0.7f, explosionRadius, slowFactor = 1f, slowDuration, crit, critMul = 2f, projectileScale = 1f, knockback;
        public float fireMul = 1f, dodge, area = 1f, magnet = 1f;
        public int player;        // de qui són els conjunts
        public bool enJoc;        // a la partida: avisa si ara el plat no et serviria
        public bool teFoc;        // té alguna font de foc (per al Safrà)
        public bool pizzes;       // el Pizzer: els seus trets ja travessen, i no reboten
        public bool convidat;     // en línia, a l'ordinador d'un convidat (els clients els mou l'amfitrió)
    }

    // ---------- FORMAT ----------
    const string Tinta = "#9C2F10"; // el color dels números, sobre el paper de la carta
    const string TintaFosc = "#FFCC4D"; // i sobre el fons fosc del Receptari
    const char Nb = '\u00A0'; // espai que no parteix la línia

    static string F(float v) { return v.ToString("0.##", CultureInfo.InvariantCulture).Replace('.', ','); }
    static string N(string s) { return "<color=" + Tinta + "><b>" + s.Replace(' ', Nb) + "</b></color>"; }
    static string Pas(string a, string b) { return N(a == null || a == b ? b : a + " → " + b); } // "3 → 4", o només "4" si és nou
    static string Pct(float v) { return Mathf.RoundToInt(v * 100f) + "%"; }
    static string Canvi(float ratio) { int p = Mathf.RoundToInt((ratio - 1f) * 100f); return p < 0 ? "-" + -p + "%" : "+" + p + "%"; } // "+12%"
    static string Mes(float ratio, string adjectiu) { return "un " + N(Mathf.RoundToInt((ratio - 1f) * 100f) + "%") + " més " + adjectiu; }
    static string Cors(int n) { return n == 1 ? " cor" : " cors"; }

    // rendiment decreixent: cada repetició val un 20% menys que l'anterior (BoonManager.ApplyEffect)
    public const float Decreixent = 0.8f;
    public static bool Decreix(BoonType type)
    {
        switch (type)
        {
            case BoonType.FireRate: case BoonType.Crit: case BoonType.Explosive: case BoonType.ProjectileSpeed:
            case BoonType.CritDamage: case BoonType.Area: case BoonType.ProjectileSize: case BoonType.Knockback:
                return true;
        }
        return false;
    }

    // el que dona cada nivell que s'agafa ara; 'fets' = quantes vegades ja s'ha aplicat aquest efecte
    public static float[] Quantitats(BoonType type, float primer, float seguents, int abans, int nivells, int fets)
    {
        float[] q = new float[nivells];
        for (int i = 0; i < nivells; i++)
            q[i] = (abans + i == 0 || seguents == 0f ? primer : seguents) * (Decreix(type) ? Mathf.Pow(Decreixent, fets + i) : 1f);
        return q;
    }

    // ---------- LES XIFRES D'UN PLAT ----------
    // q: el que suma cada nivell; abans: el nivell que ja tens (0 = nou); després: el que tindràs
    public static string Xifres(BoonType type, float[] q, int abans, int despres, Estat s)
    {
        float sum = 0f;
        int isum = 0;
        foreach (float a in q) { sum += a; isum += Mathf.RoundToInt(a); }
        bool nou = abans == 0;
        int n0 = Mathf.Max(1, abans);          // el nivell amb què es compara la mida
        int bonus = Mathf.Max(0, s.damage - 1); // el dany de més del xef, que molts plats sumen al seu
        var l = new List<string>();

        switch (type)
        {
            case BoonType.Damage:
                l.Add("Dany per tret: " + Pas("" + s.damage, "" + Mathf.Max(1, s.damage + isum)));
                break;

            case BoonType.FireRate:
            {
                float f = s.fireRate;
                foreach (float a in q) f = Mathf.Clamp(f * (1f - a), 0.07f, 1.5f);
                l.Add("Trets per segon: " + Pas(F1(1f / s.fireRate), F1(1f / f)));
                break;
            }

            case BoonType.MoveSpeed:
                l.Add("Velocitat en caminar: " + N(Canvi(Mathf.Max(2f, s.moveSpeed + sum) / s.moveSpeed)));
                break;

            case BoonType.MaxLives:
                if (s.maxLives >= PlayerHealth.MaxLivesCap) l.Add("Ja tens els " + N("" + PlayerHealth.MaxLivesCap) + " cors màxims: només en recuperes un.");
                else l.Add("Cors màxims: " + Pas("" + s.maxLives, "" + Mathf.Min(PlayerHealth.MaxLivesCap, s.maxLives + isum)));
                break;

            case BoonType.Heal:
                l.Add("Recuperes " + N(isum + Cors(isum)));
                break;

            case BoonType.Invulnerability:
                l.Add("Protecció després d'un cop: " + Pas(F(s.invulnerability), F(Mathf.Max(0.4f, s.invulnerability + sum)) + " s"));
                break;

            case BoonType.DashCooldown:
                l.Add("Recàrrega del dash: " + Pas(F(s.dashCooldown), F(Mathf.Max(0.15f, s.dashCooldown - sum)) + " s"));
                break;

            case BoonType.Score:
                l.Add(N("+" + isum) + " punts");
                break;

            case BoonType.ScoreBoost: // el safrà
                l.Add("Dany de foc: " + Pas(s.fireMul > 1.001f ? Canvi(s.fireMul) : null, Canvi(s.fireMul + sum)));
                if (s.enJoc && !s.teFoc) l.Add("Ara no tens res que faci foc.");
                break;

            case BoonType.SlowEnemies:
            {
                float m = 1f;
                foreach (float a in q) m *= 1f - a;
                l.Add("Velocitat dels clients: " + N(Canvi(m)));
                if (s.convidat) l.Add("En línia només funciona si ets l'amfitrió.");
                break;
            }

            case BoonType.MultiShot:
            {
                int t0 = 1 + s.extraShots, t1 = 1 + Mathf.Min(PlayerShooting.MaxExtraShots, s.extraShots + isum);
                bool ple = SetBonuses.Has(SetId.FullFan, s.player);
                l.Add("Trets alhora: " + Pas("" + t0, "" + t1) + (t0 == t1 ? " (ja és el màxim)" : ""));
                l.Add("Dany dels costats: " + N(Pct(PlayerShooting.SideShare(t1, s.sideShot, ple))));
                break;
            }

            case BoonType.Pierce:
                if (s.pizzes) l.Add("Les teves pizzes ja els travessen tots.");
                else l.Add("Clients que toca cada tret: " + Pas("" + (1 + s.pierce), "" + (1 + s.pierce + isum)));
                break;

            case BoonType.Explosive:
            {
                float r0 = s.explosionRadius > 0f ? s.explosionRadius : q[0], r1 = s.explosionRadius + sum;
                l.Add("Dany als del voltant: " + N("" + s.damage));
                if (r1 > r0 + 0.001f) l.Add("Explosió " + Mes(r1 / r0, "gran"));
                if (s.enJoc && s.extraShots > 0) l.Add("Del ventall, només explota el tret del mig.");
                break;
            }

            case BoonType.SlowOnHit:
            {
                // com BoonManager.ApplyEffect: 2 s, i 1 s més cada nivell
                float f = s.slowFactor, d = s.slowDuration;
                foreach (float a in q) { f = Mathf.Max(0.3f, f * (1f - a)); d = d <= 0f ? 2f : d + 1f; }
                bool te = s.slowDuration > 0f;
                l.Add("Velocitat que perden: " + Pas(te ? Pct(1f - s.slowFactor) : null, Pct(1f - f)));
                l.Add("Durada: " + Pas(te ? F(s.slowDuration) : null, F(d) + " s"));
                break;
            }

            case BoonType.DashDamage:
                l.Add("Dany del dash: " + Pas(s.dashDamage > 0 ? "" + s.dashDamage : null, "" + (s.dashDamage + isum)));
                break;

            case BoonType.HealOnKills:
            {
                int k = s.killsPerHeal;
                foreach (float a in q) k = BoonManager.NextKillsPerHeal(k, a);
                int m0 = BoonManager.HealsPerWave(abans), m1 = BoonManager.HealsPerWave(despres);
                l.Add("Recuperes 1 cor cada " + Pas(s.killsPerHeal > 0 ? "" + s.killsPerHeal : null, k + " clients"));
                l.Add("Com a molt, " + Pas(nou || m0 == m1 ? null : "" + m0, m1 + Cors(m1)) + " per onada");
                break;
            }

            case BoonType.MoreChoices:
            {
                int o = Mathf.Min(5, s.options + isum);
                l.Add("Cartes per triar: " + Pas("" + s.options, "" + o) + (o == s.options ? " (ja és el màxim)" : ""));
                break;
            }

            case BoonType.ProjectileSpeed:
                l.Add("Velocitat dels trets: " + N(Canvi((s.projectileSpeed + sum) / s.projectileSpeed)));
                break;

            case BoonType.Crit:
                l.Add("Probabilitat: " + Pas(Pct(s.crit), Pct(Mathf.Min(0.75f, s.crit + sum))));
                l.Add("Dany d'un crític: " + N("×" + F(s.critMul)));
                break;

            case BoonType.FlawlessHeal:
            {
                int c = s.flawlessHeal + isum;
                l.Add("Recuperes " + Pas(s.flawlessHeal > 0 ? "" + s.flawlessHeal : null, c + Cors(c)));
                break;
            }

            case BoonType.Ricochet:
                if (s.pizzes) l.Add("Les teves pizzes no reboten: tornen a la mà.");
                else l.Add("Rebots de cada tret: " + Pas("" + s.bounces, "" + (s.bounces + isum)));
                break;

            case BoonType.Orbit:
                l.Add("Olives: " + Pas(s.olives > 0 ? "" + s.olives : null, "" + (s.olives + isum)));
                l.Add("Dany de cada toc: " + N("" + OrbitingOlives.Damage1 * Doble(SetId.SpicyOlives, s)));
                break;

            case BoonType.HitWave:
                l.Add("Dany: " + Pas(nou ? null : "" + OnaDany(abans), "" + OnaDany(despres)));
                if (despres > n0) l.Add("Ona " + Mes(OnaRadi(despres) / OnaRadi(n0), "gran"));
                break;

            case BoonType.DashRing:
            {
                int c = s.panellets;
                foreach (float a in q) c += BoonManager.PanelletsPerLevel(c, a);
                l.Add("Panellets: " + Pas(s.panellets > 0 ? "" + s.panellets : null, "" + c));
                l.Add("Dany de cadascun: " + N("" + s.damage));
                break;
            }

            case BoonType.KillBurst:
                l.Add("Probabilitat: " + Pas(nou ? null : Pct(KillBurst.Chance(abans)), Pct(KillBurst.Chance(despres))));
                l.Add("Dany: " + N("" + Mathf.Max(1, s.damage)));
                break;

            // ---- complements ----
            case BoonType.CritDamage:
                l.Add("Dany d'un crític: " + Pas("×" + F(s.critMul), "×" + F(s.critMul + sum)));
                if (s.enJoc && s.crit <= 0f) l.Add("Ara no fas crítics: primer et cal la Ratafia.");
                break;
            case BoonType.Regen:
                l.Add("Recuperes 1 cor cada " + Pas(nou ? null : F(BoonManager.RegenEvery(q[0], abans)), F(BoonManager.RegenEvery(q[0], despres)) + " s"));
                break;
            case BoonType.Dodge:
                l.Add("Probabilitat: " + Pas(Pct(s.dodge), Pct(Mathf.Min(0.4f, s.dodge + sum))));
                break;
            case BoonType.Area:
                l.Add("Mida: " + Pas(s.area > 1.001f ? Canvi(s.area) : null, Canvi(s.area + sum)));
                break;
            case BoonType.ProjectileSize:
                l.Add("Mida dels trets: " + Pas(s.projectileScale > 1.001f ? Canvi(s.projectileScale) : null, Canvi(s.projectileScale + sum)));
                break;
            case BoonType.Knockback:
            {
                float k0 = s.knockback > 0f ? s.knockback : q[0], k1 = s.knockback + sum;
                if (k1 > k0 + 0.001f) l.Add("Empenta " + Mes(k1 / k0, "forta"));
                break;
            }
            case BoonType.Rerolls:
                l.Add("Canvis de cartes: " + Pas("" + s.rerolls, "" + (s.rerolls + isum)));
                break;
            case BoonType.Magnet:
                l.Add("Distància: " + Pas(s.magnet > 1.001f ? Canvi(s.magnet) : null, Canvi(s.magnet + sum)));
                break;

            // ---- especialitats que van soles ----
            case BoonType.BackKnives:
            {
                int mes = SetBonuses.Has(SetId.PicaPica, s.player) ? 1 : 0;
                l.Add("Ganivets: " + Pas(nou ? null : "" + (abans + mes), "" + (despres + mes)));
                l.Add("Dany de cadascun: " + N("" + s.damage));
                break;
            }
            case BoonType.Soup:
                l.Add(Cada("Un toll", nou, SoupTrail.Every(n0), SoupTrail.Every(despres)));
                l.Add(Dany(nou, SoupTrail.Damage(n0, bonus), SoupTrail.Damage(despres, bonus), 1) + " cada mig segon"); // SoupTrail.Puddle: cada 0,5 s
                if (despres > n0) l.Add("Toll " + Mes(SoupTrail.Radius(despres) / SoupTrail.Radius(n0), "gran"));
                break;
            case BoonType.PieRain:
                l.Add(Cada("Un pastís", nou, PieRain.Every(n0), PieRain.Every(despres)));
                l.Add(Dany(nou, PieRain.Damage(n0, bonus), PieRain.Damage(despres, bonus), Doble(SetId.Berenar, s)));
                break;
            case BoonType.Cava:
                l.Add(Cada("Un esclat", nou, CavaPop.Every(n0), CavaPop.Every(despres)));
                l.Add(Dany(nou, CavaPop.Damage(n0, bonus), CavaPop.Damage(despres, bonus), Doble(SetId.Brindis, s)));
                break;
            case BoonType.Flame:
                l.Add(Dany(nou, Flamethrower.Damage(n0, bonus), Flamethrower.Damage(despres, bonus), Doble(SetId.Barbacoa, s))
                    + ", unes " + Mathf.RoundToInt(1f / Flamethrower.Tick) + " vegades per segon");
                if (despres > n0) l.Add("Flames " + Mes(Flamethrower.Range(despres) / Flamethrower.Range(n0), "llargues"));
                break;
            case BoonType.Bombs:
                l.Add(Cada("Una bomba", nou, BombDropper.Every(n0), BombDropper.Every(despres)));
                l.Add(Dany(nou, BombDropper.Damage(n0, bonus), BombDropper.Damage(despres, bonus), 1));
                break;
            case BoonType.Whip:
                l.Add(Cada("Un cop", nou, FuetWhip.Every(n0), FuetWhip.Every(despres)));
                l.Add(Dany(nou, FuetWhip.Damage(n0, bonus), FuetWhip.Damage(despres, bonus), Doble(SetId.Embotits, s)));
                if (despres > n0) l.Add("Fuet " + Mes(FuetWhip.Width(despres) / FuetWhip.Width(n0), "llarg"));
                break;
            case BoonType.Tortilla:
                l.Add(Cada("Una truita", nou, TortillaThrower.Every(n0), TortillaThrower.Every(despres)));
                l.Add(Dany(nou, TortillaThrower.Damage(n0, bonus), TortillaThrower.Damage(despres, bonus), 1));
                break;
        }
        return string.Join("\n", l);
    }

    static string F1(float v) { return v.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ','); }
    static int Doble(SetId set, Estat s) { return SetBonuses.Has(set, s.player) ? 2 : 1; }
    static string Cada(string que, bool nou, float abans, float ara) { return que + " cada " + Pas(nou ? null : F(abans), F(ara) + " s"); }
    static string Dany(bool nou, int abans, int ara, int mul) { return "Dany: " + Pas(nou ? null : "" + abans * mul, "" + ara * mul); }

    // el Romesco: cada nivell suma (BoonManager.ApplyEffect)
    static int OnaDany(int level) { return RomescoWave.Damage1 + RomescoWave.DamageStep * (level - 1); }
    static float OnaRadi(int level) { return RomescoWave.Radius1 + RomescoWave.RadiusStep * (level - 1); }

    // ---------- PER AL RECEPTARI ----------
    // l'explicació i el que fan el primer nivell i el màxim, amb els valors d'un xef que comença
    public static string Receptari(Boon b)
    {
        string t = b.description;
        string primer = Nivells(b, 1), maxim = b.maxStacks > 1 ? Nivells(b, b.maxStacks) : "";
        if (primer.Length > 0) t += "\n\nNivell 1: " + primer;
        if (maxim.Length > 0) t += (primer.Length > 0 ? "\n" : "\n\n") + "Nivell " + b.maxStacks + ": " + maxim;
        return t.Replace(Tinta, TintaFosc);
    }

    static string Nivells(Boon b, int nivells)
    {
        Estat s = new Estat();
        string x = Xifres(b.type, Quantitats(b.type, b.amount, b.levelAmount, 0, nivells, 0), 0, nivells, s);
        if (b.type2 != BoonType.None) x += "\n" + Xifres(b.type2, Quantitats(b.type2, b.amount2, 0f, 0, nivells, 0), 0, nivells, s);
        // "un 65% més gran": al Receptari, sempre comparat amb el primer nivell
        if (nivells > 1) x = Regex.Replace(x, "( més (gran|forta|llarg|llargues))(?=\n|$)", "$1 que al nivell 1");
        return x.Replace("\n", " · ");
    }

    // ---------- AVISOS DEL JOC ----------
    // parteix un text llarg en línies curtes (els avisos que surten sobre el xef no salten de línia sols)
    public static string Linies(string text, int maxim)
    {
        StringBuilder sb = new StringBuilder();
        int n = 0;
        foreach (string p in text.Split(' '))
        {
            if (n > 0 && n + 1 + p.Length > maxim) { sb.Append('\n'); n = 0; }
            else if (n > 0) { sb.Append(' '); n++; }
            sb.Append(p);
            n += p.Length;
        }
        return sb.ToString();
    }
}
