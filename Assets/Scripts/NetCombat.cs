using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Mirror;

// un tret d'un jugador (≈16 bytes): els altres ordinadors en fan una còpia que només es veu
public struct NetBullet
{
    public byte prefab;    // índex a PlayerShooting.projectilePrefabs (255 = el primer)
    public short x, y;     // posició ×100
    public short angle;    // graus ×10
    public ushort speed;   // mig float
    public byte scale;     // mida ×50 (respecte al prefab)
    public byte flags;     // 1 crític, 2 bumerang, 4 gel
    public byte pierce;
    public byte bounces;
    public byte radius;    // radi de l'explosió ×20 (0 = no explota)
    public byte sprite;    // 0 = el del prefab; si no, el de NetCombat.Sprites (1 = el primer)
}

// els trets que un jugador ha llançat en un fotograma
public struct ShotVolleyMsg : NetworkMessage
{
    public byte slot;
    public Vector2 from;        // on era el xef en llançar-los
    public NetBullet[] bullets;
}

// l'amfitrió anuncia el final de la partida (game over o victòria)
public struct RunEndMsg : NetworkMessage
{
    public bool win;
    public byte slot;   // game over: el jugador que ha caigut l'últim
    public int wave, points, combo;
}

// els jugadors en línia per número (0 = l'amfitrió)
public static class NetPlayers
{
    // l'objecte del jugador amb aquest número (el propi, un intermediari o un fantasma)
    public static Transform TransformOf(int slot)
    {
        foreach (NetPlayer p in NetPlayer.All)
            if (p != null && p.Slot == slot) return p.transform;
        return null;
    }

    // el número del jugador d'aquest objecte (-1 si no és cap jugador en línia)
    public static int SlotOf(GameObject go)
    {
        if (go == null) return -1;
        NetPlayer p = go.GetComponentInParent<NetPlayer>();
        return p != null ? p.Slot : -1;
    }

    // "J1", "J2"... (en línia, pel número de la sala)
    public static string LabelOf(PlayerHealth h)
    {
        if (h == null) return PlayerControls.LabelFor(0);
        int s = NetGame.Active ? SlotOf(h.gameObject) : -1;
        return PlayerControls.LabelFor(s >= 0 ? s : h.PlayerIndex);
    }

    // el número d'aquest ordinador
    public static int LocalSlot
    {
        get
        {
            NetworkIdentity id = NetworkClient.localPlayer;
            NetPlayer p = id != null ? id.GetComponent<NetPlayer>() : null;
            return p != null ? p.Slot : 0;
        }
    }
}

// =====================================================================
//  ELS JUGADORS EN LÍNIA: trets dels jugadors i final de la partida (paquet B)
// =====================================================================
// Cada ordinador decideix els seus trets i els seus impactes; els altres en veuen una còpia
// (cosmètica). La vida, caure, reviscolar i perdre els decideix l'amfitrió (NetPlayerSync).
public static class NetCombat
{
    const int MaxPending = 256;
    static readonly List<NetBullet> pending = new List<NetBullet>();
    // els dibuixos dels trets que no són els del prefab (a Resources/Projectiles)
    static readonly string[] Sprites = { "Pizza", "Ganivet", "Truita", "Panellet" };
    static readonly Sprite[] loaded = new Sprite[Sprites.Length];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { pending.Clear(); }

    public static void ServerStarted()
    {
        pending.Clear();
        NetworkServer.RegisterHandler<ShotVolleyMsg>(OnServerVolley);
    }

    public static void ClientStarted()
    {
        pending.Clear();
        NetworkClient.RegisterHandler<ShotVolleyMsg>(OnClientVolley, false);
        NetworkClient.RegisterHandler<RunEndMsg>(OnRunEnd, false);
        NetGameState.RegisterHandlers();
    }

    public static void Stopped()
    {
        pending.Clear();
        NetGameState.Clear();
    }

    // un client acaba d'entrar (posar-lo al dia)
    public static void ServerReady(NetworkConnectionToClient conn)
    {
        NetGameState.SendTo(conn);
    }

