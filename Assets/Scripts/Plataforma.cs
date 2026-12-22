using UnityEngine;

// =====================================================================
//  PLATAFORMA: el que canvia quan el joc corre en un mòbil (Android / iPhone)
// =====================================================================
// A l'ordinador no fa res: tot el que hi ha aquí només s'activa al mòbil.
// Fase 0 del pla del mòbil: 60 fotogrames per segon (Android, per defecte, en fa 30)
// i que la pantalla no s'apagui mentre el joc és obert.
public static class Plataforma
{
    // el joc corre en un telèfon o una tauleta
    public static bool Mobil => Application.isMobilePlatform;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void EnArrencar()
    {
        if (!Mobil) return;
        QualitySettings.vSyncCount = 0;       // al mòbil mana el límit de fotogrames, no la sincronia vertical
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
    }
}
