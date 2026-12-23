using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// =====================================================================
//  ESDEVENIMENTS A LES ONADES
// =====================================================================
// De tant en tant una onada és especial (a partir de l'onada 3, un 30% de les vegades, mai en una
// onada de cap ni dues seguides). Es veu un cartell en començar i un rètol a dalt mentre dura.
//
//   HORA PUNTA       el doble de clients, que surten el doble de ràpid (×1,5 punts)
//   TALL DE LLUM     se'n va la llum: només veus al teu voltant (no a la Teulada, que ja és fosca)
//   CLIENT VIP       un client daurat amb corona fuig de tu: despatxa'l abans de 15 s i dona molts punts
//   HAPPY HOUR       els clients deixen premis en morir
//   RACIONS GEGANTS  la meitat de clients, però enormes i resistents (×3 punts)
//   INSPECCIÓ        de tant en tant, 4 s sense poder llançar menjar (el dash i l'habilitat sí) (×1,5 punts)
//   ANIVERSARI       pastissos per la sala: si els dispares esclaten i esquitxen; si els toques, monedes
//   HORA BOJA        clients més ràpids... i tu també: corres i llances més de pressa (×1,5 punts)
//   RESSENYA         un crític mira: si acabes l'onada sense que et toquin, propines
public enum WaveEventKind { None, HoraPunta, TallDeLlum, ClientVip, HappyHour, RacionsGegants, Inspeccio, Aniversari, HoraBoja, Ressenya }

public static class WaveEvents
{
    public const int FirstWave = 3;
    public const float Chance = 0.3f;

    public static WaveEventKind Current { get; private set; }
    public static WaveEventKind ForcedNext = WaveEventKind.None; // el mode de prova (F9) en pot forçar un

    static WaveEventKind last;
    static GameObject darkness;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init()
    {
        Reset();
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m) { Reset(); }

    static void Reset()
    {
        Current = WaveEventKind.None;
        last = WaveEventKind.None;
        ForcedNext = WaveEventKind.None;
        Enemy.OnKilled -= HappyHourDrop;
        // si la partida s'ha tallat a mitja onada, la corrutina morta no ha pogut netejar res:
        // la velocitat d'Enemy ja es reinicia sola i el jugador és nou, només cal oblidar l'estat
        NoShooting = false;
        hitThisWave = false;
        crazyActive = false;
        darkness = null; // s'ha destruït amb l'escena
    }

    public static string Title(WaveEventKind k)
    {
        switch (k)
        {
            case WaveEventKind.HoraPunta: return "HORA PUNTA";
            case WaveEventKind.TallDeLlum: return "TALL DE LLUM";
            case WaveEventKind.ClientVip: return "CLIENT VIP";
            case WaveEventKind.HappyHour: return "HAPPY HOUR";
            case WaveEventKind.RacionsGegants: return "RACIONS GEGANTS";
            case WaveEventKind.Inspeccio: return "INSPECCIÓ SANITÀRIA";
            case WaveEventKind.Aniversari: return "FESTA D'ANIVERSARI";
            case WaveEventKind.HoraBoja: return "HORA BOJA";
            case WaveEventKind.Ressenya: return "RESSENYA EN DIRECTE";
        }
        return "";
    }

    public static string Subtitle(WaveEventKind k)
    {
        switch (k)
        {
            case WaveEventKind.HoraPunta: return "El doble de clients! (×1,5 punts)";
            case WaveEventKind.TallDeLlum: return "S'ha anat la llum...";
            case WaveEventKind.ClientVip: return "Atrapa el client daurat abans que marxi!";
            case WaveEventKind.HappyHour: return "Els clients deixen premis";
            case WaveEventKind.RacionsGegants: return "Menys clients, però enormes (×3 punts)";
            case WaveEventKind.Inspeccio: return "De tant en tant no es pot llançar menjar! (×1,5 punts)";
            case WaveEventKind.Aniversari: return "Pastissos per tot arreu: dispara'ls o agafa'ls";
            case WaveEventKind.HoraBoja: return "Tothom va més de pressa... tu també! (×1,5 punts)";
            case WaveEventKind.Ressenya: return "Acaba l'onada sense que et toquin: propines!";
        }
        return "";
    }

