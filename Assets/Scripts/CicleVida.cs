using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// =====================================================================
//  EL CICLE DE VIDA AL MÒBIL: sortir del joc, trucades, bloquejar la pantalla
// =====================================================================
// Només existeix al mòbil. La pausa automàtica la fa el PauseMenu; aquí hi ha la resta: desar, parar la vibració,
// que la pantalla no s'apagui quan toca, i què passa amb la partida en línia en tornar.
//
// A l'Android, en sortir arriben OnApplicationPause(true) i OnApplicationFocus(false), i en tornar els contraris.
// L'ordre no és segur i de vegades només n'arriba un (la cortina de notificacions i el teclat només treuen el focus):
// res d'aquí no depèn de l'ordre.
public class CicleVida : MonoBehaviour
{
    // la connexió es perd al cap de 10 s sense dir res (KcpTransport.Timeout)
    const double MassaEstona = 9.5;

    // el joc és en segon pla
    public static bool Fora { get; private set; }

    // el joc acaba de tornar: un toc d'ara encara no ha de saltar cap pantalla
    // (en fotogrames: el rellotge pot fer un salt just en tornar)
    public static bool AcabaDeTornar => Time.frameCount < tornatFrame + 15;
    static int tornatFrame = -100;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Fora = false;
        tornatFrame = -100;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Crea()
    {
        if (!Plataforma.Mobil) return;
        DontDestroyOnLoad(new GameObject("CicleVida").AddComponent<CicleVida>().gameObject);
    }

    private DateTime sortida;   // l'hora de veritat: amb el telèfon adormit, els altres rellotges s'aturen
    private bool teniaCompanys; // érem l'amfitrió i hi havia algú més
    private int desatFrame = -1;

    void OnApplicationFocus(bool focus)
    {
        if (focus) tornatFrame = Time.frameCount;
        else Desa();
    }

    void OnApplicationPause(bool pausa)
    {
        if (pausa)
        {
            Desa();
            if (Fora) return;
            Fora = true;
            sortida = DateTime.UtcNow;
            teniaCompanys = NetGame.IsHost && NetPause.HasRemotePlayers;
            NetPause.AvisaQueMarxo();
            return;
        }
        tornatFrame = Time.frameCount;
        if (!Fora) return;
        Fora = false;
        if ((DateTime.UtcNow - sortida).TotalSeconds >= MassaEstona) TornaTard();
    }

    // el sistema pot tancar el joc sense avisar (un sol cop si arriben els dos avisos seguits)
    void Desa()
    {
        GamepadInput.StopRumble();
        if (desatFrame == Time.frameCount) return;
        desatFrame = Time.frameCount;
        PlayerPrefs.Save();
    }

    // ---------- EN LÍNIA ----------

    // hem estat fora més del que aguanta la connexió: els altres ja no hi són (encara que aquí no se sàpiga)
    void TornaTard()
    {
        RoomDiscovery.Refresca();
        EstemNetworkManager m = EstemNetworkManager.Instance;
        if (m == null || !NetGame.Active) return;
        string avis = m.TornaDespresDeMolt(teniaCompanys);
        // a la sala, l'avís es torna a posar uns fotogrames després: el salt del rellotge l'esborraria de seguida
        if (avis != null && NetLobbyScreen.IsOpen) StartCoroutine(RepeteixAvis(avis));
    }

    IEnumerator RepeteixAvis(string avis)
    {
        for (int i = 0; i < 10; i++) yield return null;
        if (NetLobbyScreen.IsOpen) NetGame.StatusMessage = avis;
    }

    // ---------- LA PANTALLA ----------

    private int adormir; // l'últim valor que hem posat (0 = cap)

    // encesa mentre es juga i en línia (també esperant a la sala o buscant-ne una); als menús, a la pausa i a les
    // pantalles finals, el que digui el telèfon
    void Update()
    {
        bool desperta = NetGame.Active || NetLobbyScreen.IsOpen
            || (SceneManager.GetActiveScene().name == SceneNames.Game && !PauseMenu.IsOpen);
        int vol = desperta ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
        if (vol == adormir) return;
        adormir = vol;
        Screen.sleepTimeout = vol;
    }
}
