using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// =====================================================================
//  RECEPTARI I BESTIARI
// =====================================================================
// Tot el que has descobert entre partides (es guarda al dispositiu):
//  - PLATS: els que has triat mai. Els altres surten com a silueta amb "???".
//  - CONJUNTS: els que has completat. Dels altres, es veuen els dos tipus de plat que cal combinar.
//  - CLIENTS: els clients i caps que has despatxat, amb quants n'has despatxat.
//    Dels caps, a més, tots els atacs que fan (AtacsCaps).
// S'obre des del menú principal (botó "Receptari").
public static class Codex
{
    // ---------- DESCOBRIMENTS ----------

    public static void DiscoverDish(Boon b) { if (b != null) { PlayerPrefs.SetInt("seen_dish_" + BoonManager.DishKey(b), 1); Stats.Add("dishes"); } }
    public static bool DishSeen(Boon b) { return b != null && PlayerPrefs.GetInt("seen_dish_" + BoonManager.DishKey(b), 0) == 1; }
    public static void DiscoverSet(SetId id) { PlayerPrefs.SetInt("seen_set_" + id, 1); }
    public static bool SetSeen(SetId id) { return PlayerPrefs.GetInt("seen_set_" + id, 0) == 1; }
    public static int Kills(string key) { return PlayerPrefs.GetInt("kills_" + key, 0); }
    public static void DiscoverEvo(EvoId id)
    {
        PlayerPrefs.SetInt("seen_evo_" + id, 1);
        Stats.Add("evos");
        Achievements.Unlock("evo1");
        int n = 0;
        foreach (Evo.Def d in Evo.All) if (EvoSeen(d.id)) n++;
        if (n >= 5) Achievements.Unlock("evo5");
    }
    public static bool EvoSeen(EvoId id) { return PlayerPrefs.GetInt("seen_evo_" + id, 0) == 1; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init()
    {
        Enemy.OnKilled -= OnKilled;
        Enemy.OnKilled += OnKilled;
    }

    static void OnKilled(Enemy e)
    {
        if (e == null || SceneManager.GetActiveScene().name != SceneNames.Game) return;
        string key = ClientKey(e);
        PlayerPrefs.SetInt("kills_" + key, Kills(key) + 1); // es desa amb el proper PlayerPrefs.Save()
    }

    // quin client és (per al Bestiari)
    public static string ClientKey(Enemy e)
    {
        if (!string.IsNullOrEmpty(e.NetKey)) return e.NetKey; // en línia: la que ha calculat l'amfitrió
        if (e.isBoss)
        {
            if (e.GetComponent<BossDrunkBrain>() != null) return "Borratxo";
            if (e.GetComponent<BossChefBrain>() != null) return "XefRenegat";
            if (e.GetComponent<BossVipBrain>() != null) return "ClientVIP";
            if (e.GetComponent<BossInspectorBrain>() != null) return "Inspectora";
            if (e.GetComponent<BossTvBrain>() != null) return "CriticaTV";
            if (e.GetComponent<BossSommelierBrain>() != null) return "Sommelier";
            if (e.GetComponent<BossGelaterBrain>() != null) return "Gelater";
            if (e.GetComponent<BossGhostBrain>() != null) return "Fantasma";
            return "Critic";
        }
        if (e.GetComponent<Golafre>() != null) return "Golafre";
        if (e.GetComponent<OllaPressio>() != null) return "Olla";
        if (e.GetComponent<SafataEscut>() != null) return "Safata";
        if (e.GetComponent<Cambrer>() != null) return "Cambrer";
        if (e.GetComponent<ClientNen>() != null) return "Nen";
        if (e.GetComponent<ClientIaia>() != null) return "Iaia";
        if (e.GetComponent<ClientTurista>() != null) return "Turista";
        if (e.GetComponent<ClientRepartidor>() != null) return "Repartidor";
        if (e.GetComponent<ClientInfluencer>() != null) return "Influencer";
        if (e.GetComponent<ClientMim>() != null) return "Mim";
        string n = e.gameObject.name;
        if (n.StartsWith("EnemyFast")) return "EnemyFast";
        if (n.StartsWith("EnemyShooter")) return "EnemyShooter";
        if (n.StartsWith("EnemyTank")) return "EnemyTank";
        return "Enemy";
    }

    // ---------- LA LLISTA DE CLIENTS ----------

    public class ClientInfo
    {
        public string key, name, desc, sprite;
        public int firstWave;
        public bool boss;
    }

    public static List<ClientInfo> Clients()
    {
        // les onades són les de l'escena (WaveSpawner.enemyTypes: Normal 1, Ràpid 2, Tirador 3, Tanc 4)
        var list = new List<ClientInfo>
        {
            new ClientInfo { key = "Enemy", name = "EL CLIENT", desc = "Camina cap a tu. Vol el compte... o el xef.", sprite = "Walk/Enemy_Front_1", firstWave = 1 },
            new ClientInfo { key = "EnemyFast", name = "EL CLIENT AFAMAT", desc = "Més ràpid i més fluix.", sprite = "Walk/EnemyFast_Front_1", firstWave = 2 },
            new ClientInfo { key = "EnemyShooter", name = "EL QUE LLANÇA PLATS", desc = "Es queda lluny i et llança plats.", sprite = "Walk/EnemyShooter_Front_1", firstWave = 3 },
            new ClientInfo { key = "EnemyTank", name = "EL CLIENT GROS", desc = "Lent, però n'aguanta molts.", sprite = "Walk/EnemyTank_Front_1", firstWave = 4 },
        };
        EnemyVariants.ForEachInfo((kind, name, hint, wave) =>
            list.Add(new ClientInfo { key = kind.ToString(), name = name, desc = hint + ".", sprite = "Walk/" + kind + "_Front_1", firstWave = wave }));
        list.Add(Boss("Critic", "EL CRÍTIC GASTRONÒMIC", BossType.Critic, 5));
        list.Add(Boss("Borratxo", "EL BORRATXO DE LA BARRA", BossType.Borratxo, 10));
        list.Add(Boss("XefRenegat", "EL XEF RENEGAT", BossType.Cuiner, 15));
        list.Add(Boss("ClientVIP", "EL CLIENT VIP", BossType.Pallas, 20));
        list.Add(Boss("Inspectora", "LA INSPECTORA", BossType.Inspector, 25));
        list.Add(Boss("Sommelier", "EL SOMMELIER", BossType.Sommelier, 30));
        list.Add(Boss("Gelater", "EL GELATER BOIG", BossType.Gelater, 35));
        list.Add(Boss("CriticaTV", "LA CRÍTICA DE LA TELE", BossType.TvCritic, 40));
        list.Add(Boss("Fantasma", "EL FANTASMA DEL RESTAURANT", BossType.Ghost, 40));
        return list;
    }

    static ClientInfo Boss(string key, string name, BossType t, int wave)
    {
        return new ClientInfo { key = key, name = name, desc = BossIntroScreen.HintFor(t) + ".\n<color=#FF9A40>Punt feble: " + DamageKind.Name(DamageKind.WeaknessOf(t)).ToLower() + " (" + DamageKind.Source(DamageKind.WeaknessOf(t)) + ")</color>", sprite = "Walk/" + key + "_1", firstWave = wave, boss = true };
    }
}

// ---------- LA PANTALLA ----------
public class CodexScreen : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    static readonly Color Bg = new Color(0.10f, 0.07f, 0.06f, 0.97f);
    static readonly Color CellCol = new Color(0.22f, 0.16f, 0.12f);
    static readonly Color Gold = new Color(1f, 0.8f, 0.3f);

