using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Threading;
using UnityEngine;
using Mirror;

// =====================================================================
//  JUGAR PER INTERNET: les sales amb codi
// =====================================================================
// El transport de Mirror per a les sales amb codi. Ningú no es connecta directament amb ningú: tots (l'amfitrió també)
// obren un WebSocket cap al servidor de sales (Tools/Servidor), que passa els missatges d'uns als altres. Per això
// funciona amb qualsevol Wi-Fi o amb dades mòbils, i també al navegador, que no pot fer servir el KCP de la xarxa local.
// El format dels missatges és a Tools/Servidor/src/index.js: si canvia, s'han de canviar tots dos.
// Les dades d'un jugador són paquets seguits de Mirror: [mida, 4 bytes][paquet].
public class NetRelay : Transport
{
    const string Servidor = "pendent.invalid"; // PENDENT: l'adreça del servidor de sales, quan tingui el nom definitiu
    public static string Url = "wss://" + Servidor;

    const byte Fet = 0, No = 1, Dades = 2, Entra = 3, Surt = 4, Viu = 9;
    const byte NoHiEs = 1, Plena = 2, CodiOcupat = 3;

    const string Lletres = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // sense I, O, 0 ni 1, que es confonen (les mateixes que al servidor)
    public const int MidaCodi = 5;

    const int MaxPaquet = 298000;      // com el KCP
    const int MaxEnviament = 500000;   // el servidor no accepta més d'un milió de bytes de cop
    const double EnviaCada = 0.03;     // s'ajunta tot el d'aquest temps: el pla gratuït compta els missatges
    const double MassaCallat = 15;     // un jugador que no diu res en aquest temps ja no hi és
    const double ObrirMax = 12;        // el que s'espera per connectar
    const double ReintentaCada = 3;    // l'amfitrió, si se li talla la connexió

    // la partida d'ara és per internet
    public static bool EnUs => active is NetRelay;
    // el codi de la sala ("" mentre l'amfitrió encara no la té oberta)
    public static string Codi { get; private set; } = "";
    // per què no s'ha pogut entrar (o obrir la sala)
    public static string Motiu { get; private set; }
    // l'amfitrió no ha pogut obrir la sala: l'EstemNetworkManager la tanca
    public static bool HaFallat { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Codi = ""; Motiu = null; HaFallat = false; }

    static double Ara => Time.realtimeSinceStartupAsDouble;

    private RelaySocket socket;
    private bool servidor, client;     // què som (mai totes dues coses: el jugador de l'amfitrió no passa per aquí)
    private bool obert;                // el servidor ens ha dit que sí
    private bool haviaObert;           // amfitrió: la sala ha arribat a estar oberta
    private string codi = "", clau = "";
    private double desDe, ultimEnviament, ultimaDada, properIntent;
    private readonly Cua cua = new Cua();                                   // client: el que s'ha d'enviar
    private readonly Dictionary<int, Convidat> convidats = new Dictionary<int, Convidat>();
    private readonly List<int> llista = new List<int>();
    private readonly Cua trama = new Cua();

    class Convidat { public readonly Cua cua = new Cua(); public double vist; }

    // un tros de memòria que creix
    class Cua
    {
        public byte[] b = new byte[4096];
        public int n;
        void Cal(int mes) { if (n + mes > b.Length) Array.Resize(ref b, Mathf.Max(b.Length * 2, n + mes)); }
        public void Byte(byte v) { Cal(1); b[n++] = v; }
        public void Int(int v) { Cal(4); b[n++] = (byte)v; b[n++] = (byte)(v >> 8); b[n++] = (byte)(v >> 16); b[n++] = (byte)(v >> 24); }
        public void Bytes(byte[] d, int des, int mida) { Cal(mida); Buffer.BlockCopy(d, des, b, n, mida); n += mida; }
        public void Paquet(ArraySegment<byte> s) { Int(s.Count); Bytes(s.Array, s.Offset, s.Count); }
    }

    // ---------- CODIS ----------

    // el que ha escrit el jugador, net (majúscules, i només lletres que hi puguin ser)
    public static string NetejaCodi(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        System.Text.StringBuilder t = new System.Text.StringBuilder(MidaCodi);
        foreach (char c in s.ToUpperInvariant())
            if (Lletres.IndexOf(c) >= 0 && t.Length < MidaCodi) t.Append(c);
        return t.ToString();
    }

