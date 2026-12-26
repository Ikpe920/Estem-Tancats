using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using UnityEngine;
using Mirror;
using Mirror.Discovery;

// el que respon una sala quan algú la busca a la xarxa local
public struct RoomInfoMessage : NetworkMessage
{
    public long serverId;  // per no repetir la mateixa sala si respon per dues xarxes
    public string name;    // el nom que li ha posat l'amfitrió
    public int players;
    public int maxPlayers;
    public bool inGame;    // ja ha començat (o s'acaba d'acabar): no s'hi pot entrar
    public ushort port;    // el port del joc (KCP)
    public NumeroVersio versio; // sempre l'últim (vegeu NetVersio)
}

// la pregunta de qui busca sales (els jocs antics l'envien buida)
public struct RoomAskMessage : NetworkMessage
{
    public NumeroVersio versio;
}

// =====================================================================
//  CERCADOR DE SALES (Mirror Discovery, UDP broadcast al port DiscoveryPort)
// =====================================================================
// L'amfitrió "anuncia" la sala: escolta les preguntes que arriben al port de descoberta i respon amb el nom,
// els jugadors i si ja ha començat. Els que volen jugar pregunten cada segon a tota la xarxa local
// (255.255.255.255 i també l'adreça de difusió de cada xarxa: així també passa per les VPN tipus ZeroTier/Radmin).
// Viu en un objecte propi (no al gestor de xarxa): al menú encara no n'hi ha cap.
public class RoomDiscovery : NetworkDiscoveryBase<RoomAskMessage, RoomInfoMessage>
{
    public const int DiscoveryPort = 47777;       // UDP: cal obrir-lo al tallafocs (amb el 7777)
    const long Handshake = 0x45535445_4D544E43;   // "ESTEMTNC": només responem a aquest joc
    const float AskEvery = 1f;                    // cada quan es pregunta
    const float ForgetAfter = 3.5f;               // una sala que no respon en aquest temps desapareix
    public const int MaxNameLength = 20;

    public class Room
    {
        public long id;
        public string name;
        public string address;
        public ushort port;
        public int players;
        public int maxPlayers;
        public bool inGame;
        public int versio;
        public float seen;
        public bool Full => players >= maxPlayers;
        public bool AltraVersio => versio != NetVersio.Protocol;
        public bool Joinable => !AltraVersio && !inGame && !Full;
    }

    static RoomDiscovery instance;
    static readonly List<Room> rooms = new List<Room>();

    public static bool Browsing { get; private set; }
    public static bool Advertising { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
        rooms.Clear();
        Browsing = false;
        Advertising = false;
    }

    static RoomDiscovery Ensure()
    {
        if (instance != null) return instance;
        GameObject go = new GameObject("CercaSales");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<RoomDiscovery>();
        return instance;
    }

    void Awake()
    {
        secretHandshake = Handshake;
        serverBroadcastListenPort = DiscoveryPort;
        enableActiveDiscovery = false; // les preguntes les fem nosaltres (més sovint i per a cada xarxa)
    }

    // ---------- PER AL MENÚ ----------

    // les sales trobades (les que fa massa que no responen ja no hi són)
    public static List<Room> Rooms
    {
        get
        {
            float now = Time.unscaledTime;
            rooms.RemoveAll(r => now - r.seen > ForgetAfter);
            return rooms;
        }
    }

    // comença a buscar sales (fins a StopBrowsing)
    public static void Browse()
    {
        if (!SupportedOnThisPlatform) return;
        RoomDiscovery d = Ensure();
        rooms.Clear();
        Advertising = false;
        try
        {
            d.StartDiscovery(); // tanca l'anunci, si n'hi havia
            Browsing = true;
            // a Windows, un "port tancat" (p. ex. preguntar a aquest mateix ordinador sense cap sala) faria fallar
            // la recepció següent: SIO_UDP_CONNRESET = no
            try { d.clientUdpClient.Client.IOControl(-1744830452, new byte[] { 0, 0, 0, 0 }, null); } catch (Exception) { }
            d.InvokeRepeating(nameof(Ask), 0f, AskEvery); // StopDiscovery ho atura (CancelInvoke)
        }
        catch (Exception e)
        {
            Browsing = false;
            Debug.LogWarning("No es poden buscar sales: " + e.Message);
        }
    }

    public static void StopBrowsing()
    {
        if (instance != null && Browsing) instance.StopDiscovery();
        Browsing = false;
        rooms.Clear();
    }

    // l'amfitrió: respondre als que busquen (es diu a l'EstemNetworkManager en crear la partida)
    public static void Advertise()
    {
        if (!SupportedOnThisPlatform || NetRelay.EnUs) return; // (a les sales per internet s'hi entra amb el codi)
        RoomDiscovery d = Ensure();
        Browsing = false;
        rooms.Clear();
        try
        {
            d.AdvertiseServer();
            Advertising = true;
        }
        catch (Exception e)
        {
            // p. ex. una altra sala ja escolta el port en aquest mateix ordinador: la partida funciona igual (per IP)
            Advertising = false;
            Debug.LogWarning("No es pot anunciar la sala (port " + DiscoveryPort + "): " + e.Message);
        }
    }