    private RectTransform root, content;
    private LlistaTactil llista; // al mòbil, la graella es desplaça amb el dit
    private GameObject lastSelected;
    private CanvasGroup sceneGroup; // el canvas de l'escena, bloquejat mentre som oberts
    private bool sceneWasInteractable = true;
    private Image detailIcon;
    private TextMeshProUGUI detailName, detailText, countText;
    const int Tabs = 6;
    private readonly Button[] tabs = new Button[Tabs];
    private int tab;
    private string capObert; // la clau del cap del qual es veuen els atacs (null: cap)
    private Boon[] dishes;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init() { IsOpen = false; }

    public static void Open()
    {
        if (IsOpen) return;
        new GameObject("Receptari").AddComponent<CodexScreen>().Build();
    }

    void Build()
    {
        IsOpen = true;
        sceneGroup = EndScreenUI.LockSceneCanvas(out sceneWasInteractable);
        dishes = BoonManager.DefaultDishes();
        lastSelected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;

        GameObject canvasGo = new GameObject("CanvasReceptari", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 600;
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        root = Rect(canvasGo.transform, "Fons", Vector2.zero, Vector2.one);
        root.gameObject.AddComponent<Image>().color = Bg;
        root = ZonaSegura.Dins(root);
        bool tactil = Plataforma.Tactil;

        EndScreenUI.CreateText(root, "Titol", "RECEPTARI I BESTIARI", tactil ? 54f : 76f, new Vector2(0.5f, tactil ? 0.955f : 0.92f), new Vector2(1400f, tactil ? 64f : 100f), Gold, true).raycastTarget = false;
        countText = EndScreenUI.CreateText(root, "Compte", "", 28f, new Vector2(0.5f, tactil ? 0.9f : 0.855f), new Vector2(1400f, tactil ? 36f : 44f), new Color(1f, 0.92f, 0.78f));
        countText.raycastTarget = false;

        string[] names = { "PLATS", "CONJUNTS", "CLIENTS", "RECEPTES", "MEDALLES", "XIFRES" };
        for (int i = 0; i < Tabs; i++)
        {
            int captured = i;
            tabs[i] = EndScreenUI.CreateButton(root, names[i], new Vector2(0.135f + i * 0.146f, tactil ? 0.82f : 0.785f), new Vector2(255f, tactil ? 112f : 64f), CellCol, () => ShowTab(captured));
        }

        // a l'esquerra la graella, a la dreta el detall
        float y0 = tactil ? 0.14f : 0.13f, y1 = tactil ? 0.755f : 0.73f;
        content = Rect(root, "Contingut", new Vector2(0.04f, y0), new Vector2(0.64f, y1));
        if (tactil)
        {
            llista = LlistaTactil.Crea(content);
            content = llista.Contingut;
        }
        RectTransform detail = Rect(root, "Detall", new Vector2(0.66f, y0), new Vector2(0.96f, y1));
        detail.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.11f, 0.09f);
        detailIcon = Rect(detail, "Icona", new Vector2(0.2f, 0.63f), new Vector2(0.8f, 0.97f)).gameObject.AddComponent<Image>();
        detailIcon.preserveAspect = true;
        detailIcon.raycastTarget = false;
        detailName = EndScreenUI.CreateText(detail, "Nom", "", 40f, new Vector2(0.5f, 0.575f), new Vector2(520f, 60f), Gold, true);
        detailText = EndScreenUI.CreateText(detail, "Text", "", 28f, new Vector2(0.5f, 0.5f), Vector2.zero, Color.white);
        RectTransform dt = detailText.rectTransform; // tot el tros de sota del nom
        dt.anchorMin = new Vector2(0.04f, 0.02f); dt.anchorMax = new Vector2(0.96f, 0.52f);
        dt.offsetMin = dt.offsetMax = Vector2.zero;
        detailText.textWrappingMode = TextWrappingModes.Normal;
        AutoMida(detailName, 26f);
        AutoMida(detailText, 20f);
        detailName.raycastTarget = detailText.raycastTarget = false;

        EndScreenUI.CreateButton(root, "Tornar", new Vector2(0.5f, tactil ? 0.066f : 0.06f), tactil ? new Vector2(400f, 114f) : new Vector2(300f, 70f), new Color(0.20f, 0.45f, 0.25f), Close);

        RefreshCount();
        ShowTab(0);
    }