    public static Color Tint(WaveEventKind k)
    {
        switch (k)
        {
            case WaveEventKind.HoraPunta: return new Color(1f, 0.55f, 0.3f);
            case WaveEventKind.TallDeLlum: return new Color(0.6f, 0.7f, 1f);
            case WaveEventKind.ClientVip: return new Color(1f, 0.85f, 0.3f);
            case WaveEventKind.HappyHour: return new Color(0.55f, 1f, 0.6f);
            case WaveEventKind.RacionsGegants: return new Color(1f, 0.5f, 0.7f);
            case WaveEventKind.Inspeccio: return new Color(0.5f, 0.9f, 0.7f);
            case WaveEventKind.Aniversari: return new Color(1f, 0.7f, 0.85f);
            case WaveEventKind.HoraBoja: return new Color(1f, 0.9f, 0.3f);
            case WaveEventKind.Ressenya: return new Color(0.9f, 0.8f, 1f);
        }
        return Color.white;
    }

    // tria l'esdeveniment d'aquesta onada (o cap)
    public static WaveEventKind Roll(int wave, bool bossWave, int act)
    {
        if (ForcedNext != WaveEventKind.None && !bossWave)
        {
            WaveEventKind f = ForcedNext;
            ForcedNext = WaveEventKind.None;
            if (!(f == WaveEventKind.TallDeLlum && (act == 4 || act == 5))) { last = f; return f; }
        }

        bool every = DailyChallenge.Is(DailyChallenge.Rule.TotEspecial) && wave >= 2; // repte del dia: cada onada en té un
        if (bossWave || (!every && (wave < FirstWave || last != WaveEventKind.None || Random.value >= Chance)))
        {
            last = WaveEventKind.None;
            return WaveEventKind.None;
        }

        WaveEventKind k;
        int kinds = System.Enum.GetValues(typeof(WaveEventKind)).Length;
        do { k = (WaveEventKind)Random.Range(1, kinds); }
        while (k == WaveEventKind.TallDeLlum && (act == 4 || act == 5)); // a la Teulada i al Celler ja és fosc

        last = k;
        return k;
    }

    // comença l'onada amb aquest esdeveniment
    public static void Begin(WaveEventKind k, WaveSpawner spawner)
    {
        Current = k;
        if (k == WaveEventKind.None) return;

        WaveEventBanner.Show(Title(k), Subtitle(k), Tint(k));
        AudioManager.Play("event");

        switch (k)
        {
            case WaveEventKind.TallDeLlum:
                darkness = new GameObject("TallDeLlum");
                DarknessHazard d = darkness.AddComponent<DarknessHazard>();
                d.lightRadius = 5f;
                d.darkness = 0.9f;
                break;
            case WaveEventKind.HappyHour:
                Enemy.OnKilled -= HappyHourDrop;
                Enemy.OnKilled += HappyHourDrop;
                break;
            case WaveEventKind.ClientVip:
                if (spawner != null) spawner.StartCoroutine(SpawnVipSoon(spawner));
                break;
            case WaveEventKind.Inspeccio:
                if (spawner != null) spawner.StartCoroutine(Inspections());
                break;
            case WaveEventKind.Aniversari:
                for (int i = 0; i < 6; i++) BirthdayCake.Spawn(HazardFx.RandomPoint(2.5f));
                break;
            case WaveEventKind.HoraBoja:
                Enemy.speedMultiplier *= 1.35f;
                crazyActive = true;
                // cooperatiu: tots els jugadors corren més; el que se li suma es guarda a sobre de cadascú
                foreach (PlayerHealth ph in PlayerRef.All)
                {
                    if (ph == null) continue;
                    PlayerMovement pm = ph.GetComponent<PlayerMovement>();
                    if (pm == null) continue;
                    EnemyEffectTimers tm = EnemyEffectTimers.Of(pm.gameObject);
                    pm.speed -= tm.crazySpeed; // per si de cas ja en tenia (no s'acumula)
                    tm.crazySpeed = pm.speed * 0.35f;
                    pm.speed += tm.crazySpeed;
                }
                break;
            case WaveEventKind.Ressenya:
                hitThisWave = false;
                break;
        }
    }

