using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using Mirror;

// client -> amfitrió: què fa ara el jugador d'aquest ordinador (0 res, 1 tria un plat, 2 té el menú de pausa)
public struct NetBusyMsg : NetworkMessage
{
    public byte state;
    public bool pending; // té plats per triar (pujar de nivell) encara que la pantalla no sigui oberta
}

// amfitrió -> clients: l'estat de cada jugador, 2 bits per lloc (lloc 0 = bits 0-1, lloc 1 = bits 2-3...)
public struct NetPauseMsg : NetworkMessage
{
    public byte states;
}

// =====================================================================
//  LA PAUSA EN LÍNIA
// =====================================================================
// Mentre algun jugador tria un plat (pujar de nivell, cofres, recepta perduda...) o té el menú de pausa
// obert, la partida s'atura per a TOTHOM: cada ordinador diu a l'amfitrió què fa el seu jugador,
// l'amfitrió ho ajunta i ho envia a tothom, i cada ordinador posa Time.timeScale = 0 mentre duri
// (Mirror fa servir el temps sense escala, la connexió segueix). Els altres veuen un rètol al mig:
// "J2 està triant un plat...".
//
// Les altres pantalles que aturen el joc (presentació del cap, cartells, pregunta del mode infinit,
// la mort, l'iris) fan "si no estava pausat, en acabar torno el temps a 1". Per no barallar-s'hi,
// aquesta pausa només torna el temps a 1 si l'ha aturat ella ('owed'), i encara així s'espera que
// cap d'aquestes pantalles sigui oberta.
// Sense xarxa (sol o cooperatiu local) no fa res: allà cada pantalla ja atura el joc.
public class NetPause : MonoBehaviour
{
    public const byte None = 0, Choosing = 1, Menu = 2;

    const float Keepalive = 1f;   // es torna a enviar l'estat cada segon (encara que no canviï)
    const float Expire = 5f;      // un estat que fa tanta estona que no arriba ja no compta

    class Remote { public int slot; public byte state; public bool pending; public float seen; }

    // amfitrió: el que diu cada client (per connexió)
    static readonly Dictionary<int, Remote> remotes = new Dictionary<int, Remote>();
    static byte lastBroadcast = 255;
    static float nextBroadcast;
    // client: el que diu l'amfitrió
    static byte received;
    static float receivedAt = -100f;
    static byte sentState = 255;
    static bool sentPending;
    static float nextSend;
    // aquest ordinador
    static byte localState;
    static byte combined;   // l'estat de tothom (amb el nostre al dia, sense esperar l'amfitrió)
    static bool owed;       // aquesta pausa ha posat el temps a 0 i l'ha de tornar a 1
    static NetPause instance;

    private GameObject banner;
    private TextMeshProUGUI bannerText;
    private string bannerShown;

    // la partida en línia està aturada (per algun jugador, aquest inclòs)
    public static bool Paused => NetGame.Active && !NetGame.RunEnded && combined != 0;

    // aturada només per aquesta pausa (cap altra pantalla d'aquest ordinador): s'hi pot obrir el menú de pausa
    public static bool PausedByNetOnly => Paused && !LocalScreenPaused();