    // si el text no hi cap, la lletra es fa una mica més petita (fins a 'min')
    static void AutoMida(TextMeshProUGUI t, float min)
    {
        t.enableAutoSizing = true;
        t.fontSizeMax = t.fontSize;
        t.fontSizeMin = min;
    }

    void RefreshCount()
    {
        int d = 0; foreach (Boon b in dishes) if (Codex.DishSeen(b)) d++;
        int ev = 0; foreach (Evo.Def e in Evo.All) if (Codex.EvoSeen(e.id)) ev++;
        int s = 0; foreach (SetBonus set in SetBonuses.All) if (Codex.SetSeen(set.id)) s++;
        List<Codex.ClientInfo> clients = Codex.Clients();
        int c = 0; foreach (Codex.ClientInfo ci in clients) if (Codex.Kills(ci.key) > 0) c++;
        countText.text = "Plats " + d + "/" + dishes.Length + "   ·   Estrella " + ev + "/" + Evo.All.Length + "   ·   Conjunts " + s + "/" + SetBonuses.All.Length + "   ·   Clients " + c + "/" + clients.Count + "   ·   Medalles " + Achievements.Count() + "/" + Achievements.All.Length;
    }

    void ShowTab(int t)
    {
        tab = t;
        capObert = null;
        for (int i = 0; i < Tabs; i++)
            if (tabs[i] != null) tabs[i].GetComponent<Image>().color = i == t ? new Color(0.55f, 0.40f, 0.15f) : CellCol;
        Buida();

        Button first = null;
        if (t == 0) first = BuildDishes();
        else if (t == 1) first = BuildSets();
        else if (t == 2) first = BuildClients();
        else if (t == 3) first = BuildRecipes();
        else if (t == 4) first = BuildMedals();
        else first = BuildStats();
        if (EventSystem.current != null && first != null) EventSystem.current.SetSelectedGameObject(first.gameObject);
    }

