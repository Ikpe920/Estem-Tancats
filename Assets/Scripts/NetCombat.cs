using UnityEngine;
using Mirror;

// =====================================================================
//  ELS JUGADORS EN LÍNIA: vides, trets dels jugadors, onades, cinemàtiques (paquet B)
// =====================================================================
// Esquelet: les signatures públiques són fixes; el paquet B en fa el contingut.
public static class NetCombat
{
    public static void ServerStarted() { }
    public static void ClientStarted() { }
    public static void Stopped() { }

    // un client acaba d'entrar (posar-lo al dia)
    public static void ServerReady(NetworkConnectionToClient conn) { }

    // enlluerna aquest jugador (sense xarxa: la pantalla d'aquest ordinador)
    public static void Blind(PlayerHealth victim, float seconds)
    {
        ScreenFlash.Blind(seconds);
    }
}
