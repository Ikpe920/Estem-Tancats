using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  LES PROVES DELS CAPS: a cada ronda, després dels atacs, un minijoc propi de cada cap
// =====================================================================
// - Superar-la deixa el cap marejat 3 s i rebent ×2,5 de mal: és el moment d'atacar.
// - Fallar-la costa un cor per errada i, com a molt, 2 cors per jugador en tota la prova (càstig inclòs).
// - Mentre dura, els perills de la sala esperen i els ajudants del cap miren quiets i no fan mal.
// - Només quan el cap lluita sol: ni al menú Infernal (dos caps alhora) ni amb el Fantasma.
// - Tot corre a l'amfitrió; als convidats els arriben objectes seguits (NetWorld) i efectes reenviats.

// els números de cada prova ('fast': la Crítica de la tele les fa un 15% més ràpides)
public static class ProvaXifres
{
    public const float VidaCap = 1.5f;       // la vida dels caps amb prova, respecte d'abans
    public const float Quantitat = 0.67f;    // quantes bales, cercles i ajudants treuen
    public const float Pauses = 1.25f;       // les pauses llargues entre atacs
    public const float Marejat = 3f, MalMarejat = 2.5f, Respir = 1.5f;
    public const int CorsMax = 2;            // el màxim que pot costar una prova a cada jugador
    public const float Tele = 1.15f;

    // 1. LA CRÍTICA ESCRITA: plats daurats per trepitjar
    public const float PlatsLluny = 4f, PlatRadi = 1.1f;
    public static int Plats(bool p2) { return p2 ? 4 : 3; }
    public static float PlatsTemps(bool p2, float fast) { return (p2 ? 6.5f : 7f) / fast; }

    // 2. DE CAP A LA PARET: la direcció queda fixada 'CarregaFixa' segons abans de sortir
    public const float CarregaFixa = 0.8f, CarregaVel = 17f, CarregaRadi = 1.5f;
    public static float CarregaAvis(bool p2, float fast) { return Mathf.Max(CarregaFixa + 0.15f, (p2 ? 1.05f : 1.25f) / fast); }

    // 3. COMANDA!: la graella de 2x2
    public const float RajolaW = 4.2f, RajolaH = 3.6f, Fosc = 0.5f;
    public static int Passos(bool p2) { return p2 ? 4 : 3; }
    // abans d'ensenyar l'ordre, espera qui sigui lluny (cooperatiu: cadascú a una punta)
    public static float Espera(float lluny) { return lluny > 6.3f ? lluny / 4.2f - 1f : 0.5f; }
    public static float Llum(bool p2, float fast) { return (p2 ? 0.5f : 0.65f) / fast; }
    public static float Crema(bool p2, float fast, int pas) { return (pas == 0 ? 1.3f : p2 ? 1.25f : 1.5f) / fast; }

    // 4. QUIN ÉS EL DE DEBÒ?
    public const float VipLluny = 4.5f, VipGracia = 1f;
    public static int Cossos(bool p2) { return p2 ? 4 : 3; }
    public static float VipTemps(float fast) { return 8f / fast; }

    // 5. PICA PARET (la gràcia no s'escurça mai: s'ha de poder reaccionar)
    public const float QuietGracia = 0.5f, QuietXarxa = 0.25f, QuietMarge = 0.35f;
    public static int QuietRondes(bool p2) { return p2 ? 3 : 2; }
    public static float QuietTemps(bool p2) { return p2 ? 1.7f : 1.3f; }

    // 6. NEGRE O BLANC: 9 franges de 3,75 (les dues de les vores, de la meitat: des de la paret també s'hi arriba)
    public const float Franja = 3.75f, FranjaMarge = 0.15f;
    public static int ViRondes(bool p2) { return p2 ? 4 : 3; }
    public static float ViTemps(bool p2, bool tots, float fast) { return (p2 ? 1f : 1.3f) / fast + (tots ? 0.35f : 0f); }

    // 7. NINOTS DE NEU (el premi és més llarg: mentre els trenques no dispares al cap)
    public const float NinotLluny = 5f, NinotVida = 1.5f, MarejatNinots = 4.5f, NinotTret = 1.8f;
    public static int Ninots(bool p2) { return p2 ? 4 : 3; }
}

public abstract partial class BossBrain
{
    // ---------- L'ESTAT ----------
    [System.NonSerialized] public GameObject bodyPrefab; // el prefab d'aquest cap (per fer-ne dobles); el posa el WaveSpawner

    protected virtual bool TeProva => true;                      // el Fantasma no en té
    protected virtual IEnumerator Prova() { return null; }       // la prova de després de cada ronda (null: cap)
    protected bool Juga => TeProva && !Infernal;                 // sol i amb prova: menys bales i més pauses
    static bool Infernal => BossRush.Active && BossRush.Variant == BossRush.Menu.Infernal;
    protected float Amount => Juga ? ProvaXifres.Quantitat : 1f; // quantes coses treu cada atac
    protected int Fewer(int n, int min) { return Mathf.Max(Mathf.Min(n, min), Mathf.RoundToInt(n * Amount)); }

    protected enum Resultat { Fallada, Superada, Cap }
    protected Resultat resultat;
    bool provaActiva;
    float mal;              // el mal que ha rebut d'amagat (QUIN ÉS EL DE DEBÒ?): se li posa en acabar
    bool trobat;
    float provaInici;
    Vector3 escala;         // la mida de debò (ara mateix pot estar aixafat per un cop)
    SpriteRenderer cos;
    Collider2D cosCol;

    static readonly Color Or = new Color(1f, 0.85f, 0.3f);
    static readonly Color Verd = new Color(0.45f, 1f, 0.5f);
    static readonly Color Vermell = new Color(1f, 0.35f, 0.3f);

    // tot el que una prova deixa a la sala: es treu en acabar, si el cap mor, amb ClearBattlefield i en sortir
    static readonly List<GameObject> coses = new List<GameObject>();
    static readonly List<Enemy> dobles = new List<Enemy>();
    static readonly List<Enemy> ninots = new List<Enemy>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetProves() { coses.Clear(); dobles.Clear(); ninots.Clear(); }

    static void NetejaProva()
    {
        for (int i = 0; i < coses.Count; i++) if (coses[i] != null) Destroy(coses[i]);
        coses.Clear();
        for (int i = 0; i < dobles.Count; i++) if (dobles[i] != null) dobles[i].RemoveSilently();
        dobles.Clear();
    }

    static void NetejaNinots(bool puf = true)
    {
        for (int i = 0; i < ninots.Count; i++)
            if (ninots[i] != null && !ninots[i].IsDead) { if (puf) Fx.Poof(ninots[i].transform.position); ninots[i].RemoveSilently(); }
        ninots.Clear();
    }

    // el cap torna a estar com sempre (sigui com sigui que s'hagi acabat la prova)
    void ResetEstat()
    {
        provaActiva = false;
        hold = false;
        lockTarget = false;
        forcedVelocity = null;
        if (enemy != null) { enemy.damageMultiplier = 1f; enemy.hitFilter = null; }
        Amaga(false);
        Travessa(false);
    }