    void Buida() { for (int i = content.childCount - 1; i >= 0; i--) Destroy(content.GetChild(i).gameObject); }

    // al mòbil: quant fa d'alt tota la pestanya (files de 'alt' píxels); a l'ordinador, tot cap a la pantalla
    void Files(int files, float alt) { if (llista != null) llista.Alt(files * alt); }

    // ---------- PLATS ----------

    Button BuildDishes()
    {
        Button first = null;
        int cols = llista != null ? 8 : 10;
        Files(Mathf.CeilToInt((dishes.Length + Evo.All.Length) / (float)cols), 144f);
        for (int i = 0; i < dishes.Length; i++)
        {
            Boon b = dishes[i];
            bool seen = Codex.DishSeen(b);
            Sprite icon = BoonManager.DishIcon(b);
            Button cell = Cell(i, cols, Mathf.CeilToInt((dishes.Length + Evo.All.Length) / (float)cols), icon, seen, () =>
                ShowDetail(icon, seen, seen ? b.name : "???", seen ? DishText.Receptari(b) + "\n<color=#FFCC4D>" + TypeName(b.type) + "</color>  ·  " + BoonManager.RarityName(BoonManager.RarityOf(b)) : "Encara no l'has tastat."));
            if (first == null) first = cell;
        }
        // els plats estrella, a continuació (amb el fons daurat)
        int total = dishes.Length + Evo.All.Length;
        for (int k = 0; k < Evo.All.Length; k++)
        {
            Evo.Def d = Evo.All[k];
            bool seen = Codex.EvoSeen(d.id);
            Boon baseDish = DishOfType(d.baseType), partner = DishOfType(d.partner);
            Sprite icon = BoonManager.DishIcon(baseDish);
            string recipe = (baseDish != null ? baseDish.name : "?") + " al màxim + " + (partner != null ? partner.name : "?");
            Button cell = Cell(dishes.Length + k, cols, Mathf.CeilToInt(total / (float)cols), icon, seen, () =>
                ShowDetail(icon, seen, seen ? "ESTRELLA: " + d.name : "ESTRELLA: ???", (seen ? d.desc + "\n\n" : "Un plat estrella secret.\n\n") + "<color=#FFCC4D>" + recipe + "</color>"));
            cell.GetComponent<Image>().color = new Color(0.45f, 0.32f, 0.10f);
        }

        if (dishes.Length > 0)
        {
            Boon b0 = dishes[0];
            bool s0 = Codex.DishSeen(b0);
            ShowDetail(BoonManager.DishIcon(b0), s0, s0 ? b0.name : "???", s0 ? DishText.Receptari(b0) : "Encara no l'has tastat.");
        }
        return first;
    }

    // ---------- CONJUNTS ----------

