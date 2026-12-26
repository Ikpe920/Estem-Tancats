using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Mirror;

// l'estat de la sala que l'amfitrió envia a tothom cada cop que canvia
public struct LobbyInfoMessage : NetworkMessage
{
    public int players;
    public bool started;
    public int leftSlot;    // el jugador que acaba de marxar (-1 = cap)
    public Vector2 leftPos; // on era el seu xef (per a l'avís)
    public string roomName; // el nom de la sala
    public int you;         // el número de jugador de qui el rep
    public int chef0, chef1, chef2, chef3; // el xef de cada lloc (-1 = buit)
}

// un jugador de la sala ha triat xef (client -> amfitrió)
public struct LobbyChefMessage : NetworkMessage
{
    public int chef;
    public int outfit;
}

// =====================================================================
//  EL GESTOR DE XARXA DEL JOC (Mirror; KCP al port 7777 a la xarxa local, NetRelay per internet)
// =====================================================================
// Es crea en temps d'execució (no és a cap escena) i sobreviu als canvis d'escena.
// No hi ha cap prefab de jugador: el jugador de l'escena de cada ordinador es converteix en objecte de xarxa;
// a l'amfitrió, els jugadors remots són "intermediaris" (NetPlayer.CreateProxy) i als clients, "fantasmes".
// Fase 2: només la sala i veure's moure. Les onades i els enemics només corren a l'amfitrió.
public class EstemNetworkManager : NetworkManager
{
    public static EstemNetworkManager Instance => singleton as EstemNetworkManager;
    public static int LobbyPlayers { get; private set; }
    // l'amfitrió ja ha començat la partida
    public static bool GameStarted { get; private set; }
    // s'està tancant la connexió d'aquest ordinador (els fantasmes no diuen "ha marxat")
    public static bool Stopping { get; private set; }

    // servidor: el número de jugador (0..3) de cada connexió; l'amfitrió és el 0
    static readonly Dictionary<int, int> slots = new Dictionary<int, int>();
    static string currentScene = "";
    // el xef (i el vestit) de cada lloc de la sala: al servidor, els de veritat; als clients, els que diu l'amfitrió
    static readonly int[] chefs = { -1, -1, -1, -1 };
    static readonly int[] outfits = new int[4];
    // client: el nostre número de jugador (-1 = encara no ens han acceptat)
    public static int MySlot { get; private set; } = -1;

    private Transport perInternet, perXarxaLocal; // (al navegador, el segon no hi és)
    private bool leaving;          // hem marxat nosaltres (no és una desconnexió inesperada)
    private bool clientConnected;  // el client ha arribat a connectar
    private bool gotLobbyInfo;     // l'amfitrió ens ha acceptat a la sala
    private string joinAddress = "";
    private bool raiseNextFrame;   // tornar a avisar el menú quan Mirror hagi acabat de tancar
    private bool timedOut;         // el client ha deixat de rebre res de l'amfitrió (no l'ha tancat ell)
    private string avisVersio;     // l'amfitrió té una altra versió del joc: el que es dirà en tancar
    private bool menuAfterLoad;    // la connexió s'ha perdut mentre es carregava el joc: en acabar, al menú

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetLobbyStatics()
    {
        LobbyPlayers = 0;
        GameStarted = false;
        Stopping = false;
        slots.Clear();
        currentScene = "";
        ClearChefs();
        MySlot = -1;
    }

    static void ClearChefs()
    {
        for (int i = 0; i < chefs.Length; i++) { chefs[i] = -1; outfits[i] = 0; }
    }

    // servidor: el número de jugador d'una connexió (-1 = cap)
    public static int SlotOf(int connectionId) { return slots.TryGetValue(connectionId, out int s) ? s : -1; }

    public static int ChefOfSlot(int slot) { return slot >= 0 && slot < chefs.Length ? chefs[slot] : -1; }