    // durant la càrrega els cossos no xoquen: només toca qui és de debò al mig (si no, el cos, que és més ample,
    // faria mal i empenyeria qui ja s'havia apartat)
    void Travessa(bool si)
    {
        if (cosCol == null) return;
        IReadOnlyList<PlayerHealth> all = PlayerRef.All;
        for (int i = 0; i < all.Count; i++)
            if (all[i] != null && all[i].TryGetComponent(out Collider2D c)) Physics2D.IgnoreCollision(cosCol, c, si);
        if (!si && enemy != null) enemy.harmlessUntil = Mathf.Max(enemy.harmlessUntil, Time.time + 0.4f); // el temps de separar-se
    }

    void Amaga(bool si)
    {
        if (cos == null) cos = GetComponent<SpriteRenderer>();
        if (cosCol == null) cosCol = GetComponent<Collider2D>();
        if (cos != null) cos.enabled = !si;
        if (cosCol != null) cosCol.enabled = !si;
    }

    // ---------- EL FIL D'UNA PROVA ----------
    protected IEnumerator FesProva(IEnumerator prova)
    {
        if (prova == null || !Alive) yield break;
        ClearBattlefield(); // sala neta: cap tret ni toll d'abans (ni ninots)
        ResetEstat();
        provaActiva = true;
        provaInici = Time.time;
        resultat = Resultat.Fallada;
        pluja = null;
        ObreGuarda(true);

        yield return StartCoroutine(prova);

        NetejaProva();
        ResetEstat();
        if (mal > 0f && Alive) { int m = Mathf.RoundToInt(mal); mal = 0f; enemy.TakeDamage(m); }
        mal = 0f;
        if (Alive && resultat == Resultat.Superada)
        {
            if (pluja != null) StartCoroutine(PlouAmpolles(pluja, plujaN)); // atacar-lo vol dir esquivar
            yield return StartCoroutine(Premi());
        }
        else if (Alive && resultat == Resultat.Fallada) Crida("HAS FALLAT!", Vermell, 1.1f, 150);
        if (guardaProtegeix) guardaFins = Time.time + 2.5f; // els trets del càstig que encara volen
        yield return new WaitForSeconds(ProvaXifres.Respir);
    }

    // marejat i rebent molt més mal: que es vegi clar que és el moment
    IEnumerator Premi(float segons = ProvaXifres.Marejat)
    {
        Crida("MOLT BÉ! ATACA ARA!", Verd, 1.7f, 200);
        AudioManager.Play("wave_perfect", 0.9f, 1.1f);
        Fx.Shockwave(Pos, 3f, Or);
        Squash.Kick(gameObject, 0.3f, -0.3f);
        StartCoroutine(AnellAtaca(segons));
        yield return StartCoroutine(Dizzy(segons, "MAREJAT! ×2,5 MAL", ProvaXifres.MalMarejat));
    }

    IEnumerator AnellAtaca(float segons)
    {
        SpriteRenderer anell = NetWorld.Track(HazardFx.MakeCircle(Pos, 2.4f, new Color(Or.r, Or.g, Or.b, 0.35f), -2));
        coses.Add(anell.gameObject);
        Destroy(anell.gameObject, segons + 0.1f);
        float seg = 0f;
        for (float t = 0f; t < segons && anell != null; t += Time.deltaTime)
        {
            anell.transform.position = Pos;
            anell.transform.localScale = Vector3.one * (4.8f + 0.5f * Mathf.Sin(t * 9f));
            if (t >= seg)
            {
                seg += 0.5f;
                Fx.Sparkles(Pos + Vector2.up * 1.2f, Or, 5, 1.2f);
                if (Accessibility.Flashes && enemy != null) enemy.Flash(Or, 0.12f);
            }
            yield return null;
        }
        if (anell != null) Destroy(anell.gameObject);
    }

    // el text gran, on són els jugadors (el cap pot ser fora de la pantalla). Si estan separats, a sobre de cadascun
    protected static void Crida(string text, Color color, float vida = 1.4f, int mida = 190, float amunt = 2.6f)
    {
        string t = "<size=" + mida + "%>" + text + "</size>";
        Vector2 c = PlayerRef.Center();
        IReadOnlyList<PlayerHealth> all = PlayerRef.All;
        bool junts = true;
        for (int i = 0; i < all.Count; i++)
            if (all[i] != null && !all[i].IsDown && Vector2.Distance(all[i].transform.position, c) > 5f) { junts = false; break; }
        if (junts) { HazardFx.Popup(ClampArena(c, 4f) + Vector2.up * amunt, t, color, vida); return; }
        for (int i = 0; i < all.Count; i++)
            if (all[i] != null && !all[i].IsDown)
                HazardFx.Popup(ClampArena(all[i].transform.position, 4f) + Vector2.up * amunt, t, color, vida);
    }

    // ---------- CADA FOTOGRAMA ----------
    void TickProves()
    {
        if (provaActiva)
        {
            HazardManager.pausedUntil = Mathf.Max(HazardManager.pausedUntil, Time.time + 0.3f);
            nextTaunt = Mathf.Max(nextTaunt, Time.time + 2.5f); // no parla: el text delataria el de debò
            // els ajudants (el públic de la tele, els del xef) miren la prova quiets i no fan mal
            List<Enemy> tots = Enemy.All;
            for (int i = 0; i < tots.Count; i++)
            {
                Enemy e = tots[i];
                if (e == null || e.isBoss || e.IsDead) continue;
                e.Freeze(0.25f);
                e.harmlessUntil = Mathf.Max(e.harmlessUntil, Time.time + 0.3f);
            }
        }
        TickGuarda();
        TickNinots();
    }

    // ---------- LA GUARDA: com a molt 2 cors per prova ----------
    readonly int[] corsAbans = new int[PlayerRef.MaxPlayers], corsPerduts = new int[PlayerRef.MaxPlayers];
    bool guarda, guardaProtegeix;
    float guardaFins;

    // protegeix: qui ja ha perdut 2 cors no rep més fins que s'acabi; si no, només es compten
    void ObreGuarda(bool protegeix)
    {
        guarda = true;
        guardaProtegeix = protegeix;
        guardaFins = float.MaxValue;
        IReadOnlyList<PlayerHealth> all = PlayerRef.All;
        for (int i = 0; i < all.Count && i < corsAbans.Length; i++)
        {
            corsPerduts[i] = 0;
            corsAbans[i] = all[i] != null ? all[i].CurrentLives : 0;
        }
    }

    void TickGuarda()
    {
        if (!guarda) return;
        if (Time.time > guardaFins) { guarda = false; return; }
        IReadOnlyList<PlayerHealth> all = PlayerRef.All;
        for (int i = 0; i < all.Count && i < corsAbans.Length; i++)
        {
            PlayerHealth ph = all[i];
            if (ph == null) continue;
            int cors = ph.CurrentLives;
            if (cors < corsAbans[i]) corsPerduts[i] += corsAbans[i] - cors;
            corsAbans[i] = cors;
            if (guardaProtegeix && corsPerduts[i] >= ProvaXifres.CorsMax && !ph.IsDown) ph.GrantInvulnerability(0.25f);
        }
    }