    Button BuildSets()
    {
        Button first = null;
        SetBonus[] sets = SetBonuses.All;
        int cols = 2;
        float rowH = 1f / Mathf.Max(1, Mathf.CeilToInt(sets.Length / (float)cols));
        Files(Mathf.CeilToInt(sets.Length / (float)cols), 124f);
        for (int i = 0; i < sets.Length; i++)
        {
            SetBonus set = sets[i];
            bool seen = Codex.SetSeen(set.id);
            int col = i % cols, row = i / cols;
            RectTransform r = Rect(content, "Conjunt", new Vector2(col * 0.5f + 0.005f, 1f - (row + 1) * rowH + 0.004f), new Vector2((col + 1) * 0.5f - 0.005f, 1f - row * rowH - 0.004f));
            Image img = r.gameObject.AddComponent<Image>();
            img.color = seen ? new Color(0.30f, 0.20f, 0.12f) : CellCol;
            Button btn = r.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            string hint = "Combina un plat de <b>" + TypeName(set.a) + "</b> i un de <b>" + TypeName(set.b) + "</b>";
            Sprite icon = IconOfType(set.a);
            string against = "";
            foreach (SetId cid in SetBonuses.ConflictsOf(set.id))
                foreach (SetBonus o in sets) if (o.id == cid) against += (against.Length > 0 ? ", " : "") + o.name;
            if (against.Length > 0) hint += "\n<color=#9EC9FF>No conviu amb: " + against + "</color>";
            btn.onClick.AddListener(() => ShowDetail(icon, true, seen ? set.name : "???", seen ? set.effect + "\n\n" + hint : hint + " per descobrir-lo."));
            r.gameObject.AddComponent<CodexHover>().onFocus = () => btn.onClick.Invoke();
            TextMeshProUGUI tx = EndScreenUI.CreateText(r, "Text", seen ? "<color=#FFCC4D><b>" + set.name + "</b></color>  " + set.effect : "<color=#888888>???</color>", 22f, new Vector2(0.5f, 0.5f), Vector2.zero, Color.white);
            RectTransform trt = tx.rectTransform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = new Vector2(12f, 2f); trt.offsetMax = new Vector2(-12f, -2f);
            tx.alignment = TextAlignmentOptions.Left;
            AutoMida(tx, 17f);
            tx.raycastTarget = false;
            if (first == null) first = btn;
        }
        if (sets.Length > 0) ShowDetail(IconOfType(sets[0].a), true, Codex.SetSeen(sets[0].id) ? sets[0].name : "???", "Tria un conjunt per veure què cal combinar.");
        return first;
    }

    // ---------- CLIENTS ----------

    private string tornaA; // en tancar els atacs d'un cap, la seva casella torna a quedar marcada

    Button BuildClients()
    {
        Button first = null, torna = null;
        List<Codex.ClientInfo> clients = Codex.Clients();
        int cols = 7;
        Files(Mathf.CeilToInt(clients.Count / (float)cols), 160f);
        for (int i = 0; i < clients.Count; i++)
        {
            Codex.ClientInfo c = clients[i];
            int kills = Codex.Kills(c.key);
            bool seen = kills > 0;
            Sprite sp = Resources.Load<Sprite>(c.sprite);
            string text = seen
                ? c.desc + (c.boss ? "\n<color=#9EC9FF>" + (Plataforma.Tactil ? "Toca'l" : "Tria'l") + " per veure els seus atacs</color>\n" : "\n") + "\n<color=#FFCC4D>Despatxats: " + kills + "</color>" + (c.boss ? (BossBrain.BestTime(c.key) > 0f ? "\n<color=#FFCC4D>Millor temps: " + BossRush.Clock(BossBrain.BestTime(c.key)) + "</color>" : "") : "\nSurt a partir de l'onada " + c.firstWave)
                : (c.boss ? "Un cap que encara no has vençut." : "Encara no n'has despatxat cap.") + "\nSurt a partir de l'onada " + c.firstWave + ".";
            Button cell = Cell(i, cols, Mathf.CeilToInt(clients.Count / (float)cols), sp, seen, () => ShowDetail(sp, seen, seen ? c.name : "???", text));
            if (c.boss) cell.GetComponent<Image>().color = new Color(0.32f, 0.14f, 0.14f);
            if (c.boss && seen) cell.onClick.AddListener(() => ObreAtacs(c));
            if (c.key == tornaA) torna = cell;
            if (first == null) first = cell;
        }
        if (clients.Count > 0)
        {
            Codex.ClientInfo c0 = clients[0];
            bool s0 = Codex.Kills(c0.key) > 0;
            ShowDetail(Resources.Load<Sprite>(c0.sprite), s0, s0 ? c0.name : "???", s0 ? c0.desc : "Encara no n'has despatxat cap.");
        }
        tornaA = null;
        if (torna != null) torna.GetComponent<CodexHover>().onFocus.Invoke();
        return torna != null ? torna : first;
    }