    // el gestor (el crea si encara no n'hi ha cap)
    public static EstemNetworkManager Ensure()
    {
        if (Instance != null) return Instance;

        // es configura apagat: el transport llegeix la configuració al seu Awake
        GameObject go = new GameObject("Xarxa");
        go.SetActive(false);
        NetRelay relay = go.AddComponent<NetRelay>();
        kcp2k.KcpTransport kcp = null;
        if (!Plataforma.Web) // un navegador només pot jugar per internet
        {
            kcp = go.AddComponent<kcp2k.KcpTransport>();
            kcp.Port = NetGame.Port;
        }
        EstemNetworkManager m = go.AddComponent<EstemNetworkManager>();
        m.perInternet = relay;
        m.perXarxaLocal = kcp;
        m.transport = kcp != null ? (Transport)kcp : relay;
        m.authenticator = go.AddComponent<VersioAuthenticator>(); // només s'hi entra amb la mateixa versió del joc
        m.playerPrefab = null;
        m.autoCreatePlayer = false;              // els jugadors els afegim a mà (OnClientSceneChanged)
        m.maxConnections = PlayerRef.MaxPlayers; // l'amfitrió també compta
        m.dontDestroyOnLoad = true;
        m.runInBackground = true;                // la finestra que no té el focus també ha de seguir
        m.offlineScene = "";
        m.onlineScene = "";
        go.SetActive(true);
        return m;
    }

    public override void Awake()
    {
        base.Awake();
        if (singleton != this) return;
        currentScene = SceneManager.GetActiveScene().name;
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
    }

    public override void OnDestroy()
    {
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        base.OnDestroy();
    }

    public override void Update()
    {
        base.Update();
        // (aquí i no quan arriba el missatge: Mirror encara n'està llegint)
        if (avisVersio != null && !leaving && NetworkClient.active && !NetworkServer.active) NetworkClient.Disconnect();
        // no hi ha hagut manera d'obrir la sala per internet
        if (NetRelay.HaFallat && NetRelay.EnUs && NetworkServer.active)
        {
            string motiu = NetRelay.Motiu;
            Shutdown();
            NetGame.StatusMessage = motiu;
        }
        if (raiseNextFrame)
        {
            raiseNextFrame = false;
            NetGame.RaiseLobbyChanged();
        }
    }

    // ---------- API (la fa servir NetGame) ----------

    // per quin camí anirà la partida que ve (amb l'anterior ja tancada)
    void TriaTransport(bool internet)
    {
        transport = internet || perXarxaLocal == null ? perInternet : perXarxaLocal;
        Transport.active = transport;
    }

    public void HostGame(bool internet)
    {
        if (NetGame.Active) Shutdown();
        TriaTransport(internet);
        ResetLobby();
        leaving = false;
        Stopping = false;
        NetGame.RunEnded = false;
        NetGame.StatusMessage = null;
        try
        {
            StartHost();
        }
        catch (Exception e)
        {
            // normalment, el port ja l'està fent servir una altra partida en aquest ordinador
            Debug.LogException(e);
            leaving = true;
            try { if (NetworkClient.active) StopClient(); } catch (Exception e2) { Debug.LogException(e2); }
            NetworkServer.Shutdown();
            RoomDiscovery.StopAdvertising();
            ResetLobby();
            NetGame.StatusMessage = NetRelay.EnUs ? "No s'ha pogut crear la partida"
                : "No s'ha pogut crear la partida (el port " + NetGame.Port + " ja està ocupat?)";
        }
        NetGame.RaiseLobbyChanged();
    }

    public void JoinGame(string address, bool internet)
    {
        if (NetGame.Active) Shutdown();
        TriaTransport(internet);
        ResetLobby();
        leaving = false;
        Stopping = false;
        clientConnected = false;
        gotLobbyInfo = false;
        timedOut = false;
        avisVersio = null;
        menuAfterLoad = false;
        NetGame.RunEnded = false;
        joinAddress = string.IsNullOrWhiteSpace(address) ? "localhost" : address.Trim();
        NetGame.StatusMessage = null;
        networkAddress = joinAddress;
        try
        {
            StartClient();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            leaving = true;
            try { NetworkClient.Shutdown(); } catch (Exception e2) { Debug.LogException(e2); }
            NetGame.StatusMessage = "No s'ha pogut connectar a " + joinAddress;
        }
        NetGame.RaiseLobbyChanged();
    }

    // només l'amfitrió: tothom passa a l'escena del joc
    public void StartGame()
    {
        if (!NetworkServer.active) return;
        GameStarted = true;
        NetGame.RunEnded = false;
        ResetRunState();
        BroadcastLobby();
        ServerChangeScene(SceneNames.Game);
    }

    // surt de la partida en línia (sigui amfitrió o client)
    public void Shutdown()
    {
        leaving = true;
        Stopping = true;
        if (mode == NetworkManagerMode.Host) StopHost();
        else if (mode == NetworkManagerMode.ServerOnly) StopServer();
        else if (NetworkClient.active) StopClient();
        RoomDiscovery.StopAdvertising();
        ResetLobby();
        NetGame.RaiseLobbyChanged();
        raiseNextFrame = true;
    }