    bool AlguHaPerdutMassa()
    {
        for (int i = 0; i < corsPerduts.Length; i++) if (corsPerduts[i] >= ProvaXifres.CorsMax) return true;
        return false;
    }

    // ---------- EINES ----------
    static GameObject Mural(string nom, Vector2 pos)
    {
        GameObject go = new GameObject(nom);
        go.transform.position = pos;
        coses.Add(go);
        return go;
    }

    static SpriteRenderer Peca(GameObject mural, Sprite sprite, Vector2 lloc, Vector2 mida, Color color, int ordre)
    {
        GameObject go = new GameObject("Peca");
        go.transform.SetParent(mural.transform, false);
        go.transform.localPosition = lloc;
        go.transform.localScale = new Vector3(mida.x, mida.y, 1f);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sortingOrder = ordre;
        return sr;
    }

    static Color A(Color c, float a) { c.a = a; return c; }

    // les caixes i les taules que farien nosa, fora (les seves sales ja en tornen a posar)
    static void TreuObstacles(Vector2 pos, float radi)
    {
        List<Collider2D> hits = Phys.Circle(pos, radi);
        for (int i = 0; i < hits.Count; i++)
        {
            if (hits[i] == null) continue;
            GameObject go = hits[i].TryGetComponent(out Breakable b) ? b.gameObject : hits[i].TryGetComponent(out Table t) ? t.gameObject : null;
            if (go == null) continue;
            Fx.Poof(go.transform.position);
            Destroy(go);
        }
        Phys.Release(hits);
    }

    static void TreuObstaclesDelsJugadors(float radi)
    {
        IReadOnlyList<PlayerHealth> all = PlayerRef.All;
        for (int i = 0; i < all.Count; i++) if (all[i] != null && !all[i].IsDown) TreuObstacles(all[i].transform.position, radi);
    }

    static void TreuTrets()
    {
        foreach (EnemyProjectile ep in EnemyProjectile.ActiveCopy())
            if (ep != null) { Fx.Poof(ep.transform.position); EnemyProjectile.Kill(ep); }
    }

    // si el cap és dins de la zona de la prova (o massa a prop de ningú), salta a fora
    IEnumerator Aparta(Vector2 c, float hx, float hy)
    {
        hold = true;
        bool dins = Mathf.Abs(Pos.x - c.x) < hx + 1.7f && Mathf.Abs(Pos.y - c.y) < hy + 1.7f;
        if (!dins && NearestPlayerDistance(Pos) >= 3f) yield break;
        Vector2 millor = Pos;
        float nota = float.MinValue;
        for (int sx = -1; sx <= 1; sx++)
            for (int sy = -1; sy <= 1; sy++)
            {
                if (sx == 0 && sy == 0) continue;
                Vector2 p = c + new Vector2(sx * (hx + 2.2f), sx != 0 ? sy * hy * 0.6f : sy * (hy + 2.2f));
                Vector2 q = ClampArena(p, 1.7f);
                bool fora = Mathf.Abs(q.x - c.x) >= hx + 1.6f || Mathf.Abs(q.y - c.y) >= hy + 1.6f;
                float n = (fora ? 100f : 0f) + Mathf.Min(NearestPlayerDistance(q), 4f) * 10f - Vector2.Distance(q, Pos);
                if (n > nota) { nota = n; millor = q; }
            }
        if (enemy != null) enemy.harmlessUntil = Mathf.Max(enemy.harmlessUntil, Time.time + 0.7f);
        yield return StartCoroutine(Leap(millor, 0.45f, p => Fx.Dust(p)));
        hold = true;
    }

    // cau del sostre (ombra a terra i, en caure, 'onLand')
    void Cau(Sprite sprite, Vector2 to, float time, float radius, Color warn, System.Action<Vector2> onLand)
    {
        StartCoroutine(Lob(sprite, to, time, radius, warn, onLand, to + Vector2.up * 8f));
    }

    // =====================================================================
    //  1. LA CRÍTICA ESCRITA: trepitja els plats daurats abans que s'acabi el temps
    // =====================================================================
    protected IEnumerator ProvaPlats(bool p2, float fast)
    {
        Crida("TREPITJA ELS PLATS!", Or);
        AudioManager.Play("challenge");
        Sprite star = Shot("Star");
        int n = ProvaXifres.Plats(p2);
        Vector2 c = ClampArena(PlayerRef.Center(), ProvaXifres.PlatsLluny + 1.2f);
        float off = Random.Range(0f, 360f);
        var plats = new GameObject[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 p = c + Dir(off + i * 360f / n) * ProvaXifres.PlatsLluny;
            TreuObstacles(p, 1.6f);
            plats[i] = Mural("PlatDaurat", p);
            float d = ProvaXifres.PlatRadi * 2f;
            Peca(plats[i], HazardFx.Circle(), Vector2.zero, Vector2.one * d, A(Or, WarnA(0.55f)), -4);
            Peca(plats[i], HazardFx.Circle(), Vector2.zero, Vector2.one * d * 0.72f, new Color(1f, 0.97f, 0.85f, 0.8f), -4);
            Peca(plats[i], star, Vector2.zero, Vector2.one * 0.9f, Color.white, -3);
            NetWorld.TrackVisual(plats[i]);
            Fx.Sparkles(p, Or, 4, 0.8f);
        }

        // mentrestant ell no para: es mou i llança ventalls de tres
        float total = ProvaXifres.PlatsTemps(p2, fast), ventall = 1.2f;
        int fets = 0, compte = 4;
        for (float t = 0f; t < total && Alive && fets < n; t += Time.deltaTime)
        {
            float pols = 1f + 0.08f * Mathf.Sin(t * 7f);
            for (int i = 0; i < n; i++)
            {
                if (plats[i] == null) continue;
                plats[i].transform.localScale = Vector3.one * pols;
                if (!AlguTrepitja(plats[i].transform.position, ProvaXifres.PlatRadi + 0.2f)) continue;
                Vector2 p = plats[i].transform.position;
                Destroy(plats[i]);
                plats[i] = null;
                fets++;
                Fx.Shockwave(p, 1.3f, Or);
                Fx.Sparkles(p, Or, 8, 1f);
                AudioManager.Play("coin_big", 0.9f, 1f + fets * 0.12f);
                HazardFx.Popup(p + Vector2.up, "<size=170%>" + fets + "/" + n + "</size>", Or, 0.8f);
            }
            if (t >= ventall)
            {
                ventall += 1.7f;
                foreach (BossShotFx f in Fan(star, ToPlayer, 3, 16f, 6f)) f.spin = 540f;
                AudioManager.Play("pickup", 0.5f, 1.3f);
            }
            int queda = Mathf.CeilToInt(total - t);
            if (queda < compte && queda >= 1 && queda <= 3)
            {
                compte = queda;
                Crida(queda.ToString(), Vermell, 0.7f, 260);
                AudioManager.Play("fuse", 1f, 1.5f);
            }
            yield return null;
        }
        if (!Alive) yield break;
        if (fets >= n) { resultat = Resultat.Superada; yield break; }

        // fallada: plou la mala nota
        NetejaProva();
        Crida("ZERO ESTRELLES!", Vermell, 1.2f);
        hold = true;
        for (int v = 0; v < 3 && Alive; v++)
        {
            foreach (Vector2 p in PuntsDelsJugadors(4, 3.5f))
                Cau(star, p, 0.95f, 1.2f, Or, q =>
                {
                    Fx.Hit(q, Vector2.down, false);
                    Fx.Sparkles(q, Or, 4, 1f);
                    HurtPlayerIn(q, 1.2f);
                });
            yield return new WaitForSeconds(1f);
        }
        hold = false;
    }

