#if UNITY_WEBGL && !UNITY_EDITOR
using UnityEngine;
using System.Text;

// TEMPORAL: per provar la partida en línia al navegador des de fora (SendMessage). Es treu abans de fusionar.
public class ProvaWebTemporal : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Crea() { DontDestroyOnLoad(new GameObject("ProvaWeb").AddComponent<ProvaWebTemporal>().gameObject); }

    public void Acte() { ActManager a = WaveSpawner.Instance.actManager; a.StartCoroutine(a.TransitionToNextAct()); }
    public void Cors() { PlayerHealth.GodMode = true; PlayerRef.Health.GrantInvulnerability(30f); }
    public void Moure(string x) { PlayerRef.Transform.position += new Vector3(float.Parse(x), 0f, 0f); }

    public void Plat(string quin)
    {
        GameObject go = PlayerRef.Transform.gameObject;
        switch (quin)
        {
            case "fuet": go.AddComponent<FuetWhip>().level = 3; break;
            case "sopa": go.AddComponent<SoupTrail>().level = 4; break;
            case "pastis": go.AddComponent<PieRain>().level = 4; break;
            case "bomba": go.AddComponent<BombDropper>().level = 4; break;
            case "cava": go.AddComponent<CavaPop>().level = 4; break;
            case "flames": go.AddComponent<Flamethrower>().level = 3; break;
            case "olives": go.AddComponent<OrbitingOlives>().AddOlives(5); break;
            case "truita": go.AddComponent<TortillaThrower>().level = 4; break;
            case "gel": FrostZone.Spawn(go.transform.position, 2f, 0.5f, 5f); break;
        }
    }

    public void Estat()
    {
        ActManager a = WaveSpawner.Instance != null ? WaveSpawner.Instance.actManager : null;
        StringBuilder s = new StringBuilder("ESTAT acte=" + (a != null ? a.currentAct + " fons=" + (a.background != null && a.background.sprite != null ? a.background.sprite.name : "-") : "CAP"));
        foreach (string n in new[] { "CopDeFuet", "Oliva", "Bomba", "PastisQueCau", "TacaDeNata", "ZonaGelada", "Cercle" })
        {
            int c = 0; string on = "";
            foreach (SpriteRenderer r in FindObjectsByType<SpriteRenderer>())
                if (r.name == n) { c++; on = ((Vector2)r.transform.position).ToString("F1"); }
            if (c > 0) s.Append(" " + n + "=" + c + on);
        }
        foreach (NetPlayer p in NetPlayer.All) if (p != null) s.Append(" J" + (p.Slot + 1) + ((Vector2)p.transform.position).ToString("F1"));
        Debug.Log(s.ToString());
    }
}
#endif