    static string CodiNou()
    {
        byte[] g = Guid.NewGuid().ToByteArray();
        char[] c = new char[MidaCodi];
        for (int i = 0; i < MidaCodi; i++) c[i] = Lletres[g[i] % Lletres.Length];
        return new string(c);
    }

    // ---------- CONNEXIÓ ----------

    void Obre()
    {
        Tanca();
        obert = false;
        desDe = ultimaDada = Ara;
        string u = Url + "/sala/" + codi + (servidor ? "?rol=amfitrio&clau=" + clau : "");
        socket = RelaySocket.Crea();
        try { socket.Connecta(new Uri(u)); }
        catch (Exception e)
        {
            Debug.LogWarning("Sales: no es pot connectar: " + e.Message);
            Tanca();
        }
    }

    void Tanca()
    {
        RelaySocket s = socket;
        socket = null;
        obert = false;
        if (s != null) s.Tanca();
    }

    void Neteja()
    {
        Tanca();
        servidor = client = haviaObert = false;
        cua.n = 0;
        convidats.Clear();
        Codi = "";
    }

    // llegeix el que ha arribat; mentre es carrega una escena Mirror ens apaga, i s'espera a la cua
    void Llegeix()
    {
        RelaySocket s = socket;
        while (enabled && s != null && s == socket && s.Rep(out ArraySegment<byte> m))
            if (m.Count > 0) Missatge(m.Array, m.Offset, m.Count);
        // (primer el que havia arribat, després el tall)
        if (enabled && s != null && s == socket && s.Tancat) Tallat();
    }

    void Missatge(byte[] b, int o, int n)
    {
        int fi = o + n;
        byte tipus = b[o++];
        if (tipus == Viu) { ultimaDada = Ara; return; }
        if (tipus == Fet) { ShaObert(); return; }
        if (tipus == No) { Rebutjat(o < fi ? b[o] : (byte)0); return; }
        if (!obert) return;
        if (client)
        {
            if (tipus != Dades) return;
            ultimaDada = Ara;
            RelaySocket s = socket;
            while (s == socket && LlegeixPaquet(b, ref o, fi, out ArraySegment<byte> p)) OnClientDataReceived?.Invoke(p, Channels.Reliable);
            return;
        }
        ultimaDada = Ara;
        if (o >= fi) return;
        int id = b[o++];
        if (tipus == Entra)
        {
            if (convidats.ContainsKey(id)) return;
            convidats[id] = new Convidat { vist = Ara };
            OnServerConnectedWithAddress?.Invoke(id, "internet");
        }
        else if (tipus == Surt) Treu(id);
        else if (tipus == Dades)
        {
            if (!convidats.TryGetValue(id, out Convidat c)) return; // ja l'hem fet fora
            c.vist = Ara;
            while (convidats.TryGetValue(id, out Convidat encara) && encara == c && LlegeixPaquet(b, ref o, fi, out ArraySegment<byte> p))
                OnServerDataReceived?.Invoke(id, p, Channels.Reliable);
        }
    }

    static bool LlegeixPaquet(byte[] b, ref int o, int fi, out ArraySegment<byte> p)
    {
        p = default;
        if (fi - o < 4) return false;
        int n = b[o] | b[o + 1] << 8 | b[o + 2] << 16 | b[o + 3] << 24;
        o += 4;
        if (n <= 0 || n > fi - o) { o = fi; return false; }
        p = new ArraySegment<byte>(b, o, n);
        o += n;
        return true;
    }

    void ShaObert()
    {
        if (obert) return;
        obert = true;
        ultimaDada = Ara;
        Codi = codi;
        if (servidor) haviaObert = true;
        else OnClientConnected?.Invoke();
    }

    void Rebutjat(byte per)
    {
        if (servidor)
        {
            // aquest codi ja el té una altra sala: se'n prova un altre
            if (per == CodiOcupat) codi = CodiNou();
            Obre();
            return;
        }
        PerdClient(TransportError.Refused, per == NoHiEs ? "No hi ha cap sala oberta amb el codi " + codi
            : per == Plena ? "Aquesta sala és plena" : "No s'ha pogut entrar a la sala");
    }

