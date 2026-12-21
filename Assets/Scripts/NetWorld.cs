using System.Collections.Generic;
using UnityEngine;
using Mirror;

// =====================================================================
//  EL MÓN EN LÍNIA: enemics, trets enemics, visuals, perills, caixes, premis (paquet A)
// =====================================================================
// L'amfitrió fa córrer el món; els clients en veuen marionetes (NetEnemy/NetVisual/NetProp).
// - Aparició: l'amfitrió afegeix el component de xarxa i la NetworkIdentity (sempre l'última) i fa
//   NetworkServer.Spawn amb un identificador per tipus (no hi ha prefabs). El client les construeix
//   amb els seus SpawnHandlers. Es fa al LateUpdate del fotograma següent (ja hi ha els accessoris).
// - Posicions: un WorldSnapshotMsg (no fiable) 20 cops per segon; el client interpola 0,1 s enrere.
// - El mal del client a una marioneta arriba aquí (EnemyHitMsg...) i l'amfitrió l'aplica al de debò.
// - Trets enemics: esdeveniments (EnemyShotMsg / EnemyShotKillMsg); cada ordinador els simula.

public struct WorldSnapshotMsg : NetworkMessage
{
    public double time;
    public uint[] ids;
    public short[] x, y, rot;
}

public struct EnemyHitMsg : NetworkMessage { public uint id; public int amount; public bool crit; public byte kind; }
public struct EnemyEffectMsg : NetworkMessage { public uint id; public byte type; public Vector2 v; public float a, b; }
public struct PropHitMsg : NetworkMessage { public uint id; public int dmg; }
public struct TableFlipMsg : NetworkMessage { public uint id; public Vector2 from; }
public struct EnemyDiedMsg : NetworkMessage { public uint id; public Vector2 from; public byte kind; }

public struct EnemyShotMsg : NetworkMessage
{
    public uint id;
    public ushort sprite;
    public Vector2 pos;
    public short rot;          // graus * 100
    public Vector2 vel;
    public float scale;
    public Color32 tint;
    public float lifetime;
    public bool fx;            // porta efectes de cap (BossShotFx)
    public float spin, curve, accel, fuse, slowOnHit;
    public byte bounces;
    public string trail;
    public Color32 trailColor;
}

public struct EnemyShotKillMsg : NetworkMessage { public uint id; }

// petits esdeveniments del món (portes, receptes...)
public struct WorldEventMsg : NetworkMessage { public byte kind; public int a; }

public static class NetWorld
{
    public const uint EnemyAssetId = 0x45540010;
    public const uint VisualAssetId = 0x45540011;
    public const uint PropAssetId = 0x45540012;
    public const uint PickupAssetId = 0x45540013;
    public const uint GameStateAssetId = 0x45540014;

    public const byte EffKnock = 0, EffSlow = 1, EffFreeze = 2, EffTray = 3, EffBurn = 4; // EffTray: v = velocitat del tret, a/b = on ha topat
    public const byte EvDoorOpen = 0, EvRecipeFound = 1;

    // si les marionetes empenyen massa el jugador del client, posar-ho a true (els trets les segueixen tocant)
    public static bool PuppetTriggers = false;

    const float SnapshotInterval = 0.05f;
    const int SnapshotChunk = 60;
    const double InterpDelay = 0.1;

    // ---------- AMFITRIÓ ----------
    struct Queued { public GameObject go; public uint asset; public int frame; }
    static readonly List<Queued> queue = new List<Queued>();

    class Tracked { public NetworkIdentity ni; public Transform t; public Vector2 pos; public float rot; public float sentAt = -10f; }
    static readonly List<Tracked> tracked = new List<Tracked>();
    static float nextSnapshot;
    static uint nextShotId = 1;

    // ---------- CLIENT ----------
    class Interp
    {
        public Transform t;
        public WalkAnimator walk;
        public readonly double[] time = new double[8];
        public readonly Vector2[] pos = new Vector2[8];
        public readonly float[] rot = new float[8];
        public int count;
        public Vector2 lastDrawn;
        public bool hasDrawn;
    }
    static readonly Dictionary<uint, Interp> interps = new Dictionary<uint, Interp>();
    static readonly List<uint> toRemove = new List<uint>();
    static readonly Dictionary<uint, EnemyProjectile> shots = new Dictionary<uint, EnemyProjectile>();

