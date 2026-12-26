using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// =====================================================================
//  PLATAFORMA: el que canvia quan el joc corre en un mòbil (Android / iPhone)
// =====================================================================
// A l'ordinador no fa res: tot el que hi ha aquí només s'activa al mòbil (o amb el mode de prova tàctil).
// Fase 0 del pla del mòbil: 60 fotogrames per segon (Android, per defecte, en fa 30).
// (que la pantalla no s'apagui mentre es juga ho porta CicleVida)
// Fase 4: les opcions de rendiment (pàgina "Rendiment" d'Opcions).
public static class Plataforma
{
    // el joc corre en un telèfon o una tauleta
    public static bool Mobil => Application.isMobilePlatform;

    // el joc corre en un navegador (la versió web, per a l'iPhone)
    public static bool Web => Application.platform == RuntimePlatform.WebGLPlayer;

    // ni a l'iPhone ni en una pàgina web les aplicacions no es tanquen soles
    public static bool PotSortir => !Web && Application.platform != RuntimePlatform.IPhonePlayer;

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
        MesuradorRendiment.Sincronitza();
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
        AplicaRendiment();
    }

    // Time.unscaledDeltaTime per als cartells i presentacions que no es poden saltar sols: al mòbil, en tornar al joc,
    // un fotograma pot valer tota l'estona que s'ha estat fora
    public static float Dt => Mobil ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) : Time.unscaledDeltaTime;

    // ---------- RENDIMENT ----------

    // 30 fotogrames per segon en lloc de 60: menys bateria i menys calor
    public static bool Fps30
    {
        get { return PlayerPrefs.GetInt("mobil_fps30", 0) == 1; }
        set { Desa("mobil_fps30", value); }
    }

    // el món del joc es dibuixa al 80% i s'estira; els textos i els botons es queden al 100%
    public static bool Escala80
    {
        get { return PlayerPrefs.GetInt("mobil_escala80", 0) == 1; }
        set { Desa("mobil_escala80", value); }
    }

    // ---------- LA VISTA ----------

    // Al mòbil la pantalla és petita: la càmera s'acosta perquè els personatges es vegin més grans.
    // 0 = com a l'ordinador, 1 = grans (per defecte), 2 = molt grans
    static int midaPersonatges = -1; // encara no s'ha llegit
    public static int MidaPersonatges
    {
        get
        {
            if (midaPersonatges < 0) midaPersonatges = Mathf.Clamp(PlayerPrefs.GetInt("mobil_personatges", 1), 0, 2);
            return midaPersonatges;
        }
        set
        {
            midaPersonatges = Mathf.Clamp(value, 0, 2);
            PlayerPrefs.SetInt("mobil_personatges", midaPersonatges);
            PlayerPrefs.Save();
        }
    }

    // quant de món es veu, comparat amb l'ordinador (0,76 = els personatges surten un 32% més grans)
    public static float Vista => !Tactil || MidaPersonatges == 0 ? 1f : MidaPersonatges == 1 ? 0.76f : 0.66f;

    static void Desa(string clau, bool valor)
    {
        PlayerPrefs.SetInt(clau, valor ? 1 : 0);
        PlayerPrefs.Save();
        AplicaRendiment();
    }

    static void AplicaRendiment()
    {
        if (!Mobil) return;
        Application.targetFrameRate = Fps30 ? 30 : Web ? -1 : 60; // al web, -1 = el ritme del navegador (el més fluid)
        // la configuració d'URP és la mateixa que a l'ordinador: aquí només es canvia a la memòria del telèfon
        // (a l'Editor no s'hi arriba mai, i el fitxer no es toca)
        UniversalRenderPipelineAsset urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp == null) return;
        urp.supportsHDR = false; // cap llum ni cap color passa de 1: es veu igual i la imatge ocupa menys memòria
        urp.renderScale = Escala80 ? 0.8f : 1f;
    }
}