    // tothom qui atura la partida està triant plats (ningú té el menú de pausa): un altre jugador també pot triar
    // els seus alhora, sense esperar que acabi el primer
    public static bool OnlyChoosing
    {
        get
        {
            if (!PausedByNetOnly) return false;
            for (int i = 0; i < PlayerRef.MaxPlayers; i++) if (StateOf(combined, i) == Menu) return false;
            return true;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Clear();
        owed = false;
        instance = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // en canviar d'escena o en tancar la connexió: ningú no atura res
    public static void Clear()
    {
        remotes.Clear();
        lastBroadcast = 255;
        nextBroadcast = 0f;
        received = 0;
        receivedAt = -100f;
        sentState = 255;
        sentPending = false;
        nextSend = 0f;
        localState = None;
        combined = 0;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Clear();
        if (scene.name == SceneNames.Game && instance == null)
            new GameObject("PausaEnLinia").AddComponent<NetPause>();
    }

    // ---------- REGISTRE (EstemNetworkManager) ----------

    public static void RegisterServerHandlers() { NetworkServer.RegisterHandler<NetBusyMsg>(OnBusy, false); }
    public static void RegisterHandlers() { NetworkClient.RegisterHandler<NetPauseMsg>(OnPauseMsg, false); }

    // amfitrió: un client ha marxat (si estava triant o tenia la pausa, la partida continua)
    public static void ServerDropped(int connectionId) { remotes.Remove(connectionId); }

    static void OnBusy(NetworkConnectionToClient conn, NetBusyMsg m)
    {
        if (conn == null || conn is LocalConnectionToClient) return;
        int slot = EstemNetworkManager.SlotOf(conn.connectionId);
        if (slot <= 0 || slot >= PlayerRef.MaxPlayers) return; // no és cap jugador de la sala
        if (!remotes.TryGetValue(conn.connectionId, out Remote r)) remotes[conn.connectionId] = r = new Remote();
        r.slot = slot;
        r.state = m.state <= Menu ? m.state : None;
        r.pending = m.pending;
        r.seen = Time.unscaledTime;
    }

    static void OnPauseMsg(NetPauseMsg m)
    {
        if (NetworkServer.active) return; // l'amfitrió ja ho sap
        received = m.states;
        receivedAt = Time.unscaledTime;
    }

    // amfitrió (WaveSpawner): algun client té una pantalla oberta o plats pendents.
    // 'choosing' = algú tria (o ha de triar) plats; si només és el menú de pausa, false
    public static bool RemoteBusy(out bool choosing)
    {
        choosing = false;
        bool any = false;
        float now = Time.unscaledTime;
        foreach (Remote r in remotes.Values)
        {
            if (now - r.seen > Expire) continue;
            if (r.state != None || r.pending) any = true;
            if (r.state == Choosing || r.pending) choosing = true;
        }
        return any;
    }

    // amfitrió: hi ha algun client a la partida
    public static bool HasRemotePlayers
    {
        get
        {
            foreach (NetworkConnectionToClient c in NetworkServer.connections.Values)
                if (c != null && !(c is LocalConnectionToClient)) return true;
            return false;
        }
    }

    // client de mòbil que surt del joc: es diu a l'amfitrió que ja no atura ningú (si no, els altres s'esperarien 'Expire').
    // Ha de sortir ara mateix (potser ja no hi ha cap més fotograma): directe al transport i pel canal no fiable, que no
    // espera el final del fotograma. Uns quants cops, per si se'n perd algun. Si té un plat a mig triar es diu igualment:
    // el joc continua, però l'amfitrió no canvia de sala fins que torna o caduca
    public static void AvisaQueMarxo()
    {
        if (NetworkServer.active || !NetworkClient.isConnected || instance == null) return;
        sentState = 255; // en tornar es diu de seguida el que faci el jugador
        nextSend = 0f;
        try
        {
            using (NetworkWriterPooled msg = NetworkWriterPool.Get())
            using (NetworkWriterPooled paquet = NetworkWriterPool.Get())
            {
                NetworkMessages.Pack(new NetBusyMsg { state = None, pending = BoonManager.AnyBusy }, msg);
                Batcher b = new Batcher(Transport.active.GetBatchThreshold(Channels.Unreliable));
                b.AddMessage(msg.ToArraySegment(), NetworkTime.localTime);
                if (!b.GetBatch(paquet)) return;
                for (int i = 0; i < 3; i++) Transport.active.ClientSend(paquet.ToArraySegment(), Channels.Unreliable);
                if (Transport.active is NetRelay sales) sales.Buida(); // per internet s'ajunta tot fins al final del fotograma
            }
        }
        catch (System.Exception e) { Debug.LogException(e); }
    }

    static int StateOf(byte states, int slot) { return (states >> (2 * slot)) & 3; }

    // una altra pantalla d'aquest ordinador ha aturat (o alentit) el joc i el tornarà a posar en marxa ella
    static bool LocalScreenPaused()
    {
        if (GamepadInput.CustomScreens > 0 || Iris.Busy || PlayerHealth.IsDying) return true;
        WaveSpawner ws = WaveSpawner.Instance;
        return ws != null && ws.actManager != null && ws.actManager.PausedForTitle;
    }

    // ---------- CADA FOTOGRAMA ----------

    void Awake() { instance = this; }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        // l'escena se'n va: si el temps l'havíem aturat nosaltres, la nova comença en marxa
        if (owed) { owed = false; Time.timeScale = 1f; }
        Clear();
    }

    // al final del fotograma: les pantalles que s'obren o es tanquen (i tornen el temps a 1) ja ho han fet
    void LateUpdate()
    {
        if (!NetGame.Active)
        {
            if (combined != 0 || remotes.Count > 0) Clear();
            Release();
            ShowBanner(null);
            return;
        }

        localState = PauseMenu.IsOpen ? Menu : BoonManager.AnyOffering ? Choosing : None;
        float now = Time.unscaledTime;

        if (NetworkServer.active)
        {
            byte all = (byte)(localState & 3);
            foreach (Remote r in remotes.Values)
                if (now - r.seen <= Expire) all |= (byte)((r.state & 3) << (2 * r.slot));
            combined = all;
            if (all != lastBroadcast || now >= nextBroadcast)
            {
                lastBroadcast = all;
                nextBroadcast = now + Keepalive;
                NetPauseMsg m = new NetPauseMsg { states = all };
                foreach (NetworkConnectionToClient c in NetworkServer.connections.Values)
                    if (c != null && !(c is LocalConnectionToClient) && c.isReady) c.Send(m);
            }
        }
        else
        {
            bool pending = BoonManager.AnyBusy;
            if (NetworkClient.isConnected && !CicleVida.Fora && (localState != sentState || pending != sentPending || now >= nextSend))
            {
                sentState = localState;
                sentPending = pending;
                nextSend = now + Keepalive;
                NetworkClient.Send(new NetBusyMsg { state = localState, pending = pending });
            }
            byte all = now - receivedAt <= Expire ? received : (byte)0;
            int my = NetGame.MySlot;
            if (my > 0 && my < PlayerRef.MaxPlayers)
                all = (byte)((all & ~(3 << (2 * my))) | (localState << (2 * my))); // el nostre, sense esperar l'amfitrió
            else if (localState != None) all |= (byte)(localState << 6); // encara no sabem el lloc: que compti igualment
            combined = all;
        }

        // la partida s'ha acabat (game over o victòria): ja no s'atura res, tothom va cap a la pantalla final
        if (NetGame.RunEnded) { Release(); ShowBanner(null); return; }
        Apply(combined != 0);
        UpdateBanner();
    }

    static void Apply(bool paused)
    {
        if (paused)
        {
            if (PlayerHealth.IsDying || Iris.Busy) return; // la càmera lenta de la mort i el canvi d'escena manen
            if (Time.timeScale != 0f) { Time.timeScale = 0f; owed = true; }
        }
        else Release();
    }

    // torna el temps a 1 si l'havia aturat aquesta pausa (i cap altra pantalla d'aquí no el té aturat)
    static void Release()
    {
        if (!owed || LocalScreenPaused()) return;
        owed = false;
        Time.timeScale = 1f;
    }

    // ---------- EL RÈTOL: "J2 està triant un plat..." ----------

    void UpdateBanner()
    {
        // qui està ocupat ja veu la seva pantalla (els plats o el menú)
        if (localState != None) { ShowBanner(null); return; }
        int my = NetGame.MySlot;
        StringBuilder sb = null;
        for (int i = 0; i < PlayerRef.MaxPlayers; i++)
        {
            if (i == my) continue;
            int st = StateOf(combined, i);
            if (st == None) continue;
            if (sb == null) sb = new StringBuilder(); else sb.Append('\n');
            sb.Append(PlayerControls.LabelFor(i)).Append(st == Menu ? " ha posat pausa" : " està triant un plat...");
        }
        ShowBanner(sb != null ? sb.ToString() : null);
    }

    void ShowBanner(string text)
    {
        if (text == bannerShown) return;
        bannerShown = text;
        if (text == null)
        {
            if (banner != null) banner.SetActive(false);
            return;
        }
        if (banner == null) BuildBanner();
        banner.SetActive(true);
        bannerText.text = text;
    }

    void BuildBanner()
    {
        banner = new GameObject("RetolPausa", typeof(Canvas), typeof(CanvasScaler));
        banner.transform.SetParent(transform, false);
        Canvas cv = banner.GetComponent<Canvas>();
        cv.renderMode = RenderMode.ScreenSpaceOverlay;
        cv.sortingOrder = 450; // per sobre del joc, per sota del menú de pausa
        CanvasScaler sc = banner.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f);
        sc.matchWidthOrHeight = 0.5f;
        if (Plataforma.Tactil) sc.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        RectTransform box = MenuScreens.Rect(banner.transform, "Fons", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        box.sizeDelta = new Vector2(760f, 190f);
        Image bg = box.gameObject.AddComponent<Image>();
        bg.color = new Color(0.06f, 0.04f, 0.06f, 0.78f);
        bg.raycastTarget = false;

        EndScreenUI.CreateText(box, "Titol", "PAUSA", 44f, new Vector2(0.5f, 0.78f), new Vector2(700f, 60f),
            new Color(1f, 0.8f, 0.3f), true).raycastTarget = false;
        bannerText = MenuScreens.Text(box, "", 38f, new Vector2(0.5f, 0.38f), Vector2.zero, new Vector2(720f, 120f), Color.white, false);
    }
}
