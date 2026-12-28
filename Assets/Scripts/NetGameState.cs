using System.Collections;
using UnityEngine;
using Mirror;

// l'estat de la partida que els clients mostren (punts, ratxa, onada...)
public struct GameStateMsg : NetworkMessage
{
    public int wave;
    public bool inWave;
    public int score, combo, maxCombo;
    public float comboLeft, scoreMul;
    public bool noShooting, bossMusic;
    public byte difficulty; // la dificultat de la partida (la de l'amfitrió, per a tothom)
    public byte act;        // la sala on és l'amfitrió
}

public enum FlowKind : byte
{
    WaveStarted,    // a = onada, b = esdeveniment
    WaveCleared,    // a = 1 si ha estat perfecta
    RoundComplete,  // a = onada
    ActTransition,  // a = la sala següent
    Overtime,       // a = la primera onada de les hores extres
    BossIntro,      // a = índex del cap (-1 = el Fantasma), b = 1 enfurismat, s = rètol
    TrackBoss,      // netId, s = nom, a = color, b = punt feble
    Chest,          // s = títol
    BossIntroSkip,  // l'amfitrió ha saltat (una part de) la presentació del cap
    HostDeciding,   // a = 1: l'amfitrió tria si continuen en mode infinit (els clients esperen); a = 0: ja ha triat
    IntertitleSkip, // a = seqüència de cartells: l'amfitrió ha saltat el cartell mut
    TitleEnd,       // a = seqüència de cartells: l'amfitrió ja ha acabat els cartells (els clients tanquen els seus)
    BossIntroEnd,   // l'amfitrió ha acabat la presentació del cap (els clients tanquen la seva, si encara hi és)
}

// client -> amfitrió: punts guanyats al client (plats, objectes)
public struct ScoreAddMsg : NetworkMessage { public int gained; }

// un moment de la partida que l'amfitrió anuncia (els clients el reprodueixen)
public struct FlowMsg : NetworkMessage
{
    public FlowKind kind;
    public int a, b;
    public string s;
    public uint netId;
}

// =====================================================================
//  L'ESTAT I EL RITME DE LA PARTIDA EN LÍNIA (paquet B)
// =====================================================================
// Les onades corren a l'amfitrió; els clients en reben l'estat (cada 0,1 s si canvia) i els moments
// (començar l'onada, acabar-la, canvi de sala, presentació del cap, cofre...) per mostrar-los igual.
public static class NetGameState
{
    const float Interval = 0.1f;
    const float Keepalive = 1f;

