using UnityEngine;
using Mirror;

// =====================================================================
//  EL MÓN EN LÍNIA: enemics, trets enemics, visuals, perills, caixes, premis (paquet A)
// =====================================================================
// Esquelet: les signatures públiques són fixes; el paquet A en fa el contingut.
public static class NetWorld
{
    public static void ServerStarted() { }
    public static void ClientStarted() { }
    public static void Stopped() { }

    // un client acaba d'entrar (posar-lo al dia)
    public static void ServerReady(NetworkConnectionToClient conn) { }

    // el netId d'un enemic (0 si no és en xarxa)
    public static uint IdOf(Enemy e)
    {
        return e != null ? NetFx.IdOf(e.gameObject) : 0;
    }

    // client: la marioneta; amfitrió: l'enemic de veritat
    public static Enemy EnemyById(uint netId)
    {
        if (netId == 0) return null;
        NetworkIdentity ni;
        if (NetworkServer.active) NetworkServer.spawned.TryGetValue(netId, out ni);
        else NetworkClient.spawned.TryGetValue(netId, out ni);
        return ni != null ? ni.GetComponent<Enemy>() : null;
    }

    // amfitrió: replicar aquest visual (sense xarxa no fa res)
    public static void TrackVisual(GameObject go) { }
}