    // s'ha tallat la connexió amb el servidor de sales
    void Tallat()
    {
        if (client)
        {
            PerdClient(obert ? TransportError.ConnectionClosed : TransportError.Unexpected,
                obert ? null : "No s'ha pogut connectar amb el servidor de sales: mira si tens internet");
            return;
        }
        Tanca();
        Codi = "";
        // els altres ja no hi són: la sala es torna a obrir amb el mateix codi i hi poden tornar a entrar
        foreach (int id in Ids()) Treu(id);
        if (!servidor) return;
        if (haviaObert) properIntent = Ara + ReintentaCada;
        else
        {
            Motiu = "No s'ha pogut obrir la sala: mira si tens internet";
            HaFallat = true;
        }
    }

    void PerdClient(TransportError error, string motiu)
    {
        Motiu = motiu;
        Neteja();
        OnClientError?.Invoke(error, motiu ?? "s'ha tallat la connexió");
        OnClientDisconnected?.Invoke();
    }

    void Treu(int id)
    {
        if (convidats.Remove(id)) OnServerDisconnected?.Invoke(id);
    }

    // una còpia: en treure'n un, la llista canvia
    List<int> Ids()
    {
        llista.Clear();
        llista.AddRange(convidats.Keys);
        return llista;
    }

    // ---------- ENVIAR ----------

    // envia ara mateix tot el que hi ha a la cua (si no, surt al final del fotograma)
    public void Buida()
    {
        if (!obert || socket == null) return;
        if (client)
        {
            if (cua.n == 0) return;
            trama.n = 0;
            trama.Byte(Dades);
            trama.Bytes(cua.b, 0, cua.n);
            cua.n = 0;
            EnviaTrama();
            return;
        }
        trama.n = 0;
        foreach (KeyValuePair<int, Convidat> c in convidats)
        {
            Cua q = c.Value.cua;
            if (q.n == 0) continue;
            if (trama.n > 0 && trama.n + q.n > MaxEnviament) EnviaTrama();
            if (trama.n == 0) trama.Byte(Dades);
            trama.Byte((byte)c.Key);
            trama.Int(q.n);
            trama.Bytes(q.b, 0, q.n);
            q.n = 0;
        }
        if (trama.n > 0) EnviaTrama();
    }

    void EnviaTrama()
    {
        ultimEnviament = Ara;
        socket.Envia(new ArraySegment<byte>(trama.b, 0, trama.n));
        trama.n = 0;
    }

    void AlFinal()
    {
        if (!obert || socket == null) return;
        double fa = Ara - ultimEnviament;
        if (fa < EnviaCada) return;
        Buida();
        // l'amfitrió sol a la sala no diu res: així la connexió no es tanca, i si s'ha mort, se n'adona
        if (servidor && Ara - ultimEnviament > 8) { trama.n = 0; trama.Byte(Viu); EnviaTrama(); }
    }

    // ---------- CLIENT ----------

    public override bool Available() => true;
    public override bool IsEncrypted => true;
    public override bool ClientConnected() => client && obert;

    public override void ClientConnect(string address)
    {
        Neteja();
        Motiu = null;
        HaFallat = false;
        client = true;
        codi = NetejaCodi(address);
        Obre();
    }

    public override void ClientSend(ArraySegment<byte> segment, int channelId = Channels.Reliable)
    {
        if (!client || !obert) return;
        if (cua.n + segment.Count + 4 > MaxEnviament) Buida();
        cua.Paquet(segment);
        OnClientDataSent?.Invoke(segment, channelId);
    }

    public override void ClientDisconnect()
    {
        if (!client) return;
        Buida();
        Neteja();
        OnClientDisconnected?.Invoke();
    }

    public override void ClientEarlyUpdate()
    {
        if (!client) return;
        Llegeix();
        if (!client) return;
        if (!enabled) { ultimaDada = Ara; return; } // carregant una escena: no s'ha llegit res
        if (!obert) { if (socket == null || Ara - desDe > ObrirMax) Tallat(); }
        else if (Ara - ultimaDada > MassaCallat) PerdClient(TransportError.Timeout, null);
    }

