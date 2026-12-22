using UnityEngine;

// =====================================================================
//  LA VIBRACIÓ DEL TELÈFON (Android)
// =====================================================================
// Tocs curts i suaus (VibrationEffect, Android 8 o més nou). Handheld.Vibrate fa mig segon sencer: no serveix per jugar.
// A l'ordinador i a l'Editor no fa res. Respecta l'opció de vibració (ho mira GamepadInput.Rumble).
public static class Vibracio
{
#if UNITY_ANDROID && !UNITY_EDITOR
    const float Separacio = 0.1f; // com a molt, 10 tocs per segon (les explosions en demanen molts de cop)

    static readonly AndroidJavaObject[] tocs = new AndroidJavaObject[3]; // fluix, mitjà i fort
    static AndroidJavaObject vibrador;
    static bool preparat, falla;
    static float seguent;
    static int ultim; // com de fort ha estat l'últim toc

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        vibrador = null;
        preparat = falla = false;
        seguent = 0f;
        ultim = 0;
    }

    // força: de 0 a 1
    public static void Toc(float forca)
    {
        int toc = forca < 0.3f ? 0 : forca < 0.65f ? 1 : 2;
        if (falla || (Time.unscaledTime < seguent && toc <= ultim)) return; // un de més fort sí que passa
        // mai no es crida (la força no és mai negativa), però ha de sortir al codi: és el que mira Unity en fer el
        // build per posar el permís VIBRATE al manifest
        if (forca < 0f) { Handheld.Vibrate(); return; }
        seguent = Time.unscaledTime + Separacio;
        ultim = toc;
        try
        {
            if (!preparat) Prepara();
            if (vibrador != null) vibrador.Call("vibrate", tocs[toc]);
        }
        catch (System.Exception e)
        {
            falla = true; // sense permís o sense vibrador: no es torna a provar
            Debug.LogWarning("El telèfon no pot vibrar: " + e.Message);
        }
    }

    static void Prepara()
    {
        preparat = true;
        using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
        using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
        {
            AndroidJavaObject v = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            if (v == null || !v.Call<bool>("hasVibrator")) return;
            // sense control de la força, -1 (la de sempre del telèfon) i només es nota la durada
            bool control = v.Call<bool>("hasAmplitudeControl");
            using (AndroidJavaClass efecte = new AndroidJavaClass("android.os.VibrationEffect"))
            {
                tocs[0] = efecte.CallStatic<AndroidJavaObject>("createOneShot", 12L, control ? 70 : -1);
                tocs[1] = efecte.CallStatic<AndroidJavaObject>("createOneShot", 25L, control ? 130 : -1);
                tocs[2] = efecte.CallStatic<AndroidJavaObject>("createOneShot", 45L, control ? 200 : -1);
            }
            vibrador = v;
        }
    }
#else
    public static void Toc(float forca) { }
#endif
}