    static bool AlguTrepitja(Vector2 p, float radi)
    {
        IReadOnlyList<PlayerHealth> all = PlayerRef.All;
        for (int i = 0; i < all.Count; i++)
            if (all[i] != null && !all[i].IsDown && Vector2.Distance(all[i].transform.position, p) <= radi) return true;
        return false;
    }

    // un punt a sota de cada jugador dret i la resta al voltant ('n' en total, com a mínim un per jugador)
    static List<Vector2> PuntsDelsJugadors(int n, float spread)
    {
        var punts = new List<Vector2>();
        IReadOnlyList<PlayerHealth> all = PlayerRef.All;
        for (int i = 0; i < all.Count; i++) if (all[i] != null && !all[i].IsDown) punts.Add(all[i].transform.position);
        int drets = punts.Count;
        for (int i = drets; i < n && drets > 0; i++)
            punts.Add(ClampArena(punts[i % drets] + Random.insideUnitCircle.normalized * Random.Range(1.8f, spread), 1.5f));
        return punts;
    }

    // =====================================================================
    //  2. DE CAP A LA PARET: una càrrega fins a la paret; aparta't i s'hi estavellarà
    // =====================================================================
    Sprite pluja;
    int plujaN;

    protected IEnumerator ProvaCarrega(bool p2, float fast, System.Action<Vector2> rastre)
    {
        Crida("APARTA'T!", new Color(1f, 0.6f, 0.2f), 1f);
        Say("DE CAP!", new Color(1f, 0.6f, 0.2f), 0.9f);
        Vector2 dir = Vector2.right;
        float avis = ProvaXifres.CarregaAvis(p2, fast);
        yield return StartCoroutine(AimLine(avis, 30f, 1.6f, new Color(1f, 0.5f, 0.15f), d => dir = d, 1f - ProvaXifres.CarregaFixa / avis));
        if (!Alive) yield break;

        CameraFX.Shake(0.2f, 0.2f);
        AudioManager.Play("dash", 1f, 0.6f);
        Travessa(true);
        bool tocat = false;
        float nextRastre = 0f, encallat = 0f;
        Vector2 abans = Pos;
        for (float t = 0f; t < 2.4f && Alive; t += Time.deltaTime)
        {
            forcedVelocity = dir * ProvaXifres.CarregaVel;
            IReadOnlyList<PlayerHealth> all = PlayerRef.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerHealth ph = all[i];
                if (ph == null || ph.IsDown || Vector2.Distance(ph.transform.position, Pos) > ProvaXifres.CarregaRadi || !HurtPlayer(ph)) continue;
                tocat = true;
                PlayerMovement pm = ph.GetComponent<PlayerMovement>();
                if (pm != null) pm.Knockback(dir, 14f, 0.2f);
            }
            if (tocat) break;
            if (rastre != null && t >= nextRastre) { nextRastre = t + 0.2f; rastre(Pos); }
            yield return null;
            Vector2 p = Pos - HazardManager.ArenaCenter;
            Vector2 half = HazardManager.ArenaSize * 0.5f - Vector2.one * 1.6f;
            if ((Mathf.Abs(p.x) > half.x && Mathf.Sign(dir.x) == Mathf.Sign(p.x)) ||
                (Mathf.Abs(p.y) > half.y && Mathf.Sign(dir.y) == Mathf.Sign(p.y))) break;
            // encallat en una taula o una caixa: també s'hi estavella
            encallat = (Pos - abans).sqrMagnitude < 0.0004f ? encallat + Time.deltaTime : 0f;
            abans = Pos;
            if (encallat > 0.12f) break;
        }
        forcedVelocity = null;
        if (rb != null) rb.linearVelocity = Vector2.zero;
        Travessa(false);
        Fx.Dust(Pos);
        if (!Alive) yield break;
        if (tocat) { yield return StartCoroutine(Dizzy(p2 ? 0.8f : 1.2f, "@#!?")); yield break; } // s'atura i, com sempre, queda marejat

