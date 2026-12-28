#if UNITY_WEBGL && !UNITY_EDITOR
using UnityEngine;
using System.Text;
using System.Collections.Generic;

// TEMPORAL: per provar la partida en línia al navegador des de fora (SendMessage). Es treu abans de fusionar.
public class ProvaWebTemporal : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Crea() { DontDestroyOnLoad(new GameObject("ProvaWeb").AddComponent<ProvaWebTemporal>().gameObject); }

    string abans;

    static Enemy Cap() { foreach (Enemy e in Enemy.All) if (e != null && e.isBoss && !e.isDecoy && !e.IsDead) return e; return null; }

    public void Cors() { PlayerHealth.GodMode = true; }
    public void Mortal() { PlayerHealth.GodMode = false; if (PlayerRef.Health != null) PlayerRef.Health.GrantInvulnerability(60f); }
    public void Onada(string n) { Debug.Log("ESTAT salt=" + WaveSpawner.Instance.DebugJumpToWave(int.Parse(n))); }
    public void Vida(string pct) { Enemy e = Cap(); if (e != null) e.NetApply(Mathf.Max(1, e.MaxHealth * int.Parse(pct) / 100), e.MaxHealth, false); }
    public void Mata() { foreach (Enemy e in new List<Enemy>(Enemy.All)) if (e != null && !e.IsPuppet) { e.hitFilter = null; DamageKind.Hit(e, 9999999, e.weakness == DmgKind.None ? DmgKind.Fire : e.weakness, true); } }
    public void Moure(string xy) { string[] p = xy.Split(','); var c = System.Globalization.CultureInfo.InvariantCulture; PlayerRef.Transform.position = new Vector3(float.Parse(p[0], c), float.Parse(p[1], c), 0f); }
    public void Foc() { Vector2 p = PlayerRef.Transform.position; BossPuddle.Spawn(p + Vector2.right * 3f, 1.1f, 12f, HazardFx.Circle(), new Color(1f, 0.45f, 0.1f, 0.3f), 0f, null, true, "foc"); BossPuddle.Spawn(p + Vector2.left * 3f, 1.4f, 12f, Fx.FrostGround(), new Color(1f, 1f, 1f, 0.85f), 0.4f, "RELLISCA!", false, "neu"); }
    public void SenseMedalles() { foreach (Achievements.Medal m in Achievements.All) PlayerPrefs.DeleteKey("medal_" + m.id); }

    static string Musica()
    {
        string s = "";
        foreach (AudioSource a in AudioManager.Instance.GetComponents<AudioSource>()) if (a.loop && a.isPlaying && a.clip != null && a.volume > 0.02f) s += a.clip.name + "/";
        return s;
    }

    static string Linia()
    {
        StringBuilder s = new StringBuilder();
        Enemy e = Cap();
        if (e != null)
        {
            Collider2D c = e.GetComponent<Collider2D>(), jo = PlayerRef.Health != null ? PlayerRef.Health.GetComponent<Collider2D>() : null;
            SpriteRenderer r = e.GetComponent<SpriteRenderer>();
            s.Append(" cap=" + e.name + " feble=" + e.weakness + " veu=" + (r != null && r.enabled) + " cos=" + (c != null && c.enabled)
                     + " travessa=" + (c != null && jo != null && Physics2D.GetIgnoreCollision(c, jo)));
        }
        SortedDictionary<string, int> n = new SortedDictionary<string, int>();
        foreach (SpriteRenderer r in FindObjectsByType<SpriteRenderer>())
            if (r.name.StartsWith("TollCap") || r.name == "Peca" || r.name == "Ninot" || r.name == "CopiaFantasma") { n.TryGetValue(r.name, out int k); n[r.name] = k + 1; }
        foreach (var kv in n) s.Append(" " + kv.Key + "=" + (kv.Key == "Peca" ? 1 : kv.Value));
        return s.ToString();
    }

    void Update()
    {
        if (AudioManager.Instance == null || WaveSpawner.Instance == null) return;
        string l = Linia();
        if (l == abans) return;
        abans = l;
        Debug.Log("CANVI" + l);
    }

    public void Estat()
    {
        WaveSpawner w = WaveSpawner.Instance;
        ActManager a = w != null ? w.actManager : null;
        string t = "ESTAT esc=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if (a != null) t += " onada=" + w.currentWave + " dins=" + w.InWave + " acte=" + a.currentAct + " extres=" + a.Overtime + " hora=" + a.Hour
            + " llum=" + (a.background != null ? ColorUtility.ToHtmlStringRGB(a.background.color) : "-") + " infinit=" + w.endless + " temps=" + Time.timeScale;
        Enemy e = Cap();
        if (e != null) t += " vida=" + e.CurrentHealth + "/" + e.MaxHealth + " pos=" + ((Vector2)e.transform.position).ToString("F1");
        if (PlayerRef.Transform != null) t += " jo=" + ((Vector2)PlayerRef.Transform.position).ToString("F1");
        if (AudioManager.Instance != null) t += " musica=" + Musica();
        t += " medalles=";
        foreach (Achievements.Medal m in Achievements.All) if ((m.id.StartsWith("boss_") || m.id == "weak" || m.id == "nohit_boss") && Achievements.Has(m.id)) t += m.id + ",";
        Debug.Log(t + Linia());
    }
}
#endif
