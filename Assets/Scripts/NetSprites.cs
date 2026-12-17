using System;
using System.Collections.Generic;
using UnityEngine;
using Mirror;

// l'amfitrió diu quin número fa servir per a cada dibuix
public struct NetSpriteKeyMsg : NetworkMessage
{
    public ushort id;
    public string key;
}

// =====================================================================
//  DIBUIXOS EN LÍNIA: un número curt per a cada sprite
// =====================================================================
// L'amfitrió dona un número a cada dibuix el primer cop que el fa servir i n'envia la clau als clients
// (abans del missatge que el fa servir; tota la taula als que entren tard).
// Clau = "#nom" per als dibuixos fets amb codi (SpriteFactory, Fx, PropArt), "#prop<acte>:<amplada>x<alçada>"
// per a les caixes; si no, el nom del sprite (el client el busca a Resources i als ja carregats).
public static class NetSprites
{
    // els dibuixos fets amb codi (la mateixa taula als dos costats)
    static readonly KeyValuePair<string, Func<Sprite>>[] Factory =
    {
        new KeyValuePair<string, Func<Sprite>>("#Circle", SpriteFactory.Circle),
        new KeyValuePair<string, Func<Sprite>>("#Square", SpriteFactory.Square),
        new KeyValuePair<string, Func<Sprite>>("#Arrow", SpriteFactory.Arrow),
        new KeyValuePair<string, Func<Sprite>>("#RingBand", Fx.RingBand),
        new KeyValuePair<string, Func<Sprite>>("#FrostGround", Fx.FrostGround),
        new KeyValuePair<string, Func<Sprite>>("#OilPuddle", Fx.OilPuddle),
        new KeyValuePair<string, Func<Sprite>>("#Coin", PropArt.Coin),
        new KeyValuePair<string, Func<Sprite>>("#Heart", PropArt.Heart),
        new KeyValuePair<string, Func<Sprite>>("#Coffee", PropArt.Coffee),
        new KeyValuePair<string, Func<Sprite>>("#Pepper", PropArt.Pepper),
        new KeyValuePair<string, Func<Sprite>>("#Shadow", PropArt.Shadow),
        new KeyValuePair<string, Func<Sprite>>("#Glow", PropArt.Glow),
        new KeyValuePair<string, Func<Sprite>>("#BigTray", PropArt.BigTray),
        new KeyValuePair<string, Func<Sprite>>("#Olive", PropArt.Olive),
        new KeyValuePair<string, Func<Sprite>>("#Crown", PropArt.Crown),
        new KeyValuePair<string, Func<Sprite>>("#TableUpright", PropArt.TableUpright),
        new KeyValuePair<string, Func<Sprite>>("#TableFlipped", PropArt.TableFlipped),
        new KeyValuePair<string, Func<Sprite>>("#FireGlow", FireZone.FireGlow),
    };

    // les carpetes de Resources on el client busca els dibuixos pel nom
    static readonly string[] Folders =
    {
        "BossShots", "Bosses", "Enemies", "Walk", "Hazards", "Fx", "Decor", "Projectiles", "DishFx", "Weak", "Dishes"
    };

    // amfitrió
    static readonly Dictionary<Sprite, ushort> idOf = new Dictionary<Sprite, ushort>();
    static readonly Dictionary<string, ushort> idOfKey = new Dictionary<string, ushort>();
    static readonly List<string> keys = new List<string> { null }; // índex = número (0 = cap dibuix)
    static Dictionary<Sprite, string> factoryKeys;