    // al mòbil: hem tornat al joc quan la connexió ja s'havia perdut (CicleVida). Es tanca ara, sense esperar que se n'adoni
    // el transport (podria trigar 10 s més, amb la partida congelada). Torna l'avís que s'ha posat, o null
    public string TornaDespresDeMolt(bool teniaCompanys)
    {
        string scene = SceneManager.GetActiveScene().name;
        bool loading = loadingSceneAsync != null;
        bool host = NetworkServer.active;
        string msg = host ? "Has estat massa estona fora del joc: la partida s'ha acabat per a tothom"
                          : "Has estat massa estona fora del joc i s'ha perdut la connexió";
        if (host && (!teniaCompanys || (!loading && (scene != SceneNames.Game || NetGame.RunEnded))))
        {
            // ningú no hi perd res: la sala (o la pantalla final, o la partida que jugàvem sols) continua oberta
            foreach (NetworkConnectionToClient c in new List<NetworkConnectionToClient>(NetworkServer.connections.Values))
                if (c != null && !(c is LocalConnectionToClient)) c.Disconnect();
            if (!teniaCompanys || scene != SceneNames.MainMenu) return null;
            msg = "Has estat massa estona fora del joc i els altres han sortit de la sala";
        }
        else if (host && !loading)
        {
            // com "Tancar la partida": la connexió es tanca en canviar d'escena
            Iris.LoadScene(SceneNames.MainMenu);
        }
        else
        {
            Shutdown();
            if (loading) menuAfterLoad = true;
            else if (scene == SceneNames.Game && !NetGame.RunEnded)
            {
                Time.timeScale = 1f;
                Iris.LoadScene(SceneNames.MainMenu);
            }
            // (a la pantalla final s'hi queda, amb l'avís: EndScreenOnline)
        }
        NetGame.StatusMessage = msg;
        return msg;
    }

    static void ResetLobby()
    {
        slots.Clear();
        LobbyPlayers = 0;
        GameStarted = false;
        ClearChefs();
        MySlot = -1;
    }

    // a la sala, aquest ordinador ha canviat de xef: l'amfitrió el desa i n'avisa tothom
    public void SendChef()
    {
        int c = NetGame.LocalChef;
        int o = ChefRoster.OutfitOf(c);
        if (NetworkServer.active)
        {
            chefs[0] = c;
            outfits[0] = o;
            BroadcastLobby();
        }
        else if (NetworkClient.isConnected)
            NetworkClient.Send(new LobbyChefMessage { chef = c, outfit = o });
    }

    // servidor: un client ha triat xef
    void OnChefMessage(NetworkConnectionToClient conn, LobbyChefMessage msg)
    {
        if (!slots.TryGetValue(conn.connectionId, out int slot)) return;
        chefs[slot] = msg.chef >= 0 && msg.chef < ChefRoster.All.Length ? msg.chef : 0;
        outfits[slot] = msg.outfit >= 0 && msg.outfit < ChefRoster.Outfits.Length ? msg.outfit : 0;
        BroadcastLobby();
    }

    // una partida nova (ni caps seguits ni repte del dia: en línia, la partida normal)
    static void ResetRunState()
    {
        RunStats.Reset();
        BossRush.Active = false;
        DailyChallenge.Active = false;
        Time.timeScale = 1f;
    }

    // ---------- CANVIS D'ESCENA ----------

    // una de les pantalles de final de partida (Game Over o victòria)
    public static bool IsEndScene(string scene) { return scene == SceneNames.GameOver || scene == SceneNames.Win; }

    // sortir de l'escena del joc ("sortir al menú"...) és deixar la partida en línia; però en acabar-se la partida,
    // tothom passa a la pantalla final sense tallar la connexió (l'amfitrió hi pot fer "Tornar a jugar")
    void OnActiveSceneChanged(Scene from, Scene to)
    {
        string previous = currentScene;
        currentScene = to.name;
        bool fromRun = previous == SceneNames.Game || IsEndScene(previous);
        bool toEnd = IsEndScene(to.name) && NetGame.RunEnded;
        if (fromRun && to.name != SceneNames.Game && !toEnd && NetGame.Active && !leaving)
            Shutdown();
        // s'ha acabat de carregar el joc d'una partida que ja no hi és: cap al menú (si no, seria una partida sola)
        if (menuAfterLoad && to.name == SceneNames.Game && !NetGame.Active)
        {
            menuAfterLoad = false;
            Iris.LoadScene(SceneNames.MainMenu);
        }
    }

