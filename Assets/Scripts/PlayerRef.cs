using UnityEngine;
using System.Collections.Generic;

// Accés ràpid als jugadors des de qualsevol script.
// Root/Health/Movement/Shooting/Transform = el jugador 1 (el principal, el de sempre en una partida sola).
// En cooperatiu hi ha fins a 4 jugadors: All, Count, Nearest... serveixen per apuntar al més proper.
public static class PlayerRef
{
    public const int MaxPlayers = 4;

    static GameObject root;
    static PlayerHealth health;
    static PlayerMovement movement;
    static PlayerShooting shooting;
    static readonly List<PlayerHealth> all = new List<PlayerHealth>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { all.Clear(); root = null; health = null; movement = null; shooting = null; }

    // ---------- registre (ho crida PlayerHealth sol) ----------

    public static void Register(PlayerHealth h)
    {
        if (h == null || all.Contains(h)) return;
        all.Add(h);
    }

    public static void Unregister(PlayerHealth h)
    {
        all.Remove(h);
        if (health == h) { health = null; root = null; movement = null; shooting = null; }
    }

    // tots els jugadors de la partida (el primer és el principal)
    public static IReadOnlyList<PlayerHealth> All { get { Prune(); return all; } }
    public static int Count { get { Prune(); return all.Count; } }
    public static bool IsCoop => Count > 1;

    // quants jugadors estan drets (no caiguts)
    public static int StandingCount
    {
        get { Prune(); int n = 0; foreach (PlayerHealth p in all) if (!p.IsDown) n++; return n; }
    }

    // el jugador dret més proper a una posició (si no n'hi ha cap de dret, el més proper encara que sigui a terra)
    public static PlayerHealth NearestHealth(Vector2 pos)
    {
        Prune();
        PlayerHealth best = null, bestDown = null;
        float bd = float.MaxValue, bdd = float.MaxValue;
        foreach (PlayerHealth p in all)
        {
            float d = ((Vector2)p.transform.position - pos).sqrMagnitude;
            if (!p.IsDown) { if (d < bd) { bd = d; best = p; } }
            else if (d < bdd) { bdd = d; bestDown = p; }
        }
        if (best != null) return best;
        if (bestDown != null) return bestDown;
        return Health; // cap registrat: el de sempre
    }

    public static Transform Nearest(Vector2 pos)
    {
        PlayerHealth h = NearestHealth(pos);
        return h != null ? h.transform : null;
    }

    public static PlayerMovement NearestMovement(Vector2 pos)
    {
        PlayerHealth h = NearestHealth(pos);
        return h != null ? h.GetComponent<PlayerMovement>() : null;
    }

    // un jugador dret a l'atzar (per als atacs que trien víctima)
    public static PlayerHealth RandomStanding()
    {
        Prune();
        int n = StandingCount;
        if (n == 0) return Health;
        int k = Random.Range(0, n);
        foreach (PlayerHealth p in all) if (!p.IsDown && k-- == 0) return p;
        return Health;
    }

    // el centre de tots els jugadors drets (per a la càmera i els efectes "al voltant del grup")
    public static Vector2 Center()
    {
        Prune();
        Vector2 sum = Vector2.zero; int n = 0;
        foreach (PlayerHealth p in all) if (!p.IsDown) { sum += (Vector2)p.transform.position; n++; }
        if (n == 0) foreach (PlayerHealth p in all) { sum += (Vector2)p.transform.position; n++; }
        if (n > 0) return sum / n;
        Transform t = Transform;
        return t != null ? (Vector2)t.position : Vector2.zero;
    }

    // si l'objecte és (o penja d') algun jugador, el seu PlayerHealth
    public static PlayerHealth Of(GameObject go)
    {
        if (go == null) return null;
        PlayerHealth h = go.GetComponent<PlayerHealth>();
        if (h == null) h = go.GetComponentInParent<PlayerHealth>();
        return h;
    }

    static void Prune()
    {
        for (int i = all.Count - 1; i >= 0; i--) if (all[i] == null) all.RemoveAt(i);
    }

    // ---------- el jugador principal (jugador 1) ----------

    // l'objecte del jugador principal (el que té l'etiqueta "Player")
    public static GameObject Root
    {
        get
        {
            if (root == null)
            {
                Prune();
                if (all.Count > 0) root = all[0].gameObject;
                if (root == null) root = GameObject.FindGameObjectWithTag("Player");
                if (root == null)
                {
                    PlayerHealth ph = Object.FindAnyObjectByType<PlayerHealth>();
                    if (ph != null) root = ph.gameObject;
                }
            }
            return root;
        }
    }

    public static Transform Transform
    {
        get { GameObject g = Root; return g != null ? g.transform : null; }
    }

    public static PlayerHealth Health
    {
        get { if (health == null) health = Find<PlayerHealth>(); return health; }
    }

    public static PlayerMovement Movement
    {
        get { if (movement == null) movement = Find<PlayerMovement>(); return movement; }
    }

    public static PlayerShooting Shooting
    {
        get { if (shooting == null) shooting = Find<PlayerShooting>(); return shooting; }
    }

    static T Find<T>() where T : Component
    {
        GameObject g = Root;
        T c = g != null ? g.GetComponent<T>() : null;
        if (c == null && all.Count == 0) c = Object.FindAnyObjectByType<T>(); // per si el component no és a l'objecte amb l'etiqueta
        return c;
    }
}