        HazardFx.Popup(ClampArena(Pos + Vector2.up * 2.4f, 1.5f), "<size=230%>PATAPAM!</size>", new Color(1f, 0.8f, 0.3f), 1.4f);
        CameraFX.Shake(0.6f, 0.4f);
        AudioManager.Play("explosion", 0.9f, 0.6f);
        Fx.Shockwave(Pos, 3f, new Color(1f, 0.8f, 0.4f));
        Squash.Kick(gameObject, -0.45f, 0.45f);
        resultat = Resultat.Superada;
        pluja = Shot("Beer");
        plujaN = p2 ? 7 : 5;
    }

    // el cop fa caure les ampolles dels prestatges mentre està marejat
    IEnumerator PlouAmpolles(Sprite sprite, int n)
    {
        Color cervesa = new Color(0.95f, 0.7f, 0.2f);
        int torn = 0;
        for (int i = 0; i < n && Alive; i++)
        {
            // una de cada dues, a sota d'algú; les altres, a prop
            List<Vector2> punts = PuntsDelsJugadors(PlayerRef.StandingCount + 1, 3f);
            if (punts.Count > 0)
                Cau(sprite, i % 2 == 0 ? punts[torn++ % Mathf.Max(1, punts.Count - 1)] : punts[punts.Count - 1], 1f, 1.1f, cervesa, p =>
                {
                    Fx.Sparkles(p, cervesa, 5, 0.9f);
                    AudioManager.Play("box_break", 0.6f, 1.2f);
                    HurtPlayerIn(p, 1.1f);
                });
            yield return new WaitForSeconds(2.2f / n);
        }
    }

    // =====================================================================
    //  3. COMANDA!: mira l'ordre de les rajoles i ves-hi abans que es cremi tota la resta
    // =====================================================================
    protected IEnumerator ProvaComanda(bool p2, float fast)
    {
        float w = ProvaXifres.RajolaW, h = ProvaXifres.RajolaH;
        Vector2 arena = HazardManager.ArenaSize, ac = HazardManager.ArenaCenter;
        Vector2 c = PlayerRef.Center();
        c.x = Mathf.Clamp(c.x, ac.x - arena.x * 0.5f + w + 0.3f, ac.x + arena.x * 0.5f - w - 0.3f);
        c.y = Mathf.Clamp(c.y, ac.y - arena.y * 0.5f + h + 0.3f, ac.y + arena.y * 0.5f - h - 0.3f);
        Crida("COMANDA! RECORDA L'ORDRE", new Color(1f, 0.7f, 0.3f), 1.5f);
        AudioManager.Play("challenge");
        TreuObstacles(c, 5.6f);

        // la graella: 4 rajoles, cadascuna amb els punts del seu número (com un dau: no cal distingir colors)
        Color apagada = new Color(0.95f, 0.9f, 0.8f, 0.3f), encesa = new Color(1f, 0.85f, 0.25f, 0.85f);
        GameObject mural = Mural("Comanda", c);
        var rajoles = new SpriteRenderer[4];
        var punts = new SpriteRenderer[16];
        for (int i = 0; i < 4; i++)
        {
            Vector2 lloc = LlocRajola(i);
            rajoles[i] = Peca(mural, HazardFx.Square(), lloc, new Vector2(w - 0.15f, h - 0.15f), apagada, -4);
            for (int k = 0; k < 4; k++)
            {
                punts[i * 4 + k] = Peca(mural, HazardFx.Circle(), lloc + new Vector2((k - 1.5f) * 0.7f, -h * 0.33f), Vector2.one * 0.5f, new Color(0.25f, 0.1f, 0.05f, 0.95f), -3);
                punts[i * 4 + k].enabled = false;
            }
        }
        var foc = new SpriteRenderer[4];
        for (int i = 0; i < 4; i++) { foc[i] = Peca(mural, HazardFx.Square(), Vector2.zero, Vector2.one, new Color(1f, 0.4f, 0.1f, 0.5f), -3); foc[i].enabled = false; }
        NetWorld.TrackVisual(mural);
        yield return StartCoroutine(Aparta(c, w, h));
        float lluny = 0f;
        for (int i = 0; i < PlayerRef.All.Count; i++)
            if (!PlayerRef.All[i].IsDown) lluny = Mathf.Max(lluny, Vector2.Distance(PlayerRef.All[i].transform.position, c));
        yield return new WaitForSeconds(ProvaXifres.Espera(lluny));
        if (!Alive) yield break;

        // l'ordre: mai dues seguides iguals
        int n = ProvaXifres.Passos(p2);
        var ordre = new int[n];
        for (int i = 0; i < n; i++) ordre[i] = i == 0 ? Random.Range(0, 4) : (ordre[i - 1] + Random.Range(1, 4)) % 4;
        for (int i = 0; i < n && Alive; i++)
        {
            int r = ordre[i];
            rajoles[r].color = encesa;
            for (int k = 0; k <= i; k++) punts[r * 4 + k].enabled = true;
            float llum = ProvaXifres.Llum(p2, fast);
            HazardFx.Popup(c + LlocRajola(r) + Vector2.down * 0.3f, "<size=420%>" + (i + 1) + "</size>", new Color(0.35f, 0.08f, 0.02f), llum + 0.15f);
            AudioManager.Play("pickup", 0.8f, 1f + i * 0.2f);
            yield return new WaitForSeconds(llum);
            rajoles[r].color = apagada;
            for (int k = 0; k < 4; k++) punts[r * 4 + k].enabled = false;
            yield return new WaitForSeconds(0.12f);
        }
        yield return new WaitForSeconds(ProvaXifres.Fosc);
        if (!Alive) yield break;

        Crida("ARA TU!", Color.white, 0.9f, 170, 3.4f);
        bool be = true;
        for (int i = 0; i < n && Alive; i++)
        {
            float temps = ProvaXifres.Crema(p2, fast, i);
            bool avisat = false;
            for (float t = 0f; t < temps && Alive; t += Time.deltaTime)
            {
                // l'avís: totes bateguen igual (no diu quina és la bona)
                float k = Mathf.Clamp01((t - (temps - 0.45f)) / 0.45f);
                if (k > 0f && !avisat) { avisat = true; AudioManager.Play("fuse", 1f, 1.2f); }
                Color col = Color.Lerp(apagada, new Color(1f, 0.65f, 0.4f, WarnA(0.5f)), k);
                for (int r = 0; r < 4; r++) rajoles[r].color = col;
                yield return null;
            }
            if (!Alive) yield break;

            // tot crema menys la rajola bona
            int bona = ordre[i];
            Vector2 b = c + LlocRajola(bona);
            float x0 = ac.x - arena.x * 0.5f, x1 = ac.x + arena.x * 0.5f, y0 = ac.y - arena.y * 0.5f, y1 = ac.y + arena.y * 0.5f;
            Tros(foc[0], x0, b.x - w * 0.5f, y0, y1);
            Tros(foc[1], b.x + w * 0.5f, x1, y0, y1);
            Tros(foc[2], b.x - w * 0.5f, b.x + w * 0.5f, b.y + h * 0.5f, y1);
            Tros(foc[3], b.x - w * 0.5f, b.x + w * 0.5f, y0, b.y - h * 0.5f);
            for (int r = 0; r < 4; r++)
            {
                rajoles[r].color = r == bona ? A(Verd, 0.75f) : apagada;
                if (r != bona) Fx.Explosion(c + LlocRajola(r), 1.3f, 0.5f);
            }
            AudioManager.Play("explosion", 0.5f, 1.2f);
            IReadOnlyList<PlayerHealth> all = PlayerRef.All;
            for (int j = 0; j < all.Count; j++)
            {
                PlayerHealth ph = all[j];
                if (ph == null || ph.IsDown) continue;
                Vector2 d = (Vector2)ph.transform.position - b;
                if (Mathf.Abs(d.x) <= w * 0.5f + 0.2f && Mathf.Abs(d.y) <= h * 0.5f + 0.2f) continue;
                be = false;
                HurtPlayer(ph);
            }
            StartCoroutine(ApagaFoc(foc, 0.35f));
        }
        yield return new WaitForSeconds(0.4f);
        if (be && Alive) resultat = Resultat.Superada;
    }

    static Vector2 LlocRajola(int i)
    {
        return new Vector2((i % 2 == 0 ? -0.5f : 0.5f) * ProvaXifres.RajolaW, (i < 2 ? 0.5f : -0.5f) * ProvaXifres.RajolaH);
    }

    static void Tros(SpriteRenderer sr, float x0, float x1, float y0, float y1)
    {
        sr.enabled = x1 > x0 && y1 > y0;
        sr.transform.position = new Vector2((x0 + x1) * 0.5f, (y0 + y1) * 0.5f);
        sr.transform.localScale = new Vector3(Mathf.Max(0f, x1 - x0), Mathf.Max(0f, y1 - y0), 1f);
    }

    static IEnumerator ApagaFoc(SpriteRenderer[] foc, float temps)
    {
        float a = Accessibility.Flashes ? 0.55f : 0.3f;
        for (float t = 0f; t < temps; t += Time.deltaTime)
        {
            foreach (SpriteRenderer sr in foc) if (sr != null) sr.color = new Color(1f, 0.4f, 0.1f, a * (1f - t / temps));
            yield return null;
        }
        foreach (SpriteRenderer sr in foc) if (sr != null) sr.enabled = false;
    }

    // =====================================================================
    //  4. QUIN ÉS EL DE DEBÒ?: dobles iguals; al de debò li cauen monedes
    // =====================================================================
    protected IEnumerator ProvaDobles(bool p2, float fast)
    {
        Crida("QUIN ÉS EL DE DEBÒ?", Or, 1.8f);
        Crida("Al de debò li cauen monedes!", Color.white, 2.2f, 120, 1.7f);
        AudioManager.Play("challenge");
        hold = true;
        // desapareix: el mal que rebi d'amagat es guarda, i cap foc ni fred d'abans no el delatarà
        trobat = false;
        mal = 0f;
        enemy.ClearStatus();
        enemy.hitFilter = CopAlDeDebo;
        provaInici = float.MaxValue;
        Fx.Poof(Pos);
        AudioManager.Play("pickup", 0.6f, 0.6f);
        Amaga(true);
        yield return new WaitForSeconds(0.6f);

        // el cercle, girat perquè cap cos quedi enganxat a ningú
        int n = ProvaXifres.Cossos(p2);
        Vector2 c = ClampArena(PlayerRef.Center(), ProvaXifres.VipLluny + 1.7f);
        float off = 0f, millor = -1f;
        for (int k = 0; k < 8; k++)
        {
            float prova = Random.Range(0f, 360f), prop = float.MaxValue;
            for (int i = 0; i < n; i++) prop = Mathf.Min(prop, NearestPlayerDistance(c + Dir(prova + i * 360f / n) * ProvaXifres.VipLluny));
            if (prop > millor) { millor = prop; off = prova; }
        }
        int deDebo = Random.Range(0, n);
        Vector2 meu = c + Dir(off + deDebo * 360f / n) * ProvaXifres.VipLluny;
        if (rb != null) rb.position = meu;
        transform.position = meu;
        yield return new WaitForSeconds(0.15f); // als convidats, primer s'hi mou (encara invisible)
        if (!Alive) yield break;

        enemy.ClearStatus();
        var cossos = new Enemy[n];
        for (int i = 0; i < n; i++)
        {
            Vector2 p = c + Dir(off + i * 360f / n) * ProvaXifres.VipLluny;
            TreuObstacles(p, 1.7f);
            Fx.Poof(p);
            if (i == deDebo) { cossos[i] = enemy; continue; }
            cossos[i] = spawner != null ? spawner.SpawnDecoy(enemy, bodyPrefab, p, escala) : null;
            if (cossos[i] == null) continue;
            cossos[i].hitFilter = CopAUnDoble;
            dobles.Add(cossos[i]);
        }
        Amaga(false);
        Squash.Pop(gameObject); // els dobles també apareixen amb un "boing"
        provaInici = Time.time;

        Sprite bill = Shot("Bill");
        float fi = ProvaXifres.VipTemps(fast), tret = 1.4f, moneda = 0.5f;
        int torn = Random.Range(0, n);
        for (float t = 0f; t < fi && Alive && !trobat; t += Time.deltaTime)
        {
            if (t >= tret)
            {
                tret += 2.6f / n / fast; // cada cos, un bitllet cada 2,6 s, per torns
                Enemy e = cossos[torn++ % n];
                if (e != null && !e.IsDead)
                {
                    PlayerHealth ph = PlayerRef.NearestHealth(e.transform.position);
                    if (ph != null)
                    {
                        BossShotFx f = SpawnShot(shotPrefab, bill, e.transform.position, (Vector2)ph.transform.position - (Vector2)e.transform.position, 4.5f, 0.75f);
                        if (f != null) f.spin = 200f;
                    }
                }
            }
            if (t >= moneda) { moneda += 1.2f; Fx.Sparkles(Pos + Vector2.up * 0.6f, new Color(1f, 0.85f, 0.2f), 6, 0.9f); }
            yield return null;
        }
        enemy.hitFilter = null;
        if (!Alive) yield break;
        if (trobat)
        {
            HazardFx.Popup(Pos + Vector2.up * 2.8f, "<size=160%>M'HAS ENXAMPAT!</size>", Or, 1.3f);
            for (int i = 0; i < dobles.Count; i++) if (dobles[i] != null && !dobles[i].IsDead) Fx.Poof(dobles[i].transform.position);
            resultat = Resultat.Superada; // els dobles que queden els treu NetejaProva
            yield break;
        }
        // ningú no l'ha trobat: els dobles que queden esclaten
        for (int i = 0; i < dobles.Count; i++) if (dobles[i] != null && !dobles[i].IsDead) Squash.Kick(dobles[i].gameObject, 0.4f, 0.4f);
        yield return new WaitForSeconds(0.45f);
        for (int i = 0; i < dobles.Count; i++) if (dobles[i] != null && !dobles[i].IsDead) Esclata(dobles[i]);
    }

    // el primer segon no compta (els plats que fan mal al voltant): es guarda i se li posa després
    bool CopAlDeDebo(Enemy e, int cop)
    {
        if (Time.time < provaInici + ProvaXifres.VipGracia) { mal += cop; return true; }
        trobat = true;
        return false;
    }

    bool CopAUnDoble(Enemy e, int cop)
    {
        if (Time.time >= provaInici + ProvaXifres.VipGracia) Esclata(e);
        return true;
    }

    void Esclata(Enemy doble)
    {
        Vector2 p = doble.transform.position;
        doble.RemoveSilently(); // ni punts, ni experiència, ni Bestiari
        Fx.Explosion(p, 1.2f, 0.5f);
        AudioManager.Play("box_break", 0.8f, 1.1f);
        HazardFx.Popup(p + Vector2.up * 1.6f, "<size=150%>FALS!</size>", Vermell, 0.9f);
        Sprite bill = Shot("Bill");
        float off = Random.Range(0f, 360f);
        for (int i = 0; i < 8; i++)
        {
            BossShotFx f = SpawnShot(shotPrefab, bill, p, Dir(off + i * 45f), 4.5f, 0.7f);
            if (f != null) f.spin = 250f;
        }
    }

    // =====================================================================
    //  5. UN, DOS, TRES... PICA PARET!: quan crida QUIETS!, qui es mogui té multa
    // =====================================================================
    static readonly string[] Compte = { "UN...", "DOS...", "TRES...", "PICA PARET..." };
    readonly Vector2[] onEren = new Vector2[PlayerRef.MaxPlayers];
    readonly float[] desDe = new float[PlayerRef.MaxPlayers];
    readonly byte[] multa = new byte[PlayerRef.MaxPlayers]; // 0 res, 1 pendent (està esquivant), 2 cobrada

    protected IEnumerator ProvaPicaParet(bool p2, float fast)
    {
        AudioManager.Play("challenge");
        Crida("QUAN CRIDI \"QUIETS!\", NO ET MOGUIS", Color.white, 1.6f, 140);
        yield return StartCoroutine(Aparta(PlayerRef.Center(), 3.3f, 3.3f));
        yield return new WaitForSeconds(1.1f);
        Sprite paper = Shot("Paper");
        bool be = true;
        for (int r = 0; r < ProvaXifres.QuietRondes(p2) && Alive; r++)
        {
            // compta amb un ritme irregular
            for (int i = 0; i < Compte.Length && Alive; i++)
            {
                Crida(Compte[i], new Color(1f, 0.95f, 0.8f), 0.7f, 170);
                AudioManager.Play("voice_" + i, 1f, VoicePitch);
                if (p2 && i == 1)
                    foreach (BossShotFx f in Fan(paper, ToPlayer, 3, 18f, 5f)) f.spin = 300f;
                yield return new WaitForSeconds(Random.Range(p2 ? 0.3f : 0.4f, p2 ? 0.8f : 0.95f) / fast);
            }
            if (!Alive) yield break;

            // QUIETS!: fora els trets, i res de la sala no fa mal mentre dura
            float gracia = ProvaXifres.QuietGracia, temps = ProvaXifres.QuietTemps(p2);
            TreuTrets();
            Crida("QUIETS!", Vermell, gracia + temps * 0.8f, 300);
            AudioManager.Play("phase", 0.8f, 1.5f);
            Squash.Kick(gameObject, -0.25f, 0.3f);
            float inici = Time.time, fi = inici + gracia + temps;
            HazardManager.quietUntil = fi + 0.15f;
            IReadOnlyList<PlayerHealth> all = PlayerRef.All;
            for (int i = 0; i < multa.Length; i++)
            {
                multa[i] = 0;
                // un convidat ho sent més tard, i la seva posició arriba amb retard
                desDe[i] = inici + gracia + (i < all.Count && all[i] != null && all[i].IsProxy ? ProvaXifres.QuietXarxa : 0f);
                onEren[i] = Vector2.positiveInfinity;
            }
            bool pendent = false;
            while (Alive && (Time.time < fi || pendent))
            {
                pendent = false;
                all = PlayerRef.All;
                for (int i = 0; i < all.Count && i < multa.Length; i++)
                {
                    PlayerHealth ph = all[i];
                    if (ph == null || ph.IsDown || Time.time < desDe[i]) continue;
                    Vector2 p = ph.transform.position;
                    if (float.IsInfinity(onEren[i].x))
                    {
                        onEren[i] = p;
                        SpriteRenderer marca = NetWorld.Track(HazardFx.MakeCircle(p, 0.75f, new Color(1f, 1f, 1f, WarnA(0.35f)), -2));
                        coses.Add(marca.gameObject);
                        Destroy(marca.gameObject, fi - Time.time);
                    }
                    if (multa[i] == 0 && Time.time < fi && Vector2.Distance(p, onEren[i]) > ProvaXifres.QuietMarge)
                    {
                        multa[i] = 1;
                        be = false;
                        HazardFx.Popup(p + Vector2.up * 1.6f, "<size=200%>MULTA!</size>", Vermell, 1.2f);
                        AudioManager.Play("event", 0.9f, 1.4f);
                    }
                    if (multa[i] != 1) continue;
                    // el dash no és una escapatòria: el cop arriba quan s'acaba
                    PlayerMovement pm = ph.GetComponent<PlayerMovement>();
                    if (pm != null && pm.DashInvulnerable) { pendent = true; continue; }
                    multa[i] = 2;
                    float q = HazardManager.quietUntil;
                    HazardManager.quietUntil = 0f; // la multa és l'únic que ara pot fer mal
                    ph.TakeDamage();
                    HazardManager.quietUntil = q;
                }
                yield return null;
            }
            HazardManager.quietUntil = Mathf.Min(HazardManager.quietUntil, Time.time + 0.15f);
            Crida("CONTINUEU!", new Color(0.8f, 1f, 0.8f), 0.7f, 120);
            yield return new WaitForSeconds(0.45f);
        }
        if (be && Alive) resultat = Resultat.Superada;
    }

    // =====================================================================
    //  6. NEGRE O BLANC?: el terra es tenyeix a franges; ves a la del vi que demana
    // =====================================================================
    protected IEnumerator ProvaVins(bool p2, float fast)
    {
        Crida("NEGRE O BLANC?", new Color(1f, 0.85f, 0.9f), 1.3f);
        Crida("Posa't a la franja del vi que demana", Color.white, 1.6f, 120, 1.7f);
        AudioManager.Play("challenge");
        Vector2 arena = HazardManager.ArenaSize, ac = HazardManager.ArenaCenter;
        Color negre = new Color(0.36f, 0.03f, 0.13f, 0.62f), blanc = new Color(1f, 0.95f, 0.7f, 0.5f);

        // 9 franges; les de vi negre porten grans de raïm (no cal distingir els colors)
        const int N = 9;
        GameObject mural = Mural("Vins", ac);
        var franges = new SpriteRenderer[N];
        for (int i = 0; i < N; i++)
        {
            VoraFranja(i, out float x0, out float x1);
            franges[i] = Peca(mural, HazardFx.Square(), new Vector2((x0 + x1) * 0.5f - ac.x, 0f), new Vector2(x1 - x0, arena.y), i % 2 == 0 ? blanc : negre, -4);
            if (i % 2 == 0) continue;
            for (int k = 0; k < 5; k++)
                Peca(mural, HazardFx.Circle(), new Vector2((x0 + x1) * 0.5f - ac.x + (k % 2 == 0 ? -0.8f : 0.8f), (k - 2) * arena.y * 0.19f), Vector2.one * 0.7f, new Color(0.15f, 0f, 0.08f, 0.55f), -3);
        }
        NetWorld.TrackVisual(mural);
        NomsDelsVins(1.2f);
        yield return StartCoroutine(Aparta(PlayerRef.Center(), 3.3f, 3.3f));
        TreuObstaclesDelsJugadors(4.5f);
        yield return new WaitForSeconds(0.9f);

        bool be = true, forca = true;
        for (int r = 0; r < ProvaXifres.ViRondes(p2) && Alive; r++)
        {
            // gairebé sempre demana el vi on NO hi ha la majoria (la primera, i mai dues seguides sense moure's)
            int aNegre = 0, drets = 0;
            IReadOnlyList<PlayerHealth> all = PlayerRef.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && !all[i].IsDown) { drets++; if (FranjaDe(all[i].transform.position.x) % 2 == 1) aNegre++; }
            bool onSon = aNegre * 2 > drets || (aNegre * 2 == drets && Random.value < 0.5f);
            bool canvia = forca || Random.value < 0.75f;
            forca = !canvia;
            bool salvaNegre = canvia ? !onSon : onSon;

            bool tots = p2 && Random.value < 0.4f; // "TOT MENYS": s'ha de pensar al revés, amb una mica més de temps
            bool diuNegre = tots ? !salvaNegre : salvaNegre;
            Crida((tots ? "TOT MENYS " : "") + (diuNegre ? "NEGRE!" : "BLANC!"), diuNegre ? new Color(1f, 0.35f, 0.5f) : new Color(1f, 0.97f, 0.75f), 1.2f, 260);
            NomsDelsVins(1f);
            AudioManager.Play("event", 0.8f, diuNegre ? 0.8f : 1.3f);

            float temps = ProvaXifres.ViTemps(p2, tots, fast);
            for (float t = 0f; t < temps && Alive; t += Time.deltaTime)
            {
                float k = WarnA(0.12f) * Mathf.Abs(Mathf.Sin(t * 9f)); // bateguen totes: el text diu quina
                for (int i = 0; i < N; i++) franges[i].color = A(i % 2 == 0 ? blanc : negre, (i % 2 == 0 ? blanc.a : negre.a) + k);
                yield return null;
            }
            if (!Alive) yield break;

            for (int i = 0; i < N; i++)
                franges[i].color = (i % 2 == 1) == salvaNegre ? new Color(0.4f, 1f, 0.5f, 0.55f) : new Color(1f, 0.25f, 0.15f, Accessibility.Flashes ? 0.75f : 0.5f);
            AudioManager.Play("box_break", 0.7f, 0.9f);
            all = PlayerRef.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerHealth ph = all[i];
                if (ph == null || ph.IsDown) continue;
                Vector2 p = ph.transform.position;
                Fx.Sparkles(p, salvaNegre ? negre : blanc, 5, 1f);
                if (!FranjaBona(p.x, salvaNegre)) { be = false; HurtPlayer(ph); }
            }
            yield return new WaitForSeconds(0.35f);
            for (int i = 0; i < N; i++) if (franges[i] != null) franges[i].color = i % 2 == 0 ? blanc : negre;
            yield return new WaitForSeconds(0.4f / fast);
        }
        if (be && Alive) resultat = Resultat.Superada;
    }

    // les vores de la franja 'i' (0..8): les parelles, vi blanc; les senars, vi negre
    static void VoraFranja(int i, out float x0, out float x1)
    {
        float esquerra = HazardManager.ArenaCenter.x - HazardManager.ArenaSize.x * 0.5f;
        float f = HazardManager.ArenaSize.x / 8f; // 3,75 a la sala de 30
        x0 = i == 0 ? esquerra : esquerra + (i - 0.5f) * f;
        x1 = i == 8 ? esquerra + 8f * f : esquerra + (i + 0.5f) * f;
    }

    static int FranjaDe(float x)
    {
        float esquerra = HazardManager.ArenaCenter.x - HazardManager.ArenaSize.x * 0.5f;
        return Mathf.Clamp(Mathf.RoundToInt((x - esquerra) / (HazardManager.ArenaSize.x / 8f)), 0, 8);
    }

    // amb un petit marge a la ratlla
    static bool FranjaBona(float x, bool negre)
    {
        return (FranjaDe(x) % 2 == 1) == negre || (FranjaDe(x - ProvaXifres.FranjaMarge) % 2 == 1) == negre || (FranjaDe(x + ProvaXifres.FranjaMarge) % 2 == 1) == negre;
    }

    // el nom de cada vi, escrit a les franges que té a prop cada jugador
    static void NomsDelsVins(float vida)
    {
        IReadOnlyList<PlayerHealth> all = PlayerRef.All;
        int fetes = 0; // cada franja, un sol cop
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] == null || all[i].IsDown) continue;
            Vector2 p = all[i].transform.position;
            int f = FranjaDe(p.x);
            for (int k = Mathf.Max(0, f - 1); k <= Mathf.Min(8, f + 1); k++)
            {
                if ((fetes & (1 << k)) != 0) continue;
                fetes |= 1 << k;
                VoraFranja(k, out float x0, out float x1);
                HazardFx.Popup(new Vector2((x0 + x1) * 0.5f, ClampArena(p + Vector2.down * 2.2f, 1.2f).y), "<size=130%>" + (k % 2 == 0 ? "BLANC" : "NEGRE") + "</size>",
                               k % 2 == 0 ? new Color(1f, 0.97f, 0.8f) : new Color(1f, 0.5f, 0.62f), vida);
            }
        }
    }

    // =====================================================================
    //  7. NINOTS DE NEU: trenca'ls tots abans que es fonguin (i ell segueix lluitant)
    // =====================================================================
    float ninotsFins;
    bool ninotsMeus;
    readonly float[] ninotTret = new float[4];

    protected bool HiHaNinots => ninotsMeus;

    protected IEnumerator ProvaNinots(bool p2, float fast, float vida)
    {
        Crida("TRENCA ELS NINOTS!", new Color(0.7f, 0.92f, 1f), 1.5f);
        AudioManager.Play("challenge");
        hold = true;
        int n = ProvaXifres.Ninots(p2);
        Vector2 c = ClampArena(PlayerRef.Center(), ProvaXifres.NinotLluny + 1.2f);
        float off = 0f, millor = -1f;
        for (int k = 0; k < 8; k++)
        {
            float prova = Random.Range(0f, 360f), prop = float.MaxValue;
            for (int i = 0; i < n; i++) prop = Mathf.Min(prop, NearestPlayerDistance(c + Dir(prova + i * 360f / n) * ProvaXifres.NinotLluny));
            if (prop > millor) { millor = prop; off = prova; }
        }
        var llocs = new List<Vector2>();
        for (int i = 0; i < n; i++) llocs.Add(c + Dir(off + i * 360f / n) * ProvaXifres.NinotLluny);
        foreach (Vector2 p in llocs) TreuObstacles(p, 1.3f);
        yield return StartCoroutine(Telegraph(llocs, 0.9f, new Color(0.65f, 0.88f, 1f), 0.8f, p => Fx.FrostBurst(p, 1f)));
        resultat = Resultat.Cap; // el premi arriba quan cau l'últim (TickNinots)
        if (!Alive || spawner == null) yield break;

        Sprite dibuix = Shot("NinotNeu");
        for (int i = 0; i < n; i++)
        {
            Enemy e = spawner.SpawnNinot(llocs[i], dibuix, ProvaXifres.NinotVida);
            if (e == null) continue;
            ninots.Add(e);
            ninotTret[ninots.Count - 1] = Time.time + 1f + i * ProvaXifres.NinotTret / n;
        }
        ninotsMeus = ninots.Count > 0;
        ninotsFins = Time.time + vida;
        ObreGuarda(false); // aquí només es compten els cors: si algú en perd 2, es fonen
        hold = false;
    }

    void TickNinots()
    {
        if (!ninotsMeus) return;
        if (ninots.Count == 0) { ninotsMeus = false; return; } // els ha tret una neteja
        bool viu = false;
        bool fora = Time.time >= ninotsFins || AlguHaPerdutMassa() || !Alive;
        for (int i = 0; i < ninots.Count; i++)
        {
            Enemy e = ninots[i];
            if (e == null || e.IsDead) continue;
            viu = true;
            if (fora)
            {
                Fx.IceShatter(e.transform.position, 6);
                e.RemoveSilently();
                continue;
            }
            if (Time.time < ninotTret[i]) continue;
            ninotTret[i] = Time.time + ProvaXifres.NinotTret;
            PlayerHealth ph = PlayerRef.NearestHealth(e.transform.position);
            if (ph == null) continue;
            Squash.Kick(e.gameObject, -0.15f, 0.2f);
            BossShotFx f = SpawnShot(shotPrefab, Shot("IceBall"), e.transform.position, (Vector2)ph.transform.position - (Vector2)e.transform.position, 5f, 0.6f);
            if (f != null) { f.trail = "neu"; f.slowOnHit = 0.3f; f.spin = 120f; }
        }
        if (viu && !fora) return;
        ninots.Clear();
        ninotsMeus = false;
        if (!guardaProtegeix) guarda = false;
        if (viu) { Crida("S'HAN FOS!", new Color(0.7f, 0.92f, 1f), 1f, 140); return; }
        if (!Alive) return;
        // tots trencats: el cap ho deixa tot i queda marejat (els atacs a mig fer s'esborren sols)
        StopAllCoroutines();
        TreuTrets();
        NetejaProva();
        ResetEstat();
        StartCoroutine(Run(true));
    }
}