    // enlluerna aquest jugador (sense xarxa, o el jugador d'aquest ordinador: la pantalla d'aquí)
    public static void Blind(PlayerHealth victim, float seconds)
    {
        if (NetGame.Active && NetworkServer.active && victim != null && victim.IsProxy)
        {
            NetPlayerSync s = victim.GetComponent<NetPlayerSync>();
            if (s != null) s.SendBlind(seconds);
            return;
        }
        ScreenFlash.Blind(seconds);
    }

    // ---------- TRETS DELS JUGADORS ----------

    // un projectil propi acaba de sortir: s'anuncia als altres (s'envia tot junt al final del fotograma)
    public static void AnnounceShot(Projectile p, Vector2 velocity, float scaleMul)
    {
        if (!NetGame.Active || p == null || pending.Count >= MaxPending) return;
        int index = 255;
        PlayerShooting ps = PlayerRef.Shooting;
        if (ps != null && ps.projectilePrefabs != null)
            for (int i = 0; i < ps.projectilePrefabs.Length; i++)
                if (ps.projectilePrefabs[i] == p.SourcePrefab) { index = i; break; }

        byte spr = 0;
        Sprite s = p.CurrentSprite;
        if (s != null && s != p.DefaultSprite)
        {
            spr = (byte)(System.Array.IndexOf(Sprites, s.name) + 1);
        }
        Vector2 pos = p.transform.position;
        pending.Add(new NetBullet
        {
            prefab = (byte)index,
            x = Q(pos.x), y = Q(pos.y),
            angle = (short)Mathf.RoundToInt(Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg * 10f),
            speed = Mathf.FloatToHalf(velocity.magnitude),
            scale = (byte)Mathf.Clamp(Mathf.RoundToInt(scaleMul * 50f), 1, 255),
            flags = (byte)((p.isCrit ? 1 : 0) | (p.boomerang ? 2 : 0) | (p.slowDuration > 0f ? 4 : 0)),
            pierce = (byte)Mathf.Clamp(p.pierce, 0, 255),
            bounces = (byte)Mathf.Clamp(p.bounces, 0, 255),
            radius = (byte)Mathf.Clamp(Mathf.RoundToInt(p.explosionRadius * 20f), 0, 255),
            sprite = spr,
        });
    }

    static short Q(float v) { return (short)Mathf.Clamp(Mathf.RoundToInt(v * 100f), short.MinValue, short.MaxValue); }

    // el jugador local ho crida cada fotograma (NetPlayerSync.LateUpdate)
    public static void FlushShots()
    {
        if (pending.Count == 0) return;
        if (!NetGame.Active) { pending.Clear(); return; }
        Transform me = NetworkClient.localPlayer != null ? NetworkClient.localPlayer.transform : PlayerRef.Transform;
        ShotVolleyMsg msg = new ShotVolleyMsg { slot = (byte)NetPlayers.LocalSlot, from = me != null ? (Vector2)me.position : Vector2.zero, bullets = pending.ToArray() };
        pending.Clear();
        if (NetworkServer.active) SendToOthers(msg, null);
        else if (NetworkClient.isConnected && NetworkClient.ready) NetworkClient.Send(msg);
    }

    static void SendToOthers(ShotVolleyMsg msg, NetworkConnectionToClient except)
    {
        foreach (NetworkConnectionToClient c in NetworkServer.connections.Values)
            if (c != null && c != except && !(c is LocalConnectionToClient) && c.isReady) c.Send(msg);
    }

    // l'amfitrió rep els trets d'un client: en fa les còpies i els reenvia als altres
    static void OnServerVolley(NetworkConnectionToClient conn, ShotVolleyMsg msg)
    {
        if (conn.identity == null || msg.bullets == null) return;
        NetPlayer np = conn.identity.GetComponent<NetPlayer>();
        msg.slot = (byte)(np != null ? np.Slot : msg.slot); // el número el sap l'amfitrió
        if (msg.bullets.Length > MaxPending) return;
        SpawnCopies(msg);
        SendToOthers(msg, conn);
    }