    // els atacs d'un cap, al lloc de la graella (a la dreta hi segueix la seva fitxa)
    void ObreAtacs(Codex.ClientInfo c)
    {
        AudioManager.Play("ui_click");
        capObert = c.key;
        Buida();
        List<AtacsCaps.Atac> atacs = AtacsCaps.De(c.key);
        int files = atacs.Count + 1;
        Files(files, 118f);
        Button enrere = Fila(0, files, "<color=#FFCC4D><b>Tornar als clients</b></color>", new Color(0.20f, 0.45f, 0.25f), TancaAtacs);
        for (int i = 0; i < atacs.Count; i++)
        {
            AtacsCaps.Atac a = atacs[i];
            string quan = a.quan == AtacsCaps.Quan.MitjaVida ? "a mitja vida" : a.quan == AtacsCaps.Quan.PocaVida ? "quan li queda poca vida" : "";
            if (quan.Length > 0) quan = "  <size=85%><color=#FF9A40>(" + quan + ")</color></size>";
            Fila(i + 1, files, "<color=#FFCC4D><b>" + a.nom + "</b></color>" + quan + "\n" + a.desc, new Color(0.32f, 0.14f, 0.14f), null);
        }
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(enrere.gameObject);
    }

    void TancaAtacs()
    {
        AudioManager.Play("ui_back");
        tornaA = capObert;
        ShowTab(2);
    }

    // una fila de tot l'ample amb text (i, si té acció, botó)
    Button Fila(int fila, int files, string text, Color color, UnityEngine.Events.UnityAction accio)
    {
        float h = 1f / files;
        RectTransform r = Rect(content, "Fila", new Vector2(0.005f, 1f - (fila + 1) * h + 0.004f), new Vector2(0.995f, 1f - fila * h - 0.004f));
        Image img = r.gameObject.AddComponent<Image>();
        img.color = color;
        TextMeshProUGUI tx = EndScreenUI.CreateText(r, "Text", text, 24f, new Vector2(0.5f, 0.5f), Vector2.zero, Color.white);
        RectTransform t = tx.rectTransform;
        t.anchorMin = Vector2.zero; t.anchorMax = Vector2.one;
        t.offsetMin = new Vector2(16f, 2f); t.offsetMax = new Vector2(-16f, -2f);
        tx.alignment = TextAlignmentOptions.Left;
        tx.textWrappingMode = TextWrappingModes.Normal;
        AutoMida(tx, 16f);
        tx.raycastTarget = false;
        Button b = r.gameObject.AddComponent<Button>(); // totes: amb el comandament, la llista del mòbil segueix la triada
        b.targetGraphic = img;
        if (accio != null) b.onClick.AddListener(accio);
        return b;
    }

    // ---------- RECEPTES PERDUDES ----------

    static readonly string[] Rooms = { "la Sala", "la Barra", "la Cuina", "la Terrassa", "la Teulada", "el Celler", "la Cambra frigorífica", "el Plató" };

    Button BuildRecipes()
    {
        Button first = null;
        Sprite sp = Resources.Load<Sprite>("DishFx/Recepta");
        int n = LostRecipes.All.Length;
        Files(2, 300f);
        for (int i = 0; i < n; i++)
        {
            LostRecipes.Recipe r = LostRecipes.All[i];
            bool seen = LostRecipes.Found(i);
            string room = Rooms[i % Rooms.Length];
            Button cell = Cell(i, 4, 2, sp, seen, () => ShowDetail(sp, seen, seen ? r.name : "???",
                seen ? r.lore + "\n\n<color=#FFCC4D>Trobada a " + room + "</color>"
                     : "Una recepta perduda. Busca-la a " + room + ": apareix uns segons en alguna onada."));
            if (first == null) first = cell;
        }
        ShowDetail(sp, true, "RECEPTES PERDUDES", "Has trobat " + LostRecipes.FoundCount() + " de " + n + ".\n\nSi en una partida d'El Servei en trobes almenys "
            + LostRecipes.GhostNeeds + ", després de l'onada 40 passa alguna cosa...");
        return first;
    }

