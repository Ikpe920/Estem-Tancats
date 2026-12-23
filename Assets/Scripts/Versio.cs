using UnityEngine;

// =====================================================================
//  LA VERSIÓ QUE ES VEU AL MENÚ PRINCIPAL
// =====================================================================
// A l'ordinador, "v1.0". A l'Android, també el número de compilació: "v1.0 (261223140)".
// GitHub el fa amb la data i l'hora UTC (any, mes, dia, hora i desena de minuts), i per això sempre puja;
// un APK fet amb Unity en un ordinador porta el del projecte: (1).
public static class Versio
{
    public static string Text
    {
        get
        {
            int n = Compilacio();
            return "v" + Application.version + (n > 0 ? " (" + n + ")" : "");
        }
    }

    static int Compilacio()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaObject gestor = activity.Call<AndroidJavaObject>("getPackageManager"))
            using (AndroidJavaObject info = gestor.Call<AndroidJavaObject>("getPackageInfo", Application.identifier, 0))
                return info.Get<int>("versionCode");
        }
        catch (System.Exception e) { Debug.LogWarning("No s'ha pogut llegir el número de compilació: " + e.Message); }
#endif
        return 0;
    }
}