    public override void ClientLateUpdate() { if (client) AlFinal(); }

    // ---------- AMFITRIÓ ----------

    public override Uri ServerUri() => new Uri(Url);
    public override bool ServerActive() => servidor;

    public override void ServerStart()
    {
        Neteja();
        Motiu = null;
        HaFallat = false;
        servidor = true;
        codi = CodiNou();
        clau = Guid.NewGuid().ToString("N");
        Obre();
    }

    public override void ServerSend(int connectionId, ArraySegment<byte> segment, int channelId = Channels.Reliable)
    {
        if (!convidats.TryGetValue(connectionId, out Convidat c)) return;
        if (c.cua.n + segment.Count + 4 > MaxEnviament) Buida();
        c.cua.Paquet(segment);
        OnServerDataSent?.Invoke(connectionId, segment, channelId);
    }

    public override void ServerDisconnect(int connectionId)
    {
        if (!convidats.ContainsKey(connectionId)) return;
        if (obert && socket != null)
        {
            Buida(); // l'últim que se li ha dit (p. ex. que la versió no és la mateixa) ha d'arribar
            trama.n = 0;
            trama.Byte(Surt);
            trama.Byte((byte)connectionId);
            EnviaTrama();
        }
        Treu(connectionId);
    }

    public override string ServerGetClientAddress(int connectionId) => "internet";

    public override void ServerStop()
    {
        if (!servidor) return;
        Buida();
        Neteja();
    }

    public override void ServerEarlyUpdate()
    {
        if (!servidor) return;
        Llegeix();
        if (!servidor || HaFallat) return;
        if (socket == null)
        {
            if (!haviaObert) Tallat();
            else if (Ara >= properIntent) Obre();
            return;
        }
        if (!enabled) // carregant una escena: no s'ha llegit res
        {
            ultimaDada = Ara;
            foreach (Convidat c in convidats.Values) c.vist = Ara;
            return;
        }
        if (!obert) { if (Ara - desDe > ObrirMax) Tallat(); return; }
        if (Ara - ultimaDada > 30) { Tallat(); return; }
        foreach (int id in Ids())
            if (convidats.TryGetValue(id, out Convidat c) && Ara - c.vist > MassaCallat)
            {
                OnServerError?.Invoke(id, TransportError.Timeout, "fa massa que no diu res");
                ServerDisconnect(id);
            }
    }

    public override void ServerLateUpdate() { if (servidor) AlFinal(); }

    // ---------- COMÚ ----------

    public override int GetMaxPacketSize(int channelId = Channels.Reliable) => MaxPaquet;
    public override int GetBatchThreshold(int channelId = Channels.Reliable) => 16 * 1024;
    public override void Shutdown() { Neteja(); }
}

// Un WebSocket: al navegador, el de la pàgina (amb el client de SimpleWeb, que ve amb Mirror); a la resta, el del sistema.
// Tot es fa servir des del fil principal.
public abstract class RelaySocket
{
    protected const int MaxMissatge = 1000 * 1000;

    public static RelaySocket Crea()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return new RelaySocketWeb();
#else
        return new RelaySocketNatiu();
#endif
    }

    public abstract void Connecta(Uri u);
    public abstract void Envia(ArraySegment<byte> s);
    public abstract bool Rep(out ArraySegment<byte> m); // val fins al proper Rep
    public abstract bool Tancat { get; }                // ja no hi arribarà res més
    public abstract void Tanca();
}

#if UNITY_WEBGL && !UNITY_EDITOR
class RelaySocketWeb : RelaySocket
{
    private Mirror.SimpleWeb.SimpleWebClient ws;
    private readonly Queue<byte[]> rebuts = new Queue<byte[]>();
    private bool tancat;

    public override bool Tancat => tancat && rebuts.Count == 0;

    public override void Connecta(Uri u)
    {
        ws = Mirror.SimpleWeb.SimpleWebClient.Create(MaxMissatge, 1000, default);
        ws.onData += s => { byte[] b = new byte[s.Count]; Buffer.BlockCopy(s.Array, s.Offset, b, 0, s.Count); rebuts.Enqueue(b); };
        ws.onDisconnect += () => tancat = true;
        ws.onError += e => tancat = true;
        ws.Connect(u);
    }