    // client
    static readonly Dictionary<ushort, string> clientKeys = new Dictionary<ushort, string>();
    static readonly Dictionary<ushort, Sprite> cache = new Dictionary<ushort, Sprite>();
    static Dictionary<string, Sprite> byName;
    static readonly HashSet<ushort> warned = new HashSet<ushort>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Clear(); }

    // ---------- AMFITRIÓ ----------

    // el número d'un dibuix (0 = cap); el primer cop l'envia als clients
    public static ushort Id(Sprite s)
    {
        if (s == null || !NetworkServer.active) return 0;
        if (idOf.TryGetValue(s, out ushort id)) return id;

        string key = KeyOf(s);
        if (!idOfKey.TryGetValue(key, out id))
        {
            if (keys.Count >= ushort.MaxValue) return 0;
            id = (ushort)keys.Count;
            keys.Add(key);
            idOfKey[key] = id;
            NetSpriteKeyMsg msg = new NetSpriteKeyMsg { id = id, key = key };
            foreach (NetworkConnectionToClient c in NetworkServer.connections.Values)
                if (c != null && !(c is LocalConnectionToClient) && c.isAuthenticated) c.Send(msg);
        }
        idOf[s] = id;
        return id;
    }

    static string KeyOf(Sprite s)
    {
        if (factoryKeys == null)
        {
            factoryKeys = new Dictionary<Sprite, string>();
            foreach (KeyValuePair<string, Func<Sprite>> f in Factory)
            {
                Sprite fs = f.Value();
                if (fs != null && !factoryKeys.ContainsKey(fs)) factoryKeys[fs] = f.Key;
            }
        }
        if (factoryKeys.TryGetValue(s, out string k)) return k;
        int act = PropArt.PropActOf(s);
        if (act >= 0) return "#prop" + act + ":" + Mathf.RoundToInt(s.rect.width) + "x" + Mathf.RoundToInt(s.rect.height);
        return s.name;
    }

    // tota la taula a un client que acaba d'entrar
    public static void SendTableTo(NetworkConnectionToClient conn)
    {
        if (conn == null || conn is LocalConnectionToClient) return;
        for (int i = 1; i < keys.Count; i++)
            conn.Send(new NetSpriteKeyMsg { id = (ushort)i, key = keys[i] });
    }

    // ---------- CLIENT ----------

    // el dibuix d'un número (null si encara no el coneixem: qui el demana ho torna a provar)
    public static Sprite Get(ushort id)
    {
        if (id == 0) return null;
        if (cache.TryGetValue(id, out Sprite s) && s != null) return s;
        string key;
        if (NetworkServer.active) key = id < keys.Count ? keys[id] : null;
        else clientKeys.TryGetValue(id, out key);
        if (key == null) return null;
        if (warned.Contains(id)) return null; // ja s'ha buscat i no hi és

        s = Resolve(key);
        if (s != null) cache[id] = s;
        else if (warned.Add(id)) Debug.LogWarning("Xarxa: no trobo el dibuix '" + key + "'");
        return s;
    }

    static Sprite Resolve(string key)
    {
        if (key.StartsWith("#prop"))
        {
            // "#prop<acte>:<w>x<h>" (en píxels de PropArt)
            string[] p = key.Substring(5).Split(':', 'x');
            if (p.Length == 3 && int.TryParse(p[0], out int a) && int.TryParse(p[1], out int w) && int.TryParse(p[2], out int h))
                return PropArt.Prop(a, new Vector2(w, h) / PropArt.PPU);
            return null;
        }
        if (key.StartsWith("#"))
        {
            foreach (KeyValuePair<string, Func<Sprite>> f in Factory)
                if (f.Key == key) return f.Value();
            return null;
        }
        if (byName == null) BuildNameIndex();
        if (byName.TryGetValue(key, out Sprite s) && s != null) return s;
        // potser s'ha carregat després (un prefab nou): es torna a mirar el que hi ha a memòria
        foreach (Sprite loaded in Resources.FindObjectsOfTypeAll<Sprite>())
            if (loaded != null && loaded.name == key) { byName[key] = loaded; return loaded; }
        return null;
    }

    static void BuildNameIndex()
    {
        byName = new Dictionary<string, Sprite>();
        foreach (string folder in Folders)
            foreach (Sprite s in Resources.LoadAll<Sprite>(folder))
                if (s != null && !byName.ContainsKey(s.name)) byName[s.name] = s;
        // els que fa servir l'escena (enemics i projectils dels prefabs)
        foreach (Sprite s in Resources.FindObjectsOfTypeAll<Sprite>())
            if (s != null && !string.IsNullOrEmpty(s.name) && !byName.ContainsKey(s.name)) byName[s.name] = s;
    }

    public static void RegisterHandlers()
    {
        NetworkClient.RegisterHandler<NetSpriteKeyMsg>(OnKey, false);
    }

    static void OnKey(NetSpriteKeyMsg m)
    {
        if (NetworkServer.active || m.id == 0) return;
        clientKeys[m.id] = m.key;
        cache.Remove(m.id);
        warned.Remove(m.id);
    }

    public static void Clear()
    {
        idOf.Clear();
        idOfKey.Clear();
        keys.Clear();
        keys.Add(null);
        clientKeys.Clear();
        cache.Clear();
        warned.Clear();
        byName = null; // els dibuixos carregats poden canviar d'una partida a l'altra
        factoryKeys = null;
    }
}