    // en línia, als clients: l'esdeveniment que ha començat a l'amfitrió, només la part d'aquest ordinador
    // (el rètol, la foscor i córrer més amb l'Hora boja; el so i el món ja arriben de l'amfitrió)
    public static void BeginLocal(WaveEventKind k)
    {
        Current = k;
        if (k == WaveEventKind.None) return;
        WaveEventBanner.Show(Title(k), Subtitle(k), Tint(k));
        switch (k)
        {
            case WaveEventKind.TallDeLlum:
                darkness = new GameObject("TallDeLlum");
                DarknessHazard d = darkness.AddComponent<DarknessHazard>();
                d.lightRadius = 5f;
                d.darkness = 0.9f;
                break;
            case WaveEventKind.HoraBoja:
                Enemy.speedMultiplier *= 1.35f; // es desfà a End (aquí no mou cap client de debò)
                crazyActive = true;
                foreach (PlayerHealth ph in PlayerRef.All)
                {
                    if (ph == null) continue;
                    PlayerMovement pm = ph.GetComponent<PlayerMovement>();
                    if (pm == null) continue;
                    EnemyEffectTimers tm = EnemyEffectTimers.Of(pm.gameObject);
                    pm.speed -= tm.crazySpeed;
                    tm.crazySpeed = pm.speed * 0.35f;
                    pm.speed += tm.crazySpeed;
                }
                break;
            case WaveEventKind.Ressenya:
                hitThisWave = false;
                break;
        }
    }

    // ---------- els esdeveniments nous ----------
    public static bool NoShooting;      // inspecció: ara no es pot llançar menjar
    static bool hitThisWave, crazyActive;

    // el PlayerHealth ho crida quan et toquen
    public static void OnPlayerHit() { hitThisWave = true; }

    // l'Hora boja: també llances més de pressa (cada frame, mentre dura). Sense paràmetre: tots els jugadors
    public static void Tick()
    {
        if (Current != WaveEventKind.HoraBoja) return;
        foreach (PlayerHealth ph in PlayerRef.All)
        {
            if (ph == null) continue;
            PlayerShooting s = ph.GetComponent<PlayerShooting>();
            if (s != null) s.GrantHaste(0.2f);
        }
    }

    // el mateix, només per a un jugador (el PlayerShooting de cadascú el pot cridar amb 'this')
    public static void Tick(PlayerShooting s)
    {
        if (Current == WaveEventKind.HoraBoja && s != null) s.GrantHaste(0.2f);
    }

    static System.Collections.IEnumerator Inspections()
    {
        yield return new WaitForSeconds(4f);
        while (Current == WaveEventKind.Inspeccio)
        {
            Transform p = PlayerRef.Transform;
            if (p != null) HazardFx.Popup((Vector2)p.position + Vector2.up * 1.8f, "INSPECCIÓ! NO ES LLANÇA MENJAR!", new Color(0.5f, 1f, 0.7f), 1.4f);
            AudioManager.Play("event", 0.6f, 1.3f);
            NoShooting = true;
            yield return new WaitForSeconds(4f);
            NoShooting = false;
            if (p != null) HazardFx.Popup((Vector2)p.position + Vector2.up * 1.8f, "TOT CORRECTE. A CUINAR!", new Color(0.5f, 1f, 0.7f), 1f);
            yield return new WaitForSeconds(Random.Range(7f, 10f));
        }
        NoShooting = false;
    }

    static System.Collections.IEnumerator SpawnVipSoon(WaveSpawner spawner)
    {
        yield return new WaitForSeconds(1.5f); // que primer surtin uns quants clients normals
        if (spawner == null || Current != WaveEventKind.ClientVip) yield break;
        Enemy vip = spawner.SpawnExtra(spawner.FastestWalkerPrefab());
        if (vip != null) vip.gameObject.AddComponent<VipClient>();
    }