    public override void OnClientChangeScene(string newSceneName, SceneOperation sceneOperation, bool customHandling)
    {
        // ens fa canviar d'escena sense haver dit la versió: és un joc d'abans d'haver-hi el número (com a OnLobbyInfo)
        if (!NetworkServer.active && avisVersio == null && (NetworkClient.connection == null || !NetworkClient.connection.isAuthenticated)) AltraVersio(0);
        base.OnClientChangeScene(newSceneName, sceneOperation, customHandling);
        // el client que s'hi ha unit comença una partida neta (l'amfitrió ja ho ha fet a StartGame)
        if (newSceneName == SceneNames.Game) NetGame.RunEnded = false;
        if (newSceneName == SceneNames.Game && !NetworkServer.active)
        {
            ResetRunState();
            NetCombat.Stopped(); // res de la partida anterior (rètol d'espera, música del cap...) a la nova
        }
    }

    public override void OnClientSceneChanged()
    {
        base.OnClientSceneChanged(); // es posa "a punt"
        // a l'escena del joc, demanem el nostre jugador (també els que entren a mitja partida)
        if (SceneManager.GetActiveScene().name == SceneNames.Game && NetworkClient.ready
            && NetworkClient.localPlayer == null && NetworkClient.connection != null && NetworkClient.connection.identity == null)
            NetworkClient.AddPlayer();
    }

    // ---------- SERVIDOR ----------

    public override void OnStartServer()
    {
        // al navegador, Mirror no obre mai el transport de l'amfitrió (normalment no pot escoltar ningú); el nostre sí
        // que pot, perquè surt cap al servidor de sales (NetworkServer.Shutdown ja el tanca)
        if (Plataforma.Web && !Transport.active.ServerActive())
        {
            NetworkServer.maxConnections = maxConnections;
            Transport.active.ServerStart();
        }
        ResetLobby();
        NetSprites.Clear();
        NetWorld.ServerStarted();
        NetCombat.ServerStarted();
        NetFx.RegisterServerHandlers();
        NetGameState.RegisterServerHandlers();
        NetPause.RegisterServerHandlers();
        NetworkServer.RegisterHandler<LobbyChefMessage>(OnChefMessage);
        RoomDiscovery.Advertise(); // la sala surt a la llista dels altres
    }

    public override void OnStopServer()
    {
        RoomDiscovery.StopAdvertising();
        ResetLobby();
        NetFx.Clear();
        NetSprites.Clear();
        NetWorld.Stopped();
        NetCombat.Stopped();
        NetPause.Clear();
        raiseNextFrame = true;
    }

    // un client es posa "a punt" (també els que entren a mitja partida): primer la taula de dibuixos,
    // després Mirror li envia els objectes, i al final el posem al dia
    public override void OnServerReady(NetworkConnectionToClient conn)
    {
        NetSprites.SendTableTo(conn);
        base.OnServerReady(conn);
        NetWorld.ServerReady(conn);
        NetCombat.ServerReady(conn);
    }

    public override void OnServerConnect(NetworkConnectionToClient conn)
    {
        base.OnServerConnect(conn);
        int slot = conn is LocalConnectionToClient ? 0 : FreeSlot();
        // la sala és plena, o la partida s'acaba d'acabar (a la pantalla final no s'hi pot entrar)
        if (slot < 0 || (NetGame.RunEnded && !(conn is LocalConnectionToClient)))
        {
            conn.Disconnect();
            return;
        }
        slots[conn.connectionId] = slot;
        // l'amfitrió ja sap el seu xef; el d'un client arriba de seguida (LobbyChefMessage): mentrestant, el Xef
        chefs[slot] = conn is LocalConnectionToClient ? NetGame.LocalChef : 0;
        outfits[slot] = conn is LocalConnectionToClient ? ChefRoster.OutfitOf(chefs[slot]) : 0;
        BroadcastLobby();
    }

