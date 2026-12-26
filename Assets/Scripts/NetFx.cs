using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Mirror;

// els efectes que l'amfitrió reenvia als clients
public enum NetFxKind : byte
{
    Explosion, FrostBurst, Hit, Poof, Shockwave, Scorch, FlameJet,
    IceShatter, Glass, Dust, Sparkles, Popup, Shake, Sound, DamageNumber, Squash,
    SpawnWarning, // a = segons
    Burn,         // netId = l'enemic que crema, a = segons
    Ability,      // l'habilitat d'un xef (només la part visual): mira ChefAbility.PlayRemote
    Dish          // el dibuix d'un plat (color.r = quin): mira NetDish
}

// un efecte (què és cada camp depèn del tipus: mira Apply)
public struct NetFxMsg : NetworkMessage
{
    public NetFxKind kind;
    public Vector2 pos;
    public Vector2 vec;
    public float a;
    public float b;
    public Color32 color;
    public string text;
    public uint netId;
}

// =====================================================================
//  EFECTES EN LÍNIA: l'amfitrió reenvia els seus efectes (partícules, sons, sacsejos...)
// =====================================================================
// Les funcions d'efectes (Fx, HazardFx.Popup, CameraFX.Shake, DamageNumber.Spawn, Squash.Kick,
// AudioManager) criden NetFx.Send a la primera línia si NetFx.Relaying. Els clients mai no reenvien.
// El codi que ja corre a tots els ordinadors fa: using (NetFx.LocalOnly()) { ... } (per no duplicar).
public static class NetFx
{
    const int MaxPerFrame = 96;     // màxim de missatges d'efectes per frame
    const int MaxMinorPerFrame = 64; // els menys importants (espurnes, pols, lluentons) es tallen abans