    // l'onada s'ha acabat
    public static void End()
    {
        NoShooting = false;
        if (crazyActive)
        {
            crazyActive = false;
            Enemy.speedMultiplier /= 1.35f;
            foreach (PlayerHealth ph in PlayerRef.All)
            {
                if (ph == null) continue;
                EnemyEffectTimers tm = ph.GetComponent<EnemyEffectTimers>();
                PlayerMovement pm = ph.GetComponent<PlayerMovement>();
                if (tm == null || pm == null) continue;
                pm.speed -= tm.crazySpeed;
                tm.crazySpeed = 0f;
            }
        }
        if (Current == WaveEventKind.Ressenya && !hitThisWave && !PlayerHealth.IsDying)
        {
            Progression.AddTips(15);
            Achievements.Unlock("review");
            Transform p = PlayerRef.Transform;
            if (p != null) HazardFx.Popup((Vector2)p.position + Vector2.up * 1.8f, "CINC ESTRELLES! +15 propines", new Color(1f, 0.9f, 0.4f), 2f);
            AudioManager.Play("challenge");
        }
        BirthdayCake.ClearAll();
        if (darkness != null) Object.Destroy(darkness);
        darkness = null;
        Enemy.OnKilled -= HappyHourDrop;
        Current = WaveEventKind.None;
        WaveEventBanner.HideTag();
    }

    public static int AdjustCount(int count)
    {
        switch (Current)
        {
            case WaveEventKind.HoraPunta: return count * 2;
            case WaveEventKind.RacionsGegants: return Mathf.Max(2, count / 2);
        }
        return count;
    }

    public static float AdjustInterval(float interval)
    {
        return Current == WaveEventKind.HoraPunta ? interval * 0.5f : interval;
    }

    // cada client que surt durant l'onada
    public static void OnEnemySpawned(Enemy e)
    {
        if (e == null || e.isBoss) return;
        switch (Current)
        {
            case WaveEventKind.HoraPunta:
            case WaveEventKind.Inspeccio:
            case WaveEventKind.HoraBoja:
                e.points = Mathf.RoundToInt(e.points * 1.5f);
                break;
            case WaveEventKind.RacionsGegants:
                e.transform.localScale *= 1.35f;
                e.OverrideStats(Mathf.RoundToInt(e.MaxHealth * 2.5f), e.speed * 0.9f);
                e.points *= 3;
                break;
        }
    }

    static void HappyHourDrop(Enemy e)
    {
        if (!NetGame.IsAuthority) return; // en línia, els objectes del món els crea l'amfitrió
        if (e == null || Random.value > 0.45f) return;
        Pickup.SpawnDrop(e.transform.position); // ja porta un 25% de no deixar res
    }
}

// ---------- EL CLIENT VIP: daurat, amb corona, fuig de tu i marxa al cap de 15 s ----------
public class VipClient : MonoBehaviour
{
    const float Lifetime = 15f;
    const float KeepAway = 6f;

    private Enemy enemy;
    private Rigidbody2D rb;
    private float leaveAt;
    private TextMeshPro timer;
    private int segonsVistos = -1;
    private float strafe = 1f;
    private bool gone;

    void Start()
    {
        enemy = GetComponent<Enemy>();
        rb = GetComponent<Rigidbody2D>();
        enemy.externalMovement = true;
        enemy.SetTint(new Color(1f, 0.88f, 0.45f));
        enemy.OverrideStats(Mathf.Max(3, enemy.MaxHealth), 3.4f);
        enemy.points = 0; // el premi va a part (en matar-lo)
        EnemyVariants.AddAccessory(transform, "Corona", PropArt.Crown(), new Vector2(0f, 0.62f), 2);
        leaveAt = Time.time + Lifetime;
        strafe = Random.value < 0.5f ? 1f : -1f;

        GameObject go = new GameObject("CompteEnrere");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = new Vector3(0f, 1.15f, 0f);
        timer = go.AddComponent<TextMeshPro>();
        if (TMP_Settings.defaultFontAsset != null) timer.font = TMP_Settings.defaultFontAsset;
        timer.fontSize = 3.5f;
        timer.fontStyle = FontStyles.Bold;
        timer.alignment = TextAlignmentOptions.Center;
        timer.color = new Color(1f, 0.88f, 0.3f);
        timer.outlineWidth = 0.25f;
        timer.outlineColor = new Color32(45, 26, 30, 255);
        timer.sortingOrder = 61;
        timer.rectTransform.sizeDelta = new Vector2(3f, 1f);
    }

    void OnEnable() { Enemy.OnKilled += HandleKilled; }
    void OnDisable() { Enemy.OnKilled -= HandleKilled; }