    static GameStateMsg last;
    static float nextSend, lastFullSend;
    static bool bossMusicNow;
    static BoonManager boons;
    // la música dels caps a l'amfitrió (la posa el WaveSpawner)
    public static bool HostBossMusic;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Clear(); }

    public static void Clear()
    {
        last = default;
        nextSend = lastFullSend = 0f;
        bossMusicNow = false;
        HostBossMusic = false;
        boons = null;
        BossIntroScreen.ClearRemoteSkips();
        ActManager.ClearRemoteTitles();
        Progression.SetHostDifficulty(-1); // la de l'amfitrió torna a arribar amb el primer estat de la partida
        if (waitBanner != null) Object.Destroy(waitBanner);
        waitBanner = null;
    }

    // ---------- CLIENT: "L'amfitrió està decidint..." ----------
    static GameObject waitBanner;

    static void ShowWaitBanner(bool on)
    {
        if (waitBanner != null) Object.Destroy(waitBanner);
        waitBanner = null;
        if (!on) return;
        waitBanner = new GameObject("EsperaAmfitrio", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
        Canvas cv = waitBanner.GetComponent<Canvas>();
        cv.renderMode = RenderMode.ScreenSpaceOverlay;
        cv.sortingOrder = Plataforma.Tactil ? 85 : 500; // al mòbil, per sota dels controls: el botó de PAUSA (per sortir) s'ha de veure
        UnityEngine.UI.CanvasScaler sc = waitBanner.GetComponent<UnityEngine.UI.CanvasScaler>();
        sc.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f);
        if (Plataforma.Tactil) sc.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
        GameObject dim = new GameObject("Fosc", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        dim.transform.SetParent(waitBanner.transform, false);
        RectTransform drt = (RectTransform)dim.transform;
        drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one; drt.offsetMin = drt.offsetMax = Vector2.zero;
        dim.GetComponent<UnityEngine.UI.Image>().color = new Color(0f, 0f, 0f, 0.6f);
        GameObject tg = new GameObject("Text", typeof(RectTransform));
        tg.transform.SetParent(ZonaSegura.Dins(waitBanner.transform), false);
        TMPro.TextMeshProUGUI tx = tg.AddComponent<TMPro.TextMeshProUGUI>();
        tx.text = "HEU SOBREVISCUT!\n<size=60%>L'amfitrió està decidint si continueu en mode infinit...</size>";
        tx.fontSize = 64f;
        tx.alignment = TMPro.TextAlignmentOptions.Center;
        tx.color = Color.white;
        RectTransform trt = tx.rectTransform;
        trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = trt.offsetMax = Vector2.zero;
    }

    // amfitrió: des de l'OnStartServer
    public static void RegisterServerHandlers()
    {
        NetworkServer.RegisterHandler<ScoreAddMsg>(OnScoreAdd, false);
    }

    public static void SendScore(int gained)
    {
        if (gained <= 0 || !NetworkClient.isConnected) return;
        NetworkClient.Send(new ScoreAddMsg { gained = gained });
    }

    static void OnScoreAdd(NetworkConnectionToClient conn, ScoreAddMsg m)
    {
        if (ScoreManager.Instance != null) ScoreManager.Instance.AddNetScore(Mathf.Clamp(m.gained, 0, 100000));
    }

    public static void RegisterHandlers()
    {
        NetworkClient.RegisterHandler<GameStateMsg>(OnState, false);
        NetworkClient.RegisterHandler<FlowMsg>(OnFlow, false);
    }

    // ---------- AMFITRIÓ ----------

    static GameStateMsg Build()
    {
        ScoreManager sm = ScoreManager.Instance;
        WaveSpawner ws = WaveSpawner.Instance;
        return new GameStateMsg
        {
            wave = ws != null ? ws.currentWave : 0,
            inWave = ws != null && ws.InWave,
            score = sm != null ? sm.totalScore : 0,
            combo = sm != null ? sm.Combo : 0,
            maxCombo = sm != null ? sm.MaxCombo : 0,
            comboLeft = sm != null ? sm.ComboTimeLeft : 0f,
            scoreMul = sm != null ? sm.scoreMultiplier : 1f,
            noShooting = WaveEvents.NoShooting,
            bossMusic = HostBossMusic,
            difficulty = (byte)Progression.Difficulty,
            act = (byte)(ws != null && ws.actManager != null ? ws.actManager.currentAct : 0),
        };
    }

    // el jugador de l'amfitrió ho crida cada fotograma
    public static void ServerTick()
    {
        if (!NetworkServer.active || Time.unscaledTime < nextSend) return;
        nextSend = Time.unscaledTime + Interval;
        GameStateMsg m = Build();
        bool same = m.wave == last.wave && m.inWave == last.inWave && m.score == last.score && m.combo == last.combo
                    && m.maxCombo == last.maxCombo && Mathf.Abs(m.scoreMul - last.scoreMul) < 0.001f
                    && m.noShooting == last.noShooting && m.bossMusic == last.bossMusic
                    && m.difficulty == last.difficulty && m.act == last.act;
        if (same && Time.unscaledTime - lastFullSend < Keepalive) return;
        last = m;
        lastFullSend = Time.unscaledTime;
        foreach (NetworkConnectionToClient c in NetworkServer.connections.Values)
            if (c != null && !(c is LocalConnectionToClient) && c.isReady) c.Send(m);
    }

    // un client nou: l'estat d'ara
    public static void SendTo(NetworkConnectionToClient conn)
    {
        if (conn == null || conn is LocalConnectionToClient) return;
        conn.Send(Build());
        // si entra (o torna) a mitges: sense els cartells que ja han passat, que ja es fan hores extres,
        // i la barra dels caps que hi ha ara
        WaveSpawner ws = WaveSpawner.Instance;
        if (ws == null) return;
        if (ws.InWave && ws.actManager != null) conn.Send(new FlowMsg { kind = FlowKind.TitleEnd, a = ws.actManager.TitlesDone });
        if (ws.actManager != null && ws.actManager.Overtime)
            conn.Send(new FlowMsg { kind = FlowKind.Overtime, a = ws.actManager.OvertimeStartWave, b = ws.currentWave });
        if (ws.bossManager != null)
            ws.bossManager.ForEachTracked((e, name, color) =>
            {
                uint id = NetWorld.IdOf(e);
                if (id != 0) conn.Send(new FlowMsg { kind = FlowKind.TrackBoss, a = PackColor(color), b = (int)e.weakness, s = name, netId = id });
            });
    }

    // l'amfitrió anuncia un moment de la partida (sense xarxa no fa res)
    public static void Flow(FlowKind kind, int a = 0, int b = 0, string s = null, uint netId = 0)
    {
        if (!NetworkServer.active) return;
        FlowMsg m = new FlowMsg { kind = kind, a = a, b = b, s = s, netId = netId };
        foreach (NetworkConnectionToClient c in NetworkServer.connections.Values)
            if (c != null && !(c is LocalConnectionToClient) && c.isReady) c.Send(m);
    }

    // ---------- CLIENT ----------

    static void OnState(GameStateMsg m)
    {
        if (NetworkServer.active) return;
        Progression.SetHostDifficulty(m.difficulty);
        if (ScoreManager.Instance != null) ScoreManager.Instance.ApplyNet(m.score, m.combo, m.maxCombo, m.comboLeft, m.scoreMul);
        if (WaveSpawner.Instance != null)
        {
            WaveSpawner.Instance.currentWave = m.wave;
            if (WaveSpawner.Instance.actManager != null) WaveSpawner.Instance.actManager.ApplyNetAct(m.act);
        }
        WaveEvents.NoShooting = m.noShooting;
        if (m.bossMusic != bossMusicNow)
        {
            bossMusicNow = m.bossMusic;
            AudioManager.SetBossMusic(m.bossMusic);
        }
    }

    static BoonManager Boons
    {
        get
        {
            if (boons == null && WaveSpawner.Instance != null) boons = WaveSpawner.Instance.boonManager;
            if (boons == null) boons = Object.FindAnyObjectByType<BoonManager>();
            return boons;
        }
    }

    static void OnFlow(FlowMsg m)
    {
        if (NetworkServer.active) return;
        WaveSpawner ws = WaveSpawner.Instance;
        ActManager act = ws != null ? ws.actManager : null;
        switch (m.kind)
        {
            case FlowKind.WaveStarted:
                if (ws != null) ws.currentWave = m.a;
                if (act != null) act.OnWaveStarted(m.a);
                WaveEvents.BeginLocal((WaveEventKind)m.b);
                break;
            case FlowKind.WaveCleared:
                WaveEvents.End();
                ScoreManager.RaiseWaveEnded(m.a != 0);
                break;
            case FlowKind.RoundComplete:
                if (act != null) act.StartCoroutine(act.ShowRoundComplete(m.a));
                break;
            case FlowKind.ActTransition:
                if (act != null) act.StartCoroutine(act.TransitionToNextAct(m.a, m.b > 0 ? m.b : -1));
                break;
            case FlowKind.Overtime:
                if (ws != null) ws.endless = true;
                RunStats.endless = true;
                if (act != null)
                {
                    act.StartOvertime(m.a);
                    if (m.b > 0) act.OnWaveStarted(m.b); // qui entra a mitges: la llum i el rellotge d'ara
                }
                break;
            case FlowKind.BossIntro:
                {
                    int introIndex = BossIntroScreen.AnnounceRemote(); // per tancar-la quan l'amfitrió acabi la seva
                    if (ws != null) ws.StartCoroutine(ws.PlayBossIntroNet(m.a, m.b != 0, m.s, introIndex));
                }
                break;
            case FlowKind.TrackBoss:
                NetCombat.Run(TrackBossSoon(m.netId, m.s, (uint)m.a, (DmgKind)m.b));
                break;
            case FlowKind.Chest:
                if (Boons != null) Boons.OpenChestOnline(m.s);
                break;
            case FlowKind.BossIntroSkip:
                BossIntroScreen.SkipRemote();
                break;
            case FlowKind.HostDeciding:
                ShowWaitBanner(m.a != 0);
                break;
            case FlowKind.IntertitleSkip:
                ActManager.RemoteIntertitleSkip(m.a);
                break;
            case FlowKind.TitleEnd:
                ActManager.RemoteTitleEnd(m.a);
                break;
            case FlowKind.BossIntroEnd:
                BossIntroScreen.EndRemote();
                break;
        }
    }

    // el cap arriba per xarxa una mica després de l'avís: s'espera (fins a 5 s)
    static IEnumerator TrackBossSoon(uint netId, string name, uint rgba, DmgKind weakness)
    {
        Color color = new Color32((byte)(rgba >> 24), (byte)(rgba >> 16), (byte)(rgba >> 8), 255);
        float until = Time.unscaledTime + 5f;
        while (Time.unscaledTime < until)
        {
            Enemy e = NetWorld.EnemyById(netId);
            WaveSpawner ws = WaveSpawner.Instance;
            if (e != null && ws != null && ws.bossManager != null)
            {
                e.weakness = weakness; // abans de la barra: hi surt escrit
                ws.bossManager.TrackBoss(e, name, color);
                yield break;
            }
            yield return null;
        }
    }

    public static int PackColor(Color c)
    {
        Color32 k = c;
        return (int)(((uint)k.r << 24) | ((uint)k.g << 16) | ((uint)k.b << 8) | 255u);
    }
}