    public override void OnServerDisconnect(NetworkConnectionToClient conn)
    {
        // "J2 s'ha desconnectat" (abans de destruir el seu fantasma: els clients encara el veuen),
        // a la partida i a les pantalles finals (a la sala ja es veu el nombre de jugadors)
        int left = -1;
        Vector2 at = Vector2.zero;
        string scene = SceneManager.GetActiveScene().name;
        if (!(conn is LocalConnectionToClient) && slots.TryGetValue(conn.connectionId, out int s)
            && (scene == SceneNames.Game || IsEndScene(scene)) && !Stopping)
        {
            left = s;
            if (conn.identity != null) at = conn.identity.transform.position;
            if (NetworkClient.active) NetPlayer.LeftPopup(left, at, conn.identity != null);
        }
        NetPause.ServerDropped(conn.connectionId); // si estava triant un plat o tenia la pausa, ja no atura ningú
        if (slots.TryGetValue(conn.connectionId, out int gone) && gone >= 0 && gone < chefs.Length) chefs[gone] = -1;
        slots.Remove(conn.connectionId);
        BroadcastLobby(left, at);
        // destrueix el seu intermediari (PlayerRef el treu sol; els enemics en busquen un altre; si era l'últim
        // dret i els altres són a terra, l'amfitrió perd la partida: PlayerHealth.UpdateDown)
        base.OnServerDisconnect(conn);
    }

    // el primer número lliure per a un jugador que no és l'amfitrió (1..3)
    static int FreeSlot()
    {
        for (int s = 1; s < PlayerRef.MaxPlayers; s++)
            if (!slots.ContainsValue(s)) return s;
        return -1;
    }

    void BroadcastLobby(int leftSlot = -1, Vector2 leftPos = default)
    {
        LobbyPlayers = slots.Count;
        LobbyInfoMessage msg = new LobbyInfoMessage
        {
            players = LobbyPlayers, started = GameStarted, leftSlot = leftSlot, leftPos = leftPos,
            roomName = NetGame.RoomName, chef0 = chefs[0], chef1 = chefs[1], chef2 = chefs[2], chef3 = chefs[3],
        };
        // als clients de debò (l'amfitrió ja ho sap)
        foreach (NetworkConnectionToClient c in NetworkServer.connections.Values)
        {
            if (c == null || c is LocalConnectionToClient || !c.isAuthenticated) continue;
            msg.you = slots.TryGetValue(c.connectionId, out int s) ? s : -1;
            c.Send(msg);
        }
        NetGame.RaiseLobbyChanged();
    }

    public override void OnServerAddPlayer(NetworkConnectionToClient conn)
    {
        if (conn.identity != null) return;
        if (SceneManager.GetActiveScene().name != SceneNames.Game) return;
        PlayerHealth main = PlayerRef.Health;
        if (main == null)
        {
            Debug.LogWarning("Xarxa: no hi ha cap jugador a l'escena per crear el jugador en línia");
            return;
        }

        int slot = slots.TryGetValue(conn.connectionId, out int s) ? s : 0;
        GameObject go;
        if (conn is LocalConnectionToClient)
        {
            go = NetPlayer.PrepareLocal(main.gameObject); // l'amfitrió juga amb el seu jugador de sempre
        }
        else
        {
            // l'intermediari (el jugador remot de veritat a l'amfitrió) apareix al costat de l'amfitrió
            Vector2 pos = CoopLocal.FreeSpot(main.transform.position);
            go = NetPlayer.CreateProxy(main.gameObject, pos, slot);
        }
        if (go == null) return;

        NetPlayer np = go.GetComponent<NetPlayer>();
        if (np != null)
        {
            np.SetSlot(slot);
            // el xef que ha triat a la sala (després el mateix jugador el confirma amb CmdSetChef)
            if (chefs[slot] >= 0) np.ServerSetChef(chefs[slot], outfits[slot]);
        }
        NetworkServer.AddPlayerForConnection(conn, go, NetGame.PlayerAssetId);
    }

    // ---------- CLIENT ----------

    public override void OnStartClient()
    {
        Stopping = false;
        NetworkClient.RegisterHandler<LobbyInfoMessage>(OnLobbyInfo, false);
        NetworkClient.RegisterSpawnHandler(NetGame.PlayerAssetId, SpawnPlayer, UnspawnPlayer);
        NetFx.RegisterHandlers();
        NetSprites.RegisterHandlers();
        NetPause.RegisterHandlers();
        NetWorld.ClientStarted();
        NetCombat.ClientStarted();
        NetGame.RaiseLobbyChanged();
    }

    // el client ha trobat l'amfitrió; encara falta comparar les versions (VersioAuthenticator)
    public void ClientHaConnectat() { clientConnected = true; }

    // l'amfitrió té una altra versió del joc: es tanca al proper Update i OnClientDisconnect ho explica
    public void AltraVersio(int laSeva) { avisVersio = NetVersio.Avis(laSeva); }