    public override void Envia(ArraySegment<byte> s)
    {
        if (!tancat && ws.ConnectionState == Mirror.SimpleWeb.ClientState.Connected) ws.Send(s.AsSpan());
    }

    public override bool Rep(out ArraySegment<byte> m)
    {
        if (rebuts.Count == 0) ws.ProcessMessageQueue();
        m = rebuts.Count > 0 ? new ArraySegment<byte>(rebuts.Dequeue()) : default;
        return m.Array != null;
    }

    public override void Tanca()
    {
        if (tancat) return;
        tancat = true;
        ws.Disconnect();
    }
}
#else
class RelaySocketNatiu : RelaySocket
{
    private readonly ClientWebSocket ws = new ClientWebSocket();
    private readonly CancellationTokenSource atura = new CancellationTokenSource();
    private readonly ConcurrentQueue<byte[]> rebuts = new ConcurrentQueue<byte[]>();
    private readonly BlockingCollection<byte[]> perEnviar = new BlockingCollection<byte[]>();
    private volatile bool tancat;

    public override bool Tancat => tancat && rebuts.IsEmpty;

    public override void Connecta(Uri u)
    {
        Fil("Sales: rebre", () =>
        {
            ws.ConnectAsync(u, atura.Token).GetAwaiter().GetResult();
            Fil("Sales: enviar", EnviaTot);
            byte[] b = new byte[64 * 1024];
            int n = 0;
            while (true)
            {
                WebSocketReceiveResult r = ws.ReceiveAsync(new ArraySegment<byte>(b, n, b.Length - n), atura.Token).GetAwaiter().GetResult();
                if (r.MessageType == WebSocketMessageType.Close) return;
                n += r.Count;
                if (r.EndOfMessage)
                {
                    byte[] m = new byte[n];
                    Buffer.BlockCopy(b, 0, m, 0, n);
                    rebuts.Enqueue(m);
                    n = 0;
                }
                else if (n == b.Length)
                {
                    if (n >= MaxMissatge * 2) return;
                    Array.Resize(ref b, b.Length * 2);
                }
            }
        });
    }

    void EnviaTot()
    {
        foreach (byte[] m in perEnviar.GetConsumingEnumerable(atura.Token))
            ws.SendAsync(new ArraySegment<byte>(m), WebSocketMessageType.Binary, true, atura.Token).GetAwaiter().GetResult();
        // no queda res per enviar i s'ha demanat de tancar
        ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", atura.Token).GetAwaiter().GetResult();
        atura.CancelAfter(2000);
    }

    // un fil propi; quan acaba (o falla), la connexió s'ha acabat
    void Fil(string nom, Action feina)
    {
        Thread t = new Thread(() =>
        {
            bool enviar = nom == "Sales: enviar";
            try { feina(); }
            catch (OperationCanceledException) { enviar = false; }
            catch (Exception e)
            {
                enviar = false;
                if (!tancat) Debug.LogWarning(nom + ": " + e.GetBaseException().Message);
            }
            if (enviar) return; // ha enviat el comiat: el fil de rebre espera la resposta
            tancat = true;
            try { atura.Cancel(); ws.Dispose(); } catch (Exception) { }
        });
        t.IsBackground = true;
        t.Name = nom;
        t.Start();
    }

    public override void Envia(ArraySegment<byte> s)
    {
        if (tancat || perEnviar.IsAddingCompleted) return;
        byte[] m = new byte[s.Count];
        Buffer.BlockCopy(s.Array, s.Offset, m, 0, s.Count);
        perEnviar.Add(m);
    }

    public override bool Rep(out ArraySegment<byte> m)
    {
        bool hiEs = rebuts.TryDequeue(out byte[] b);
        m = hiEs ? new ArraySegment<byte>(b) : default;
        return hiEs;
    }

    // el que ja s'havia enviat encara surt; si no ha arribat a connectar, es deixa estar
    public override void Tanca()
    {
        if (perEnviar.IsAddingCompleted) return;
        perEnviar.CompleteAdding();
        if (!tancat && ws.State != WebSocketState.Open) atura.Cancel();
    }
}
#endif