    public static void StopAdvertising()
    {
        if (instance != null && Advertising) instance.StopDiscovery();
        Advertising = false;
    }

    // al mòbil, en tornar d'una bona estona en segon pla: sòcols nous, per si el sistema ha tancat els vells
    public static void Refresca()
    {
        if (Browsing) Browse();
        else if (NetworkServer.active) Advertise();
    }

    // el nom d'una sala, net (sense etiquetes de text ric ni salts de línia)
    public static string CleanName(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        System.Text.StringBuilder b = new System.Text.StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (c == '<' || c == '>' || char.IsControl(c)) continue;
            b.Append(c);
            if (b.Length >= MaxNameLength) break;
        }
        return b.ToString().Trim();
    }

    // ---------- AMFITRIÓ ----------

    protected override RoomInfoMessage ProcessRequest(RoomAskMessage request, IPEndPoint endpoint)
    {
        // (corre al fil principal: Unity hi torna després de cada await)
        // un joc antic no entén el número: se li diu amb el nom de la sala, i com si ja hagués començat (no hi pot entrar)
        bool antic = request.versio.numero == 0;
        return new RoomInfoMessage
        {
            serverId = ServerId,
            name = antic ? "ACTUALITZA EL JOC" : NetGame.RoomName,
            players = Mathf.Max(1, NetGame.PlayerCount),
            maxPlayers = PlayerRef.MaxPlayers,
            inGame = antic || !NetworkServer.active || NetGame.Started || NetGame.RunEnded,
            port = NetGame.Port,
            versio = NumeroVersio.Meva,
        };
    }

    // ---------- QUI BUSCA ----------

    // pregunta a tothom: a 255.255.255.255 i a l'adreça de difusió de cada xarxa d'aquest ordinador
    void Ask()
    {
        if (clientUdpClient == null) return;
        byte[] data;
        using (NetworkWriterPooled writer = NetworkWriterPool.Get())
        {
            writer.WriteLong(secretHandshake);
            writer.Write(new RoomAskMessage { versio = NumeroVersio.Meva });
            data = writer.ToArray();
        }
        foreach (IPAddress a in BroadcastAddresses())
        {
            try { clientUdpClient.Send(data, data.Length, new IPEndPoint(a, serverBroadcastListenPort)); }
            catch (Exception) { } // una xarxa que no deixa enviar: les altres sí
        }
    }

    static List<IPAddress> BroadcastAddresses()
    {
        List<IPAddress> list = new List<IPAddress> { IPAddress.Broadcast };
        // al mòbil: si comparteix el Wi-Fi, 255.255.255.255 se'n va per les dades mòbils; cal l'adreça de la seva xarxa
        List<XarxaLocal.Adreca> mobil = XarxaLocal.Adreces();
        if (mobil != null)
        {
            foreach (XarxaLocal.Adreca a in mobil) if (!list.Contains(a.difusio)) list.Add(a.difusio);
            return list;
        }
        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (UnicastIPAddressInformation u in ni.GetIPProperties().UnicastAddresses)
                {
                    if (u.Address.AddressFamily != AddressFamily.InterNetwork || u.IPv4Mask == null) continue;
                    byte[] ip = u.Address.GetAddressBytes();
                    byte[] mask = u.IPv4Mask.GetAddressBytes();
                    if (ip.Length != 4 || mask.Length != 4) continue;
                    byte[] bc = new byte[4];
                    for (int i = 0; i < 4; i++) bc[i] = (byte)(ip[i] | ~mask[i]);
                    IPAddress b = new IPAddress(bc);
                    if (!list.Contains(b)) list.Add(b);
                }
            }
        }
        catch (Exception) { } // alguna plataforma no ho deixa saber: amb 255.255.255.255 n'hi ha prou a casa
        // i aquest mateix ordinador (per provar-ho amb dues finestres)
        if (!list.Contains(IPAddress.Loopback)) list.Add(IPAddress.Loopback);
        return list;
    }

    protected override void ProcessResponse(RoomInfoMessage response, IPEndPoint endpoint)
    {
        if (!Browsing || endpoint == null) return;
        string name = CleanName(response.name);
        if (name.Length == 0) name = "Sala sense nom";
        Room r = rooms.Find(x => x.id == response.serverId);
        if (r == null)
        {
            r = new Room { id = response.serverId, address = endpoint.Address.ToString() };
            rooms.Add(r);
        }
        else if (IPAddress.IsLoopback(IPAddress.Parse(r.address)) && !IPAddress.IsLoopback(endpoint.Address))
            r.address = endpoint.Address.ToString(); // millor l'adreça de la xarxa que "localhost"
        r.name = name;
        r.port = response.port == 0 ? NetGame.Port : response.port;
        r.players = Mathf.Max(0, response.players);
        r.maxPlayers = Mathf.Max(1, response.maxPlayers);
        r.inGame = response.inGame;
        r.versio = response.versio.numero;
        r.seen = Time.unscaledTime;
    }
}
