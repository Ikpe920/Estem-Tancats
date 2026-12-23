using System.Collections;
using UnityEngine;
using Mirror;

// =====================================================================
//  LA VERSIÓ DEL JOC EN LÍNIA
// =====================================================================
// Dos jocs només poden jugar junts si tenen el mateix número. Es mira a la llista de sales (RoomDiscovery) i també
// en connectar (VersioAuthenticator), per als que entren per IP.
public static class NetVersio
{
    // >>> CAL PUJAR-LO D'UN EN UN quan una versió nova ja no es pot barrejar amb les que hi ha instal·lades:
    //   - canvia un missatge, una SyncVar, un [Command] o un [Rpc] (nom, camps, ordre), o s'actualitza Mirror
    //   - canvia una cosa que tots els jocs han de tenir igual: les llistes de xefs i vestits, els projectils, els
    //     dibuixos que s'envien per número (NetSprites), les sales, els tipus d'efectes (NetFxKind)...
    // Si només canvien textos, menús o números que decideix l'amfitrió, no cal. En cas de dubte, puja'l.
    // (els jocs d'abans d'haver-hi aquest número compten com a 0)
    public const int Protocol = 1;

    // el que es diu a qui vol entrar en una sala d'una altra versió
    public static string Avis(int laDeLaSala)
    {
        return laDeLaSala < Protocol
            ? "La sala és d'una altra versió del joc (més antiga): l'amfitrió l'ha d'actualitzar"
            : "La sala és d'una altra versió del joc (més nova): actualitza el teu per entrar-hi";
    }

    // Com es llegeix i s'escriu el número (Mirror ho troba sol). Un joc antic no l'envia: el missatge s'acaba abans.
    // Per això ha de ser sempre l'ÚLTIM camp del seu missatge (els jocs antics no miren el que sobra).
    public static void WriteNumeroVersio(this NetworkWriter w, NumeroVersio v) { w.WriteInt(v.numero); }
    public static NumeroVersio ReadNumeroVersio(this NetworkReader r) { return new NumeroVersio { numero = r.Remaining >= 4 ? r.ReadInt() : 0 }; }
}

public struct NumeroVersio
{
    public int numero;
    public static NumeroVersio Meva => new NumeroVersio { numero = NetVersio.Protocol };
}

// el primer que es diuen el client i l'amfitrió, l'un a l'altre
public struct VersioMessage : NetworkMessage
{
    public NumeroVersio versio;
}

// En connectar, abans d'entrar a la sala: cadascú diu el seu número i ningú no passa si no són iguals.
// Amb un joc antic a l'altra banda: si és el client, no coneix aquest missatge i es desconnecta sol; si és l'amfitrió, ens
// desconnecta ell, però abans ja ens ha enviat l'estat de la sala i així sabem que és antic (EstemNetworkManager.OnLobbyInfo).
public class VersioAuthenticator : NetworkAuthenticator
{
    // ---------- AMFITRIÓ ----------

    public override void OnStartServer()
    {
        OnServerAuthenticated.RemoveAllListeners(); // si l'últim intent de crear la sala va fallar, hi quedava el de Mirror
        NetworkServer.ReplaceHandler<VersioMessage>(OnClientVersio, false);
    }

    public override void OnStopServer() { NetworkServer.UnregisterHandler<VersioMessage>(); }

    public override void OnServerAuthenticate(NetworkConnectionToClient conn)
    {
        if (conn is LocalConnectionToClient) { ServerAccept(conn); return; } // el mateix joc
        conn.Send(new VersioMessage { versio = NumeroVersio.Meva });
        StartCoroutine(Fora(conn, 10f)); // si no diu mai la versió, que no ocupi un lloc
    }

    void OnClientVersio(NetworkConnectionToClient conn, VersioMessage msg)
    {
        if (conn.isAuthenticated) return;
        if (msg.versio.numero == NetVersio.Protocol) ServerAccept(conn);
        else StartCoroutine(Fora(conn, 1f)); // ell mateix marxa quan rep el nostre número; si no ho fa, el traiem
    }

    static IEnumerator Fora(NetworkConnectionToClient conn, float segons)
    {
        yield return new WaitForSecondsRealtime(segons);
        if (!conn.isAuthenticated && NetworkServer.connections.TryGetValue(conn.connectionId, out NetworkConnectionToClient c) && c == conn) conn.Disconnect();
    }

    // ---------- CLIENT ----------

    public override void OnStartClient()
    {
        OnClientAuthenticated.RemoveAllListeners();
        NetworkClient.ReplaceHandler<VersioMessage>(OnServerVersio, false);
    }

    public override void OnStopClient() { NetworkClient.UnregisterHandler<VersioMessage>(); }

    public override void OnClientAuthenticate()
    {
        if (NetworkServer.active) { ClientAccept(); return; } // l'amfitrió
        if (EstemNetworkManager.Instance != null) EstemNetworkManager.Instance.ClientHaConnectat();
        NetworkClient.Send(new VersioMessage { versio = NumeroVersio.Meva });
    }

    void OnServerVersio(VersioMessage msg)
    {
        if (NetworkServer.active || NetworkClient.connection == null || NetworkClient.connection.isAuthenticated) return;
        if (msg.versio.numero == NetVersio.Protocol) ClientAccept();
        else if (EstemNetworkManager.Instance != null) EstemNetworkManager.Instance.AltraVersio(msg.versio.numero);
    }
}
