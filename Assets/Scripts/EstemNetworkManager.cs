using UnityEngine;
using Mirror;

// El gestor de xarxa del joc (Mirror). Es crea en temps d'execució (no és a cap escena).
// PENDENT (agent de xarxa): implementar-ho seguint el pla de la fase 2.
public class EstemNetworkManager : NetworkManager
{
    public static EstemNetworkManager Instance => singleton as EstemNetworkManager;
    public static int LobbyPlayers { get; private set; }

    public static EstemNetworkManager Ensure() { return Instance; }

    public void HostGame() { }
    public void JoinGame(string address) { }
    public void StartGame() { }
    public void Shutdown() { }
}
