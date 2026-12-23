using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

// =====================================================================
//  LA XARXA LOCAL DEL MÒBIL (Android): l'adreça del Wi-Fi o de la zona Wi-Fi que comparteix
// =====================================================================
// A l'Android, el .NET no és de fiar per a això (l'estat de cada xarxa surt com a desconegut i el nom del telèfon no
// té adreça): es demana al Java. No cal cap permís a part del d'Internet. A l'ordinador no es fa servir.
public static class XarxaLocal
{
    public struct Adreca
    {
        public string ip;
        public IPAddress difusio; // per parlar amb tothom d'aquesta xarxa
    }

    // el mòbil no és a cap Wi-Fi ni en comparteix cap (si no se sap, false)
    public static bool SenseXarxa { get { List<Adreca> a = Adreces(); return a != null && a.Count == 0; } }

#if UNITY_ANDROID && !UNITY_EDITOR
    const float Cada = 3f; // la llista es torna a demanar com a molt cada 3 segons

    // dades mòbils i VPN: per aquí no hi ha els altres jugadors
    static readonly string[] noLocals = { "rmnet", "r_rmnet", "ccmni", "cc2mni", "v4-", "clat", "pdp", "ppp", "wwan", "seth", "tun", "tap", "wg", "ipsec", "dummy" };

    static List<Adreca> llista;
    static float seguent;
    static bool falla;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { llista = null; seguent = 0f; falla = false; }

    // les adreces d'aquest mòbil a les xarxes locals; null = no s'ha pogut saber. Només des del fil principal
    public static List<Adreca> Adreces()
    {
        if (falla || (llista != null && Time.realtimeSinceStartup < seguent)) return llista;
        seguent = Time.realtimeSinceStartup + Cada;
        try { llista = Demana(); }
        catch (Exception e)
        {
            falla = true;
            llista = null;
            Debug.LogWarning("No es pot saber la xarxa del mòbil: " + e.Message);
        }
        return llista;
    }

    static List<Adreca> Demana()
    {
        List<Adreca> l = new List<Adreca>();
        using (AndroidJavaClass classe = new AndroidJavaClass("java.net.NetworkInterface"))
        using (AndroidJavaObject totes = classe.CallStatic<AndroidJavaObject>("getNetworkInterfaces"))
        {
            while (totes != null && totes.Call<bool>("hasMoreElements"))
                using (AndroidJavaObject ni = totes.Call<AndroidJavaObject>("nextElement"))
                {
                    // una xarxa que desapareix mentre es mira: les altres sí
                    try { Afegeix(ni, l); } catch (Exception) { }
                }
        }
        return l;
    }

    static void Afegeix(AndroidJavaObject ni, List<Adreca> l)
    {
        string nom = ni.Call<string>("getName");
        foreach (string p in noLocals) if (nom.StartsWith(p, StringComparison.Ordinal)) return;
        if (!ni.Call<bool>("isUp") || ni.Call<bool>("isLoopback") || ni.Call<bool>("isPointToPoint")) return;
        using (AndroidJavaObject adreces = ni.Call<AndroidJavaObject>("getInterfaceAddresses"))
        {
            int n = adreces.Call<int>("size");
            for (int i = 0; i < n; i++)
                using (AndroidJavaObject a = adreces.Call<AndroidJavaObject>("get", i))
                using (AndroidJavaObject inet = a.Call<AndroidJavaObject>("getAddress"))
                {
                    if (!IPAddress.TryParse(inet.Call<string>("getHostAddress"), out IPAddress ip) || ip.AddressFamily != AddressFamily.InterNetwork) continue;
                    int prefix = a.Call<short>("getNetworkPrefixLength");
                    if (prefix < 8 || prefix > 30) continue;
                    byte[] b = ip.GetAddressBytes();
                    for (int bit = prefix; bit < 32; bit++) b[bit / 8] |= (byte)(0x80 >> (bit % 8));
                    l.Add(new Adreca { ip = ip.ToString(), difusio = new IPAddress(b) });
                }
        }
    }
#else
    public static List<Adreca> Adreces() { return null; }
#endif
}