    // ---------- MEDALLES ----------

    Button BuildMedals()
    {
        Button first = null;
        Sprite sp = Resources.Load<Sprite>("Decor/Medalla");
        Achievements.Medal[] all = Achievements.All;
        int cols = 7;
        int rows = Mathf.CeilToInt(all.Length / (float)cols);
        Files(rows, 160f);
        for (int i = 0; i < all.Length; i++)
        {
            Achievements.Medal m = all[i];
            bool has = Achievements.Has(m.id);
            string name = has || !m.secret ? m.name : "???";
            string text = (has || !m.secret ? m.desc : "Una medalla secreta.") + "\n\n<color=#FFCC4D>+" + m.reward + " propines</color>" + (has ? "  ·  <color=#8FE39B>ACONSEGUIDA</color>" : "");
            Button cell = Cell(i, cols, rows, sp, has, () => ShowDetail(sp, has, name, text));
            if (first == null) first = cell;
        }
        ShowDetail(sp, true, "MEDALLES", "Tens " + Achievements.Count() + " de " + all.Length + " medalles.\n\nCada medalla dona propines per al Rebost.");
        return first;
    }

    // ---------- XIFRES (estadístiques) ----------

    Button BuildStats()
    {
        Files(1, 620f);
        TextMeshProUGUI t = EndScreenUI.CreateText(content, "Xifres", Stats.Text(), 32f, new Vector2(0.5f, 0.5f), new Vector2(1000f, 600f), Color.white);
        t.alignment = TextAlignmentOptions.TopLeft;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.lineSpacing = 12f;
        t.raycastTarget = false;
        string bests = "";
        foreach (Codex.ClientInfo c in Codex.Clients())
            if (c.boss && BossBrain.BestTime(c.key) > 0f) bests += c.name + ": " + BossRush.Clock(BossBrain.BestTime(c.key)) + "\n";
        ShowDetail(null, true, "MILLORS TEMPS", bests.Length > 0 ? bests : "Encara no has vençut cap cap.");
        return tabs[Tabs - 1];
    }

    // ---------- PECES ----------