    void HandleKilled(Enemy e)
    {
        if (e != enemy || gone) return;
        gone = true;
        int wave = WaveSpawner.Instance != null ? WaveSpawner.Instance.currentWave : 1;
        int bonus = 60 * Mathf.Max(1, wave);
        if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(bonus);
        Progression.OnVipCaught();
        AudioManager.Play("coin_big");
        Vector2 pos = transform.position;
        HazardFx.Popup(pos + Vector2.up * 1.2f, "VIP ATRAPAT! +" + bonus, new Color(1f, 0.85f, 0.3f), 1.8f);
        for (int i = 0; i < 3; i++)
            Pickup.Spawn(pos + Random.insideUnitCircle * 1.2f, PickupType.Points);
    }

    void Update()
    {
        if (gone || enemy == null || enemy.IsDead) return;
        float left = leaveAt - Time.time;
        if (timer != null)
        {
            int segons = Mathf.CeilToInt(Mathf.Max(0f, left));
            if (segons != segonsVistos) { segonsVistos = segons; timer.text = segons.ToString(); } // només quan canvia
            timer.transform.rotation = Quaternion.identity;
        }
        if (left <= 0f)
        {
            gone = true;
            HazardFx.Popup((Vector2)transform.position + Vector2.up * 1.2f, "EL VIP HA MARXAT...", new Color(0.8f, 0.8f, 0.85f), 1.6f);
            EnemyVariants.Burst(transform.position, 0.8f, new Color(1f, 0.9f, 0.5f, 0.6f));
            enemy.RemoveSilently();
        }
    }

    void FixedUpdate()
    {
        if (gone || enemy == null || rb == null || enemy.IsStunned) return;
        Transform player = enemy.Target; // cooperatiu: fuig del jugador dret més proper
        if (player == null) { rb.linearVelocity = Vector2.zero; return; }

        Vector2 away = rb.position - (Vector2)player.position;
        float dist = away.magnitude;
        Vector2 dir = away / Mathf.Max(0.01f, dist);
        Vector2 side = new Vector2(-dir.y, dir.x) * strafe;

        // fuig, però de costat: si només fugís en línia recta es quedaria arraconat
        Vector2 move = dist < KeepAway ? (dir + side * 0.8f) : side;

        Vector2 c = HazardManager.ArenaCenter;
        Vector2 half = HazardManager.ArenaSize * 0.5f - Vector2.one * 2.2f;
        Vector2 p = rb.position;
        if (Mathf.Abs(p.x - c.x) > half.x || Mathf.Abs(p.y - c.y) > half.y)
        {
            move += (c - p).normalized * 2f;
            if (Random.value < 0.02f) strafe = -strafe;
        }

        rb.linearVelocity = move.normalized * enemy.MoveSpeed;
    }
}

// ---------- EL CARTELL ----------
// Un cartell gran en començar l'onada, i després un rètol petit a dalt mentre dura l'esdeveniment.
public class WaveEventBanner : MonoBehaviour
{
    static WaveEventBanner instance;

    private TextMeshProUGUI title, subtitle, tag;
    private CanvasGroup big;
    private float shownAt = -10f;

    public static void Show(string t, string sub, Color color)
    {
        if (instance == null) instance = new GameObject("CartellEsdeveniment").AddComponent<WaveEventBanner>();
        instance.title.text = t;
        instance.title.color = color;
        instance.subtitle.text = sub;
        instance.tag.text = "— " + t + " —"; // (la font no té el caràcter de l'estrella)
        instance.tag.color = color;
        instance.tag.gameObject.SetActive(true);
        instance.shownAt = Time.unscaledTime;
    }

    public static void HideTag()
    {
        if (instance != null) instance.tag.gameObject.SetActive(false);
    }

    void Awake()
    {
        GameObject canvasGo = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        if (Plataforma.Tactil) scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        GameObject bigGo = new GameObject("Gran", typeof(RectTransform), typeof(CanvasGroup));
        bigGo.transform.SetParent(canvasGo.transform, false);
        RectTransform brt = bigGo.GetComponent<RectTransform>();
        brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = brt.offsetMax = Vector2.zero;
        big = bigGo.GetComponent<CanvasGroup>();
        big.alpha = 0f;
        big.blocksRaycasts = false;

        title = EndScreenUI.CreateText(bigGo.transform, "Titol", "", 110f, new Vector2(0.5f, 0.66f), new Vector2(1600f, 150f), Color.white, true);
        title.outlineWidth = 0.25f;
        title.outlineColor = new Color32(30, 20, 24, 255);
        subtitle = EndScreenUI.CreateText(bigGo.transform, "Subtitol", "", 44f, new Vector2(0.5f, 0.56f), new Vector2(1600f, 70f), new Color(1f, 0.95f, 0.85f));
        subtitle.outlineWidth = 0.2f;
        subtitle.outlineColor = new Color32(30, 20, 24, 255);
        tag = EndScreenUI.CreateText(canvasGo.transform, "Retol", "", 30f, new Vector2(0.5f, 0.86f), new Vector2(800f, 50f), Color.white, true);
        tag.outlineWidth = 0.2f;
        tag.outlineColor = new Color32(30, 20, 24, 255);
        foreach (TextMeshProUGUI t in new[] { title, subtitle, tag }) t.raycastTarget = false;
        tag.gameObject.SetActive(false);
    }