    public override void OnClientConnect()
    {
        base.OnClientConnect(); // es posa "a punt" (sense jugador: encara som a la sala)
        clientConnected = true;
        if (!NetworkServer.active) SendChef(); // el xef que tenim triat (a la sala es pot canviar)
        NetGame.RaiseLobbyChanged();
    }

    void OnLobbyInfo(LobbyInfoMessage msg)
    {
        if (NetworkServer.active) return; // l'amfitrió ja té les dades de veritat
        // ens explica la sala sense haver dit la versió: és un joc d'abans d'haver-hi el número
        if (NetworkClient.connection == null || !NetworkClient.connection.isAuthenticated)
        {
            if (avisVersio == null) AltraVersio(0);
            return;
        }
        gotLobbyInfo = true;
        LobbyPlayers = msg.players;
        GameStarted = msg.started;
        MySlot = msg.you;
        chefs[0] = msg.chef0; chefs[1] = msg.chef1; chefs[2] = msg.chef2; chefs[3] = msg.chef3;
        string room = RoomDiscovery.CleanName(msg.roomName);
        if (room.Length > 0) NetGame.RoomName = room;
        string scene = SceneManager.GetActiveScene().name;
        if (msg.leftSlot >= 0 && (scene == SceneNames.Game || IsEndScene(scene)))
            NetPlayer.LeftPopup(msg.leftSlot, msg.leftPos, scene == SceneNames.Game && NetworkClient.localPlayer != null);
        NetGame.RaiseLobbyChanged();
    }

    public override void OnClientDisconnect()
    {
        base.OnClientDisconnect();
        if (leaving || NetworkServer.active) return;

        // no l'hem tancat nosaltres: s'explica al menú
        if (avisVersio != null) NetGame.StatusMessage = avisVersio;
        else if (!clientConnected) NetGame.StatusMessage = NetRelay.EnUs && NetRelay.Motiu != null ? NetRelay.Motiu : "No s'ha pogut connectar a " + joinAddress;
        else if (!gotLobbyInfo) NetGame.StatusMessage = "No s'ha pogut entrar a la sala (potser és plena, s'ha acabat o és d'una altra versió del joc)";
        else if (timedOut) NetGame.StatusMessage = "S'ha perdut la connexió amb l'amfitrió";
        else NetGame.StatusMessage = "L'amfitrió ha tancat la partida";
        leaving = true;
        Stopping = true;

        // de la partida o de la pantalla final, cap al menú (el temps i les pantalles a sobre es refan en carregar-lo)
        string scene = SceneManager.GetActiveScene().name;
        if (scene == SceneNames.Game || IsEndScene(scene))
        {
            Time.timeScale = 1f;
            Iris.LoadScene(SceneNames.MainMenu);
        }
        else if (loadingSceneAsync != null)
            menuAfterLoad = true; // encara s'està carregant el joc
    }

    public override void OnClientError(TransportError error, string reason)
    {
        base.OnClientError(error, reason);
        if (error == TransportError.Timeout) timedOut = true;
        Debug.LogWarning("Xarxa (client): " + error + " " + reason);
    }

    public override void OnStopClient()
    {
        Stopping = true;
        if (!NetworkServer.active)
        {
            ResetLobby();
            NetFx.Clear();
            NetSprites.Clear();
            NetWorld.Stopped();
            NetCombat.Stopped();
        }
        NetPause.Clear();
        NetGame.RaiseLobbyChanged();
        raiseNextFrame = true; // quan Mirror ja ho hagi tancat del tot (NetGame.Active == false)
    }

    // el servidor ens diu que hi ha un jugador: si és el nostre, el de l'escena; si no, un fantasma
    GameObject SpawnPlayer(SpawnMessage msg)
    {
        PlayerHealth local = PlayerRef.Health;
        if (local == null)
        {
            Debug.LogWarning("Xarxa: no hi ha cap jugador a l'escena");
            return null;
        }
        if (msg.isOwner) return NetPlayer.PrepareLocalFromServer(local.gameObject, msg.position);
        return NetPlayer.CreateGhost(local.gameObject, msg.position, 0);
    }

    void UnspawnPlayer(GameObject go)
    {
        if (go == null) return;
        NetPlayer np = go.GetComponent<NetPlayer>();
        if (np != null && np.IsGhost) Destroy(go);
        // el jugador de l'escena no es toca (marxa amb l'escena)
    }
}