    Button Cell(int i, int cols, int rows, Sprite icon, bool seen, UnityEngine.Events.UnityAction onShow)
    {
        int col = i % cols, row = i / cols;
        float w = 1f / cols;
        float h = 1f / Mathf.Max(rows, 1);
        RectTransform r = Rect(content, "Casella", new Vector2(col * w + 0.004f, 1f - (row + 1) * h + 0.006f), new Vector2((col + 1) * w - 0.004f, 1f - row * h - 0.006f));
        Image bg = r.gameObject.AddComponent<Image>();
        bg.color = CellCol;
        Button btn = r.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        ColorBlock cb = btn.colors;
        cb.highlightedColor = new Color(1.4f, 1.3f, 1.1f);
        cb.selectedColor = cb.highlightedColor;
        btn.colors = cb;
        btn.onClick.AddListener(onShow);
        r.gameObject.AddComponent<CodexHover>().onFocus = onShow;

        Image ic = Rect(r, "Icona", new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.92f)).gameObject.AddComponent<Image>();
        ic.sprite = icon;
        ic.preserveAspect = true;
        ic.raycastTarget = false;
        ic.color = seen ? Color.white : new Color(0f, 0f, 0f, 0.85f); // silueta
        ic.enabled = icon != null;
        return btn;
    }

    void ShowDetail(Sprite icon, bool seen, string name, string text)
    {
        detailIcon.sprite = icon;
        detailIcon.enabled = icon != null;
        detailIcon.color = seen ? Color.white : new Color(0f, 0f, 0f, 0.85f);
        detailName.text = name;
        detailText.text = text;
    }

    Boon DishOfType(BoonType t)
    {
        foreach (Boon b in dishes) if (b.type == t) return b;
        return null;
    }

    Sprite IconOfType(BoonType t)
    {
        foreach (Boon b in dishes) if (b.type == t) return BoonManager.DishIcon(b);
        return null;
    }

    static string TypeName(BoonType t)
    {
        switch (t)
        {
            case BoonType.Damage: return "dany";
            case BoonType.FireRate: return "velocitat de tret";
            case BoonType.MoveSpeed: return "velocitat";
            case BoonType.MaxLives: return "cors";
            case BoonType.Heal: return "curar";
            case BoonType.Invulnerability: return "invulnerabilitat";
            case BoonType.DashCooldown: return "dash";
            case BoonType.Score: return "punts";
            case BoonType.ScoreBoost: return "foc";
            case BoonType.SlowEnemies: return "clients lents";
            case BoonType.MultiShot: return "ventall";
            case BoonType.Pierce: return "travessar";
            case BoonType.Explosive: return "explosions";
            case BoonType.SlowOnHit: return "gel";
            case BoonType.DashDamage: return "dash que crema";
            case BoonType.HealOnKills: return "curar despatxant";
            case BoonType.MoreChoices: return "més cartes";
            case BoonType.ProjectileSpeed: return "trets ràpids";
            case BoonType.Crit: return "crítics";
            case BoonType.FlawlessHeal: return "servei perfecte";
            case BoonType.Ricochet: return "rebots";
            case BoonType.Orbit: return "olives";
            case BoonType.HitWave: return "ona";
            case BoonType.DashRing: return "panellets";
            case BoonType.KillBurst: return "esclats";
            case BoonType.CritDamage: return "crítics forts";
            case BoonType.Regen: return "regeneració";
            case BoonType.Dodge: return "esquivar";
            case BoonType.Area: return "àrea";
            case BoonType.ProjectileSize: return "projectils grans";
            case BoonType.Knockback: return "empenta";
            case BoonType.Rerolls: return "canvis de cartes";
            case BoonType.Magnet: return "imant";
            case BoonType.BackKnives: return "ganivets";
            case BoonType.Soup: return "tolls";
            case BoonType.PieRain: return "pluja de pastissos";
            case BoonType.Cava: return "bombolles";
            case BoonType.Flame: return "flames";
            case BoonType.Bombs: return "bombes";
            case BoonType.Whip: return "fuet";
            case BoonType.Tortilla: return "truites";
        }
        return t.ToString();
    }

    static RectTransform Rect(Transform parent, string name, Vector2 aMin, Vector2 aMax)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = aMin; rt.anchorMax = aMax;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    void Update()
    {
        bool back = (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                 || (GamepadInput.ActivePad != null && GamepadInput.ActivePad.buttonEast.wasPressedThisFrame);
        if (back && capObert != null) { TancaAtacs(); return; }
        if (back) { Close(); return; }
        // canviar de pestanya: Q / E o els botons superiors del comandament
        bool prev = (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame) || (GamepadInput.ActivePad != null && GamepadInput.ActivePad.leftShoulder.wasPressedThisFrame);
        bool next = (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) || (GamepadInput.ActivePad != null && GamepadInput.ActivePad.rightShoulder.wasPressedThisFrame);
        if (prev) { AudioManager.Play("ui_click"); ShowTab((tab + Tabs - 1) % Tabs); }
        if (next) { AudioManager.Play("ui_click"); ShowTab((tab + 1) % Tabs); }
    }

    void Close()
    {
        AudioManager.Play("ui_back");
        IsOpen = false;
        UnlockScene(); // abans de tornar a triar el botó de sota, que si no no es pot seleccionar
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(lastSelected);
        Destroy(gameObject);
    }

    void UnlockScene()
    {
        EndScreenUI.UnlockSceneCanvas(sceneGroup, sceneWasInteractable);
        sceneGroup = null;
    }

    void OnDestroy() { IsOpen = false; UnlockScene(); }
}

// quan una casella es marca (ratolí o comandament), en mostra el detall
// (amb el dit, no: només quan es toca; si no, arrossegar la llista aniria canviant el detall)
public class CodexHover : MonoBehaviour, IPointerEnterHandler, ISelectHandler
{
    public UnityEngine.Events.UnityAction onFocus;
    public void OnPointerEnter(PointerEventData e) { Focus(); }
    public void OnSelect(BaseEventData e) { Focus(); }
    void Focus() { if (GamepadInput.Mode != GamepadInput.ControlMode.Tactil) onFocus?.Invoke(); }
}