    void OnDestroy() { if (instance == this) instance = null; }

    void Update()
    {
        // entra, s'hi està una estona i se'n va (en temps real: el joc no s'atura)
        float t = Time.unscaledTime - shownAt;
        float a = t < 0.25f ? t / 0.25f : t < 2.2f ? 1f : Mathf.Clamp01(1f - (t - 2.2f) / 0.5f);
        big.alpha = a;
        float s = t < 0.25f ? Mathf.Lerp(1.4f, 1f, t / 0.25f) : 1f;
        title.transform.localScale = Vector3.one * s;

        if (tag.gameObject.activeSelf)
        {
            Color c = tag.color;
            c.a = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 3f);
            tag.color = c;
        }
    }
}

// ---------- FESTA D'ANIVERSARI: els pastissos de la sala ----------
// si un tret el toca, esclata i esquitxa nata (fa mal als clients); si el toques tu, deixa monedes
public class BirthdayCake : MonoBehaviour
{
    static readonly System.Collections.Generic.List<BirthdayCake> all = new System.Collections.Generic.List<BirthdayCake>();
    static Sprite cake, splat;
    bool done;

    public static void Spawn(Vector2 pos)
    {
        if (cake == null) cake = Resources.Load<Sprite>("DishFx/Pastis");
        if (splat == null) splat = Resources.Load<Sprite>("DishFx/Nata");
        GameObject go = new GameObject("PastisAniversari");
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * 1.1f;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = cake != null ? cake : HazardFx.Circle();
        sr.sortingOrder = 2;
        CircleCollider2D col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.45f;
        all.Add(go.AddComponent<BirthdayCake>());
        NetWorld.TrackVisual(go); // en línia, els clients també el veuen
        Fx.Sparkles(pos, new Color(1f, 0.7f, 0.85f), 6, 0.6f);
    }

    public static void ClearAll()
    {
        foreach (BirthdayCake c in all) if (c != null) { Fx.Poof(c.transform.position); Destroy(c.gameObject); }
        all.Clear();
    }

    void Update()
    {
        if (Random.value < Time.deltaTime * 1.5f) Fx.Sparkle((Vector2)transform.position + new Vector2(0f, 0.6f), new Color(1f, 0.85f, 0.3f)); // l'espelma
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (done) return;
        Vector2 p = transform.position;
        if (other.GetComponent<Projectile>() != null)
        {
            done = true;
            Fx.Shockwave(p, 1.6f, new Color(1f, 0.97f, 0.9f));
            Fx.Sparkles(p, new Color(1f, 0.95f, 0.9f), 12, 1.6f);
            AudioManager.Play("table", 0.7f, 1.3f);
            DishUtil.HitCircle(p, 1.8f, 6 + DishUtil.Bonus, 7f, DmgKind.Explosion);
            if (splat != null) BossPuddle.Spawn(p, 1.4f, 3f, splat, Color.white, 0f, null);
            Destroy(gameObject);
        }
        else if (other.GetComponent<PlayerHealth>() != null)
        {
            done = true;
            for (int i = 0; i < 4; i++) XpCoin.Spawn(p + Random.insideUnitCircle * 0.5f, 1);
            HazardFx.Popup(p + Vector2.up, "PER MOLTS ANYS!", new Color(1f, 0.7f, 0.85f), 1f);
            Achievements.Unlock("cake");
            AudioManager.Play("coin_big", 0.7f);
            Destroy(gameObject);
        }
    }

    void OnDestroy() { all.Remove(this); }
}
