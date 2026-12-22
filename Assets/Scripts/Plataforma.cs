using UnityEngine;

// =====================================================================
//  PLATAFORMA: el que canvia quan el joc corre en un mòbil (Android / iPhone)
// =====================================================================
// A l'ordinador no fa res: tot el que hi ha aquí només s'activa al mòbil (o amb el mode de prova tàctil).
// Fase 0 del pla del mòbil: 60 fotogrames per segon (Android, per defecte, en fa 30)
// i que la pantalla no s'apagui mentre el joc és obert.
public static class Plataforma
{
    // el joc corre en un telèfon o una tauleta
    public static bool Mobil => Application.isMobilePlatform;

    // es juga amb els controls a la pantalla (vegeu ControlsTactils)
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    public static bool Tactil => Mobil || Prova;

    // mode de prova a l'ordinador (Maj+F12, o el botó del quadre de prova): el ratolí fa d'un dit.
    // A la build final no existeix.
    public static bool Prova { get; private set; }

    public static void CanviaProva()
    {
        if (Mobil) return;
        Prova = !Prova;
        ControlsTactils.Sincronitza();
        GamepadInput.TornaAlModeInicial();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Prova = false; }
#else
    public static bool Tactil => Mobil;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void EnArrencar()
    {
        if (!Mobil) return;
        QualitySettings.vSyncCount = 0;       // al mòbil mana el límit de fotogrames, no la sincronia vertical
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
    }
}