    static NetWorldRunner runner;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        queue.Clear(); tracked.Clear(); interps.Clear(); shots.Clear();
        nextShotId = 1; nextSnapshot = 0f; runner = null;
    }

    static void EnsureRunner()
    {
        if (runner != null) return;
        GameObject g = new GameObject("NetWorld");
        Object.DontDestroyOnLoad(g);
        runner = g.AddComponent<NetWorldRunner>();
    }

    // ================= CICLE DE VIDA =================

    public static void ServerStarted()
    {
        EnsureRunner();
        NetworkServer.RegisterHandler<EnemyHitMsg>(OnEnemyHit);
        NetworkServer.RegisterHandler<EnemyEffectMsg>(OnEnemyEffect);
        NetworkServer.RegisterHandler<PropHitMsg>(OnPropHit);
        NetworkServer.RegisterHandler<TableFlipMsg>(OnTableFlip);
    }

    public static void ClientStarted()
    {
        EnsureRunner();
        NetworkClient.RegisterSpawnHandler(EnemyAssetId, m => NetEnemy.CreatePuppet(m.position), Unspawn);
        NetworkClient.RegisterSpawnHandler(VisualAssetId, m => NetVisual.CreatePuppet(m.position), Unspawn);
        NetworkClient.RegisterSpawnHandler(PickupAssetId, m => NetVisual.CreatePuppet(m.position), Unspawn);
        NetworkClient.RegisterSpawnHandler(PropAssetId, m => NetProp.CreatePuppet(m.position), Unspawn);
        NetworkClient.RegisterHandler<WorldSnapshotMsg>(OnSnapshot, false);
        NetworkClient.RegisterHandler<EnemyDiedMsg>(OnEnemyDied, false);
        NetworkClient.RegisterHandler<EnemyShotMsg>(OnEnemyShot, false);
        NetworkClient.RegisterHandler<EnemyShotKillMsg>(OnEnemyShotKill, false);
        NetworkClient.RegisterHandler<WorldEventMsg>(OnWorldEvent, false);
    }

    public static void Stopped()
    {
        queue.Clear(); tracked.Clear(); interps.Clear(); shots.Clear();
    }

    // un client acaba d'entrar: Mirror ja li envia tots els objectes vius (no cal res més)
    public static void ServerReady(NetworkConnectionToClient conn) { }

    static void Unspawn(GameObject go) { if (go != null) Object.Destroy(go); }

    // ================= CONSULTES =================

    // el netId d'un enemic (0 si no és en xarxa)
    public static uint IdOf(Enemy e)
    {
        return e != null ? NetFx.IdOf(e.gameObject) : 0;
    }

    // client: la marioneta; amfitrió: l'enemic de veritat
    public static Enemy EnemyById(uint netId)
    {
        NetworkIdentity ni = IdentityById(netId);
        return ni != null ? ni.GetComponent<Enemy>() : null;
    }

    static NetworkIdentity IdentityById(uint netId)
    {
        if (netId == 0) return null;
        NetworkIdentity ni;
        if (NetworkServer.active) NetworkServer.spawned.TryGetValue(netId, out ni);
        else NetworkClient.spawned.TryGetValue(netId, out ni);
        return ni;
    }

    // ================= AMFITRIÓ: APARICIONS =================

    static bool Hosting => NetworkServer.active;

    public static void RegisterEnemy(Enemy e) { if (Hosting && e != null) Enqueue(e.gameObject, EnemyAssetId); }
    // amfitrió: replicar aquest visual (sense xarxa no fa res)
    public static void TrackVisual(GameObject go) { if (Hosting) Enqueue(go, VisualAssetId); }
    // el mateix, en línia dins d'una expressió: NetWorld.Track(HazardFx.MakeCircle(...))
    public static T Track<T>(T c) where T : Component { if (c != null) TrackVisual(c.gameObject); return c; }
    public static void TrackProp(GameObject go) { if (Hosting) Enqueue(go, PropAssetId); }
    public static void TrackPickup(GameObject go) { if (Hosting) Enqueue(go, PickupAssetId); }

    static void Enqueue(GameObject go, uint asset)
    {
        if (go == null) return;
        // ja és en xarxa, o és fill d'un objecte en xarxa (el seu dibuix ja hi va)
        if (go.GetComponentInParent<NetworkIdentity>(true) != null) return;
        for (int i = 0; i < queue.Count; i++) if (queue[i].go == go) return;
        EnsureRunner();
        queue.Add(new Queued { go = go, asset = asset, frame = Time.frameCount });
    }

    static bool IsQueued(GameObject go)
    {
        for (int i = 0; i < queue.Count; i++) if (queue[i].go == go) return true;
        return false;
    }

    internal static void HostLateUpdate()
    {
        if (!NetworkServer.active) { queue.Clear(); tracked.Clear(); return; }

        // aparicions pendents (les del fotograma anterior: ja han fet l'Start)
        for (int i = 0; i < queue.Count; i++)
        {
            Queued q = queue[i];
            if (q.frame >= Time.frameCount) continue;
            queue.RemoveAt(i--);
            if (q.go == null) continue;
            try { SpawnNow(q.go, q.asset); }
            catch (System.Exception ex) { Debug.LogException(ex); }
        }

        SendSnapshot();
    }

    static void SpawnNow(GameObject go, uint asset)
    {
        if (go.GetComponentInParent<NetworkIdentity>(true) != null) return;
        // un fill d'un objecte que també espera: el dibuix del pare ja l'inclourà
        for (Transform p = go.transform.parent; p != null; p = p.parent)
            if (IsQueued(p.gameObject)) return;
        // un fill que ja és en xarxa (s'hi ha posat abans): fora, si no Mirror el comptaria com a component
        // del pare i l'ordre dels components no seria el mateix que al client
        foreach (NetworkIdentity child in go.GetComponentsInChildren<NetworkIdentity>(true))
            if (child != null && child.gameObject != go) child.transform.SetParent(null, true);
        if (asset == EnemyAssetId)
        {
            Enemy e = go.GetComponent<Enemy>();
            if (e == null || e.IsDead) return;
            e.NetKey = Codex.ClientKey(e);
            go.AddComponent<NetEnemy>();
        }
        else if (asset == PropAssetId) go.AddComponent<NetProp>();
        else go.AddComponent<NetVisual>();
        NetworkIdentity ni = go.AddComponent<NetworkIdentity>(); // l'última: recull els components de dalt
        NetworkServer.Spawn(go, asset);
        tracked.Add(new Tracked { ni = ni, t = go.transform, pos = go.transform.position, rot = go.transform.eulerAngles.z });
    }

    // ================= AMFITRIÓ: POSICIONS =================

    static readonly List<uint> sIds = new List<uint>();
    static readonly List<short> sX = new List<short>(), sY = new List<short>(), sR = new List<short>();

    static void SendSnapshot()
    {
        float now = Time.unscaledTime;
        if (now < nextSnapshot) return;
        nextSnapshot = now + SnapshotInterval;
        if (NetworkServer.connections.Count <= (NetworkServer.localConnection != null ? 1 : 0))
        {
            tracked.RemoveAll(k => k.t == null || k.ni == null);
            return;
        }

        sIds.Clear(); sX.Clear(); sY.Clear(); sR.Clear();
        double time = NetworkTime.time;
        for (int i = tracked.Count - 1; i >= 0; i--)
        {
            Tracked k = tracked[i];
            if (k.t == null || k.ni == null || k.ni.netId == 0) { tracked.RemoveAt(i); continue; }
            Vector2 p = k.t.position;
            float r = k.t.eulerAngles.z;
            bool moved = (p - k.pos).sqrMagnitude > 0.0001f || Mathf.Abs(Mathf.DeltaAngle(r, k.rot)) > 1f;
            if (!moved && now - k.sentAt < 1f) continue; // quiet: un recordatori cada segon
            k.pos = p; k.rot = r; k.sentAt = now;
            sIds.Add(k.ni.netId);
            sX.Add(Q(p.x)); sY.Add(Q(p.y));
            sR.Add((short)Mathf.RoundToInt(Mathf.DeltaAngle(0f, r) * 100f));
            if (sIds.Count >= SnapshotChunk) Flush(time);
        }
        Flush(time);
    }

    static short Q(float v) { return (short)Mathf.Clamp(Mathf.RoundToInt(v * 100f), short.MinValue, short.MaxValue); }

    static void Flush(double time)
    {
        if (sIds.Count == 0) return;
        WorldSnapshotMsg msg = new WorldSnapshotMsg { time = time, ids = sIds.ToArray(), x = sX.ToArray(), y = sY.ToArray(), rot = sR.ToArray() };
        sIds.Clear(); sX.Clear(); sY.Clear(); sR.Clear();
        SendToClients(msg, Channels.Unreliable);
    }

    static void SendToClients<T>(T msg, int channel = Channels.Reliable) where T : struct, NetworkMessage
    {
        foreach (NetworkConnectionToClient c in NetworkServer.connections.Values)
            if (c != null && !(c is LocalConnectionToClient) && c.isReady) c.Send(msg, channel);
    }

    // ================= CLIENT: POSICIONS =================

    static void OnSnapshot(WorldSnapshotMsg m)
    {
        if (NetworkServer.active || m.ids == null) return;
        int n = Mathf.Min(m.ids.Length, Mathf.Min(m.x.Length, Mathf.Min(m.y.Length, m.rot.Length)));
        for (int i = 0; i < n; i++)
        {
            if (!interps.TryGetValue(m.ids[i], out Interp it))
            {
                if (!NetworkClient.spawned.TryGetValue(m.ids[i], out NetworkIdentity ni) || ni == null) continue;
                it = new Interp { t = ni.transform, walk = ni.GetComponent<WalkAnimator>() };
                interps[m.ids[i]] = it;
            }
            Push(it, m.time, new Vector2(m.x[i] / 100f, m.y[i] / 100f), m.rot[i] / 100f);
        }
    }

    static void Push(Interp it, double time, Vector2 p, float r)
    {
        if (it.count > 0 && time <= it.time[it.count - 1]) return; // desordenat o repetit
        if (it.count == it.time.Length)
        {
            for (int i = 1; i < it.count; i++) { it.time[i - 1] = it.time[i]; it.pos[i - 1] = it.pos[i]; it.rot[i - 1] = it.rot[i]; }
            it.count--;
        }
        it.time[it.count] = time; it.pos[it.count] = p; it.rot[it.count] = r;
        it.count++;
    }

    internal static void ClientUpdate()
    {
        if (!NetworkClient.active || NetworkServer.active) { interps.Clear(); shots.Clear(); return; }
        double rt = NetworkTime.time - InterpDelay;
        float dt = Time.unscaledDeltaTime;
        toRemove.Clear();
        foreach (KeyValuePair<uint, Interp> kv in interps)
        {
            Interp it = kv.Value;
            if (it.t == null) { toRemove.Add(kv.Key); continue; }
            if (it.count == 0) continue;
            Vector2 p; float r;
            if (rt <= it.time[0] || it.count == 1) { p = it.pos[0]; r = it.rot[0]; }
            else if (rt >= it.time[it.count - 1]) { p = it.pos[it.count - 1]; r = it.rot[it.count - 1]; }
            else
            {
                int b = 1;
                while (b < it.count - 1 && it.time[b] < rt) b++;
                int a = b - 1;
                float k = (float)((rt - it.time[a]) / System.Math.Max(0.0001, it.time[b] - it.time[a]));
                if ((it.pos[b] - it.pos[a]).sqrMagnitude > 4f) { p = k < 0.5f ? it.pos[a] : it.pos[b]; r = k < 0.5f ? it.rot[a] : it.rot[b]; }
                else { p = Vector2.Lerp(it.pos[a], it.pos[b], k); r = Mathf.LerpAngle(it.rot[a], it.rot[b], k); }
                // les mostres massa velles ja no calen
                if (a > 0) { for (int i = a; i < it.count; i++) { it.time[i - a] = it.time[i]; it.pos[i - a] = it.pos[i]; it.rot[i - a] = it.rot[i]; } it.count -= a; }
            }
            it.t.SetPositionAndRotation(new Vector3(p.x, p.y, it.t.position.z), Quaternion.Euler(0f, 0f, r));
            if (it.walk != null)
            {
                float speed = it.hasDrawn && dt > 0f ? (p - it.lastDrawn).magnitude / dt : 0f;
                it.walk.externalSpeed = Time.timeScale == 0f ? 0f : speed;
            }
            it.lastDrawn = p;
            it.hasDrawn = true;
        }
        for (int i = 0; i < toRemove.Count; i++) interps.Remove(toRemove[i]);
    }

    // ================= MAL DEL CLIENT → AMFITRIÓ =================

    // client: la marioneta ha rebut un cop (abans del damageMultiplier: el posa l'amfitrió)
    public static void SendHit(Enemy e, int amount, bool crit)
    {
        uint id = IdOf(e);
        if (id == 0 || !NetworkClient.isConnected) return;
        NetworkClient.Send(new EnemyHitMsg { id = id, amount = amount, crit = crit, kind = (byte)DamageKind.Current });
    }

    public static void SendEffect(Enemy e, byte type, Vector2 v, float a, float b)
    {
        uint id = IdOf(e);
        if (id == 0 || !NetworkClient.isConnected) return;
        NetworkClient.Send(new EnemyEffectMsg { id = id, type = type, v = v, a = a, b = b });
    }

    public static void SendPropHit(GameObject prop, int dmg)
    {
        uint id = NetFx.IdOf(prop);
        if (id == 0 || !NetworkClient.isConnected) return;
        NetworkClient.Send(new PropHitMsg { id = id, dmg = dmg });
    }

    public static void SendTableFlip(GameObject table, Vector2 from)
    {
        uint id = NetFx.IdOf(table);
        if (id == 0 || !NetworkClient.isConnected) return;
        NetworkClient.Send(new TableFlipMsg { id = id, from = from });
    }

    static void OnEnemyHit(NetworkConnectionToClient conn, EnemyHitMsg m)
    {
        Enemy e = EnemyById(m.id);
        if (e == null || e.IsDead || e.IsPuppet) return;
        int amount = Mathf.Clamp(m.amount, 0, 100000);
        DmgKind prev = DamageKind.Current;
        DamageKind.Current = (DmgKind)m.kind;
        try { e.TakeDamage(amount, m.crit); }
        finally { DamageKind.Current = prev; }
    }

    static void OnEnemyEffect(NetworkConnectionToClient conn, EnemyEffectMsg m)
    {
        Enemy e = EnemyById(m.id);
        if (e == null || e.IsDead || e.IsPuppet) return;
        switch (m.type)
        {
            case EffKnock: e.Knockback(m.v, Mathf.Min(m.a, 100f), Mathf.Min(m.b, 3f)); break;
            case EffSlow: e.Slow(Mathf.Clamp01(m.a), Mathf.Min(m.b, 30f)); break;
            case EffFreeze: e.Freeze(Mathf.Min(m.a, 30f)); break;
            case EffBurn: EnemyBurn.Apply(e, Mathf.Min(m.a, 30f)); break; // les flametes (els altres també les veuen)
            case EffTray: // un tret d'un client ha topat amb la safata: es gasta aquí (l'amfitrió)
                SafataEscut s = e.GetComponent<SafataEscut>();
                if (s != null) s.TryBlock(m.v, new Vector2(m.a, m.b));
                break;
        }
    }

    static void OnPropHit(NetworkConnectionToClient conn, PropHitMsg m)
    {
        NetworkIdentity ni = IdentityById(m.id);
        Breakable b = ni != null ? ni.GetComponent<Breakable>() : null;
        if (b != null && !b.IsPuppet) b.Hit(Mathf.Clamp(m.dmg, 0, 100000));
    }

    static void OnTableFlip(NetworkConnectionToClient conn, TableFlipMsg m)
    {
        NetworkIdentity ni = IdentityById(m.id);
        Table t = ni != null ? ni.GetComponent<Table>() : null;
        if (t != null && !t.IsPuppet) t.FlipFrom(m.from);
    }

    // ================= MORTS =================

    // amfitrió: just abans del Destroy (arriba abans de la desaparició: mateix canal fiable)
    public static void EnemyDied(Enemy e, Vector2 from)
    {
        if (!Hosting) return;
        uint id = IdOf(e);
        if (id == 0) return;
        SendToClients(new EnemyDiedMsg { id = id, from = from, kind = (byte)DamageKind.Current });
    }

    static void OnEnemyDied(EnemyDiedMsg m)
    {
        if (NetworkServer.active) return;
        Enemy e = EnemyById(m.id);
        if (e != null) e.PuppetKilled(m.from, (DmgKind)m.kind);
    }

    // ================= TRETS ENEMICS =================

    // amfitrió: el primer fotograma del tret (ja té dibuix, velocitat i efectes)
    public static void AnnounceShot(EnemyProjectile ep)
    {
        if (!Hosting || ep == null) return;
        ep.NetShotId = nextShotId++;
        if (nextShotId == 0) nextShotId = 1;
        if (NetworkServer.connections.Count <= (NetworkServer.localConnection != null ? 1 : 0)) return;

        Transform t = ep.transform;
        SpriteRenderer sr = ep.GetComponent<SpriteRenderer>();
        if (sr == null) sr = ep.GetComponentInChildren<SpriteRenderer>();
        Rigidbody2D rb = ep.GetComponent<Rigidbody2D>();
        EnemyShotMsg m = new EnemyShotMsg
        {
            id = ep.NetShotId,
            sprite = sr != null ? NetSprites.Id(sr.sprite) : (ushort)0,
            pos = t.position,
            rot = (short)Mathf.RoundToInt(Mathf.DeltaAngle(0f, t.eulerAngles.z) * 100f),
            vel = rb != null ? rb.linearVelocity : Vector2.zero,
            scale = t.localScale.x,
            tint = sr != null ? (Color32)sr.color : (Color32)Color.white,
            lifetime = ep.lifetime,
        };
        BossShotFx fx = ep.GetComponent<BossShotFx>();
        if (fx != null && fx.enabled)
        {
            m.fx = true;
            m.spin = fx.spin; m.curve = fx.curve; m.accel = fx.accel; m.fuse = fx.fuse; m.slowOnHit = fx.slowOnHit;
            m.bounces = (byte)Mathf.Clamp(fx.bounces, 0, 255);
            m.trail = fx.trail;
            m.trailColor = fx.trailColor;
        }
        SendToClients(m);
    }

    // amfitrió: el tret ha desaparegut per alguna cosa que el client no veu (jugador, escut, esclat, neteja)
    public static void ShotKilled(EnemyProjectile ep)
    {
        if (!Hosting || ep == null || ep.NetShotId == 0) return;
        SendToClients(new EnemyShotKillMsg { id = ep.NetShotId });
    }

    static void OnEnemyShot(EnemyShotMsg m)
    {
        if (NetworkServer.active) return;
        GameObject prefab = WaveSpawner.Instance != null ? WaveSpawner.Instance.ShotPrefab() : null;
        if (prefab == null) return;
        GameObject go = EnemyProjectile.Spawn(prefab, m.pos, Quaternion.Euler(0f, 0f, m.rot / 100f));
        if (go == null) return;
        EnemyProjectile ep = go.GetComponent<EnemyProjectile>();
        if (ep == null) { Object.Destroy(go); return; }
        ep.cosmetic = true;
        ep.NetShotId = m.id;
        ep.lifetime = m.lifetime > 0f ? m.lifetime : ep.lifetime;
        go.transform.localScale = Vector3.one * m.scale;
        SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
        if (sr == null) sr = go.GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
        {
            Sprite s = NetSprites.Get(m.sprite);
            if (s != null) sr.sprite = s;
            sr.color = m.tint;
        }
        Rigidbody2D rb = go.GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = m.vel;
        if (m.fx)
        {
            BossShotFx fx = go.GetComponent<BossShotFx>();
            if (fx == null) fx = go.AddComponent<BossShotFx>();
            fx.enabled = true;
            fx.spin = m.spin; fx.curve = m.curve; fx.accel = m.accel; fx.fuse = m.fuse; fx.slowOnHit = 0f;
            fx.bounces = m.bounces; fx.trail = m.trail; fx.trailColor = m.trailColor;
            fx.cosmetic = true;
        }
        shots[m.id] = ep;
    }

    static void OnEnemyShotKill(EnemyShotKillMsg m)
    {
        if (NetworkServer.active) return;
        if (shots.TryGetValue(m.id, out EnemyProjectile ep))
        {
            shots.Remove(m.id);
            if (ep != null && ep.NetShotId == m.id) EnemyProjectile.Kill(ep);
        }
    }

    // client: el tret ha tornat a la reserva (ja no cal recordar-lo)
    public static void ForgetShot(EnemyProjectile ep)
    {
        if (ep != null && ep.NetShotId != 0 && shots.TryGetValue(ep.NetShotId, out EnemyProjectile s) && s == ep)
            shots.Remove(ep.NetShotId);
    }

    // ================= ESDEVENIMENTS DEL MÓN =================

    public static void SendEvent(byte kind, int a)
    {
        if (!Hosting) return;
        SendToClients(new WorldEventMsg { kind = kind, a = a });
    }

    static void OnWorldEvent(WorldEventMsg m)
    {
        if (NetworkServer.active) return;
        switch (m.kind)
        {
            case EvDoorOpen: DoorManager.NetOpen(m.a); break;
            case EvRecipeFound: LostRecipes.NetFound(m.a); break;
        }
    }
}

// el que fa córrer NetWorld cada fotograma (viu entre escenes)
public class NetWorldRunner : MonoBehaviour
{
    void Update() { NetWorld.ClientUpdate(); }
    void LateUpdate() { NetWorld.HostLateUpdate(); }
}