    static void OnClientVolley(ShotVolleyMsg msg)
    {
        if (NetworkServer.active || msg.bullets == null) return; // l'amfitrió ja les ha fet
        SpawnCopies(msg);
    }

    static void SpawnCopies(ShotVolleyMsg msg)
    {
        PlayerShooting ps = PlayerRef.Shooting;
        if (ps == null || ps.projectilePrefabs == null || ps.projectilePrefabs.Length == 0) return;
        Transform owner = NetPlayers.TransformOf(msg.slot);
        // aquí el xef es veu una mica endarrerit: els trets han de sortir d'ell, no d'on ja és al seu ordinador
        Vector2 shift = owner != null ? (Vector2)owner.position - msg.from : Vector2.zero;
        if (shift.sqrMagnitude > 9f) shift = Vector2.zero; // un salt (acaba d'aparèixer): on diu el missatge
        using (NetFx.LocalOnly())
        {
            foreach (NetBullet b in msg.bullets)
            {
                GameObject prefab = ps.projectilePrefabs[b.prefab < ps.projectilePrefabs.Length ? b.prefab : 0];
                float ang = b.angle / 10f;
                Vector2 pos = new Vector2(b.x / 100f, b.y / 100f) + shift;
                Projectile p = Projectile.Get(prefab, pos, Quaternion.Euler(0f, 0f, ang));
                if (p == null) continue;
                p.cosmetic = true;
                p.owner = owner;
                p.transform.localScale = p.DefaultScale * (b.scale / 50f);
                p.isCrit = (b.flags & 1) != 0;
                p.boomerang = (b.flags & 2) != 0;
                if ((b.flags & 4) != 0) { p.slowDuration = 1f; p.slowFactor = 0.5f; }
                p.pierce = b.pierce;
                p.bounces = b.bounces;
                p.explosionRadius = b.radius / 20f;
                int spr = b.sprite - 1;
                if (spr >= 0 && spr < Sprites.Length)
                {
                    if (loaded[spr] == null) loaded[spr] = Resources.Load<Sprite>("Projectiles/" + Sprites[spr]);
                    p.SetSprite(loaded[spr]);
                }
                Vector2 dir = new Vector2(Mathf.Cos(ang * Mathf.Deg2Rad), Mathf.Sin(ang * Mathf.Deg2Rad));
                p.Launch(dir * Mathf.HalfToFloat(b.speed));
            }
        }
    }

    // ---------- FINAL DE LA PARTIDA ----------

    // l'amfitrió: s'ha perdut (slot = l'últim jugador que ha caigut) o s'ha guanyat
    public static void SendRunEnd(bool win, int slot, int wave, int points, int combo)
    {
        if (!NetworkServer.active) return;
        NetGame.RunEnded = true;
        RunEndMsg msg = new RunEndMsg { win = win, slot = (byte)Mathf.Clamp(slot, 0, 255), wave = wave, points = points, combo = combo };
        foreach (NetworkConnectionToClient c in NetworkServer.connections.Values)
            if (c != null && !(c is LocalConnectionToClient) && c.isReady) c.Send(msg);
    }

    static void OnRunEnd(RunEndMsg msg)
    {
        if (NetworkServer.active) return;
        NetGame.RunEnded = true;
        RunStats.Save(msg.wave, msg.points, msg.combo);
        if (msg.win)
        {
            Time.timeScale = 1f;
            Iris.LoadScene(SceneNames.Win);
            return;
        }
        // la mateixa caiguda que a l'amfitrió, sobre el xef que ha caigut (el nostre o un fantasma)
        PlayerHealth local = PlayerRef.Health;
        Transform target = NetPlayers.TransformOf(msg.slot);
        if (local != null) local.PlayNetDeath(target != null ? target.gameObject : local.gameObject);
        else Iris.LoadScene(SceneNames.GameOver);
    }

    // per a les esperes dels clients (el WaveSpawner hi és a tots els ordinadors)
    public static void Run(IEnumerator routine)
    {
        if (WaveSpawner.Instance != null) WaveSpawner.Instance.StartCoroutine(routine);
    }
}
