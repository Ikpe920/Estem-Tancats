using System;
using UnityEngine;
using Mirror;

// =====================================================================
//  COOPERATIU EN LÍNIA (Mirror): la porta d'entrada per a la resta del joc
// =====================================================================
// Els menús i els scripts del joc només parlen amb aquesta classe; la feina de veritat
// la fa l'EstemNetworkManager (que es crea sol quan cal). Un jugador per ordinador.
public static class NetGame
{
    public const ushort Port = 7777;
    public const int DiscoveryPort = RoomDiscovery.DiscoveryPort; // UDP: per trobar les sales a la xarxa local
    public const uint PlayerAssetId = 0x45540001; // l'identificador dels jugadors en xarxa (no és cap prefab)

    // hi ha una partida en línia en marxa (creada o unida)
    public static bool Active => NetworkServer.active || NetworkClient.active;
    // aquest ordinador és l'amfitrió (servidor + jugador)
    public static bool IsHost => NetworkServer.active;
    // aquest ordinador s'hi ha unit (no és l'amfitrió)
    public static bool IsClientOnly => NetworkClient.active && !NetworkServer.active;
    // aquest ordinador fa córrer el món (sense xarxa, o l'amfitrió)
    public static bool IsAuthority => !Active || NetworkServer.active;
    // aquest ordinador només mostra marionetes del món de l'amfitrió (= IsClientOnly)
    public static bool IsPuppetWorld => NetworkClient.active && !NetworkServer.active;
    // l'amfitrió ha anunciat el final de la partida (game over o victòria): una desconnexió després és normal
    public static bool RunEnded;

    // el client ja està connectat (no només intentant-ho)
    public static bool Connected => NetworkClient.isConnected;

    // el client encara està intentant connectar
    public static bool Connecting => NetworkClient.active && !NetworkClient.isConnected;
    // l'amfitrió ja ha començat la partida (qui entri ara va directe al joc)
    public static bool Started => EstemNetworkManager.GameStarted;

    // quants jugadors hi ha a la sala (l'amfitrió inclòs)
    public static int PlayerCount => EstemNetworkManager.LobbyPlayers;

    // el nom de la sala (l'amfitrió el tria; els altres el reben amb l'estat de la sala)
    public static string RoomName = "";

    // el número de jugador d'aquest ordinador a la sala (0 = amfitrió; -1 = encara no se sap)
    public static int MySlot => IsHost ? 0 : EstemNetworkManager.MySlot;
    // el xef de cada jugador de la sala (-1 = lloc buit)
    public static int ChefOfSlot(int slot) { return EstemNetworkManager.ChefOfSlot(slot); }

    // un missatge per al menú (p. ex. "L'amfitrió ha tancat la partida"); el menú el mostra i el buida
    public static string StatusMessage;

    // la sala ha canviat (algú entra o surt, o canvia l'estat de la connexió)
    public static event Action OnLobbyChanged;
    public static void RaiseLobbyChanged() { OnLobbyChanged?.Invoke(); }

    // sense recàrrega del domini, els estàtics sobreviuen d'una prova a l'altra de l'editor
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        StatusMessage = null;
        RunEnded = false;
        RoomName = "";
        OnLobbyChanged = null;
    }

    public static string LastAddress
    {
        get { return PlayerPrefs.GetString("net_ip", "localhost"); }
        set { PlayerPrefs.SetString("net_ip", value); PlayerPrefs.Save(); }
    }

    // l'últim nom de sala que s'ha fet servir en aquest ordinador
    public static string LastRoomName
    {
        get { return PlayerPrefs.GetString("net_room", ""); }
        set { PlayerPrefs.SetString("net_room", value); PlayerPrefs.Save(); }
    }

    // el xef que es farà servir en aquest ordinador (un de bloquejat no es pot: el Xef)
    public static int LocalChef => Progression.IsChefUnlocked(ChefRoster.Selected) ? ChefRoster.Selected : 0;

    // crea la sala amb aquest nom: per internet (s'hi entra amb un codi) o a la xarxa local (s'hi anuncia)
    public static void Host(string roomName, bool internet)
    {
        string n = RoomDiscovery.CleanName(roomName);
        if (n.Length == 0) n = "Sala";
        RoomName = n;
        LastRoomName = n;
        EstemNetworkManager.Ensure().HostGame(internet);
    }
    // a la sala: aquest ordinador ha canviat de xef (se n'avisa l'amfitrió)
    public static void SendChef() { if (EstemNetworkManager.Instance != null) EstemNetworkManager.Instance.SendChef(); }
    // per IP (escrita a mà): es recorda per a la propera vegada
    public static void Join(string address) { LastAddress = address; RoomName = ""; EstemNetworkManager.Ensure().JoinGame(address, false); }
    // una sala per internet, amb el codi que diu l'amfitrió
    public static void JoinCode(string codi) { RoomName = ""; EstemNetworkManager.Ensure().JoinGame(NetRelay.NetejaCodi(codi), true); }
    // una sala de la llista (el nom de veritat arriba amb l'estat de la sala)
    public static void JoinRoom(string address, string roomName) { RoomName = roomName ?? ""; EstemNetworkManager.Ensure().JoinGame(address, false); }
    // només l'amfitrió: tothom passa a l'escena del joc
    public static void StartGame() { if (IsHost) EstemNetworkManager.Ensure().StartGame(); }
    // surt de la partida en línia (sigui amfitrió o client)
    public static void Leave() { if (EstemNetworkManager.Instance != null) EstemNetworkManager.Instance.Shutdown(); }
}