    static int localOnlyDepth;
    static bool applying;    // el client està reproduint un efecte que li ha arribat
    static bool inGame;      // som a l'escena del joc
    static int frame = -1, sentThisFrame;
    // client -> amfitrió: els efectes propis del client (habilitats, plats, explosions dels seus trets)
    const int MaxClientPerFrame = 32;
    static int clientFrame = -1, clientSentThisFrame;
    static int serverFrame = -1, serverGotThisFrame;
    static NetworkConnectionToClient skipConn; // l'amfitrió reenvia l'efecte d'un client a tothom menys a ell

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        localOnlyDepth = 0;
        applying = false;
        frame = -1;
        sentThisFrame = 0;
        clientFrame = -1;
        clientSentThisFrame = 0;
        serverFrame = -1;
        serverGotThisFrame = 0;
        skipConn = null;
        abilityWindow.Clear();
        dishWindow.Clear();
        inGame = false;
        SceneManager.activeSceneChanged -= OnSceneChanged;
        SceneManager.activeSceneChanged += OnSceneChanged;
    }

    static void OnSceneChanged(Scene from, Scene to) { inGame = to.name == SceneNames.Game; }

    // el client està reproduint un efecte que li ha arribat de l'amfitrió
    public static bool IsApplying => applying;

    // l'amfitrió té clients, som al joc i no estem dins d'un LocalOnly
    public static bool Relaying
    {
        get
        {
            if (!NetworkServer.active || localOnlyDepth > 0 || applying || !inGame) return false;
            return NetworkServer.connections.Count > (NetworkServer.localConnection != null ? 1 : 0);
        }
    }

    // using (NetFx.LocalOnly()) { ... }: els efectes de dins no es reenvien
    public readonly struct Scope : IDisposable
    {
        readonly bool open;
        internal Scope(bool open) { this.open = open; }
        public void Dispose() { if (open && localOnlyDepth > 0) localOnlyDepth--; }
    }

    public static Scope LocalOnly()
    {
        localOnlyDepth++;
        return new Scope(true);
    }

    public static void Send(NetFxKind kind, Vector2 pos, Vector2 vec = default, float a = 0f,
        float b = 0f, Color32 color = default, string text = null, uint netId = 0)
    {
        if (!Relaying)
        {
            SendFromClient(kind, pos, vec, a, b, color, netId);
            return;
        }

        // pressupost per frame
        if (Time.frameCount != frame) { frame = Time.frameCount; sentThisFrame = 0; }
        bool minor = kind == NetFxKind.Sparkles || kind == NetFxKind.Dust || kind == NetFxKind.Hit;
        if (sentThisFrame >= (minor ? MaxMinorPerFrame : MaxPerFrame)) return;
        sentThisFrame++;

        NetFxMsg msg = new NetFxMsg { kind = kind, pos = pos, vec = vec, a = a, b = b, color = color, text = text, netId = netId };
        foreach (NetworkConnectionToClient c in NetworkServer.connections.Values)
            if (c != null && c != skipConn && !(c is LocalConnectionToClient) && c.isReady) c.Send(msg);
    }

    // només els efectes visuals: ni sons, ni sacsejos, ni textos (són de la pantalla de cadascú)
    static bool ClientRelayable(NetFxKind k)
    {
        switch (k)
        {
            case NetFxKind.Explosion: case NetFxKind.FrostBurst: case NetFxKind.Hit: case NetFxKind.Poof:
            case NetFxKind.Shockwave: case NetFxKind.Scorch: case NetFxKind.FlameJet: case NetFxKind.IceShatter:
            case NetFxKind.Glass: case NetFxKind.Dust: case NetFxKind.Sparkles:
            case NetFxKind.Ability: case NetFxKind.Dish:
                return true;
        }
        return false;
    }

    // client: un efecte fet aquí (no un que ens ha arribat) s'envia a l'amfitrió perquè el vegin els altres
    static void SendFromClient(NetFxKind kind, Vector2 pos, Vector2 vec, float a, float b, Color32 color, uint netId)
    {
        if (applying || localOnlyDepth > 0 || !inGame || !ClientRelayable(kind)) return;
        if (NetworkServer.active || !NetworkClient.isConnected || !NetworkClient.ready) return;
        if (Time.frameCount != clientFrame) { clientFrame = Time.frameCount; clientSentThisFrame = 0; }
        if (clientSentThisFrame >= MaxClientPerFrame) return;
        clientSentThisFrame++;
        NetworkClient.Send(new NetFxMsg { kind = kind, pos = pos, vec = vec, a = a, b = b, color = color, netId = netId });
    }

    // amfitrió: des de l'OnStartServer
    public static void RegisterServerHandlers()
    {
        NetworkServer.RegisterHandler<NetFxMsg>(OnClientFx, false);
    }

    // habilitats: com a molt unes quantes per segon i client (un client trucat no pot omplir l'amfitrió d'efectes)
    static readonly System.Collections.Generic.Dictionary<int, Vector2> abilityWindow = new System.Collections.Generic.Dictionary<int, Vector2>();
    // els plats van a part: n'hi ha que en fan molts (el foc del dash, les flames)
    static readonly System.Collections.Generic.Dictionary<int, Vector2> dishWindow = new System.Collections.Generic.Dictionary<int, Vector2>();
    static bool Allowed(System.Collections.Generic.Dictionary<int, Vector2> window, NetworkConnectionToClient conn, float max)
    {
        if (conn == null) return false;
        float now = Time.unscaledTime;
        window.TryGetValue(conn.connectionId, out Vector2 w); // x = inici de la finestra, y = quantes
        if (now - w.x > 1f) w = new Vector2(now, 0f);
        w.y++;
        window[conn.connectionId] = w;
        return w.y <= max;
    }

    static void OnClientFx(NetworkConnectionToClient conn, NetFxMsg m)
    {
        if (!inGame || !ClientRelayable(m.kind)) return;
        if (Time.frameCount != serverFrame) { serverFrame = Time.frameCount; serverGotThisFrame = 0; }
        if (++serverGotThisFrame > MaxClientPerFrame * 3) return;
        if (m.kind == NetFxKind.Ability && !Allowed(abilityWindow, conn, 8f)) return;
        if (m.kind == NetFxKind.Dish)
        {
            if (!Allowed(dishWindow, conn, 60f)) return;
            if (m.netId != 0) m.netId = conn.identity != null ? conn.identity.netId : 0; // només del seu xef
        }
        // valors raonables (un client no pot omplir la pantalla de l'amfitrió)
        m.a = Mathf.Clamp(m.a, 0f, 30f);
        m.b = Mathf.Clamp(m.b, 0f, 30f);
        if (m.vec.sqrMagnitude > 900f) m.vec = m.vec.normalized * 30f;
        skipConn = conn;
        try { Apply(m); }
        catch (Exception e) { Debug.LogException(e); }
        finally { skipConn = null; }
    }

    // el netId de l'objecte de xarxa (0 si no n'és cap)
    public static uint IdOf(GameObject go)
    {
        if (go == null) return 0;
        return go.TryGetComponent(out NetworkIdentity ni) ? ni.netId : 0;
    }

    // client: des de l'OnStartClient
    public static void RegisterHandlers()
    {
        inGame = SceneManager.GetActiveScene().name == SceneNames.Game;
        NetworkClient.RegisterHandler<NetFxMsg>(OnFx, false);
    }

    // des de l'OnStopClient / OnStopServer
    public static void Clear()
    {
        localOnlyDepth = 0;
        applying = false;
        sentThisFrame = 0;
    }

    static void OnFx(NetFxMsg m)
    {
        if (NetworkServer.active || !inGame) return; // l'amfitrió ja l'ha fet
        applying = true;
        try { Apply(m); }
        catch (Exception e) { Debug.LogException(e); }
        finally { applying = false; }
    }

    static void Apply(NetFxMsg m)
    {
        switch (m.kind)
        {
            case NetFxKind.Explosion: Fx.Explosion(m.pos, m.a, m.b); break;
            case NetFxKind.FrostBurst: Fx.FrostBurst(m.pos, m.a); break;
            case NetFxKind.Hit: Fx.Hit(m.pos, m.vec, m.b > 0f); break;
            case NetFxKind.Poof: Fx.Poof(m.pos); break;
            case NetFxKind.Shockwave: Fx.Shockwave(m.pos, m.a, m.color); break;
            case NetFxKind.Scorch: Fx.Scorch(m.pos, m.a, m.b); break;
            // vec = direcció * abast
            case NetFxKind.FlameJet: Fx.FlameJet(m.pos, m.vec.normalized, m.vec.magnitude, m.a, m.b); break;
            case NetFxKind.IceShatter: Fx.IceShatter(m.pos, Mathf.RoundToInt(m.a)); break;
            case NetFxKind.Glass: Fx.Glass(m.pos, Mathf.RoundToInt(m.a)); break;
            case NetFxKind.Dust: Fx.Dust(m.pos); break;
            case NetFxKind.Sparkles: Fx.Sparkles(m.pos, m.color, Mathf.RoundToInt(m.a), m.b); break;
            case NetFxKind.Popup: HazardFx.Popup(m.pos, m.text, m.color, m.a); break;
            case NetFxKind.Shake: CameraFX.Shake(m.a, m.b); break;
            case NetFxKind.Sound: if (!string.IsNullOrEmpty(m.text)) AudioManager.Play(m.text, m.a, m.b); break;
            case NetFxKind.DamageNumber: DamageNumber.Spawn(m.pos, Mathf.RoundToInt(m.a), m.b > 0f); break;
            case NetFxKind.Burn:
                if (NetworkClient.spawned.TryGetValue(m.netId, out NetworkIdentity bi) && bi != null && bi.TryGetComponent(out Enemy be))
                    EnemyBurn.Apply(be, Mathf.Min(m.a, 30f));
                break;
            case NetFxKind.SpawnWarning: global::SpawnWarning.Show(m.pos, m.a); break;
            case NetFxKind.Ability:
                // l'amfitrió la reenvia tal qual (als altres clients, no al que l'ha fet) i la reprodueix
                // sense tornar a enviar els efectes de dins un per un
                Send(m.kind, m.pos, m.vec, m.a, m.b, m.color, null, m.netId);
                using (LocalOnly()) ChefAbility.PlayRemote(m.pos, m.vec, m.a, m.color, m.netId);
                break;
            case NetFxKind.Dish:
                Send(m.kind, m.pos, m.vec, m.a, m.b, m.color, null, m.netId); // com les habilitats: tal qual als altres clients
                using (LocalOnly()) NetDish.Play(m);
                break;
            case NetFxKind.Squash:
                if (NetworkClient.spawned.TryGetValue(m.netId, out NetworkIdentity ni) && ni != null)
                    Squash.Kick(ni.gameObject, m.vec.x, m.vec.y);
                break;
        }
    }
}
