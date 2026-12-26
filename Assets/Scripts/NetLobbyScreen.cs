using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

// =====================================================================
//  JUGAR EN LÍNIA: la llista de sales i la sala d'espera (al menú principal)
// =====================================================================
// Un jugador per ordinador, fins a 4. Primer surten les sales de la xarxa local (RoomDiscovery):
// se n'escull una o se'n crea una de nova amb un nom. A la sala, cada jugador tria el seu xef
// i l'amfitrió prem COMENÇAR: tothom passa a l'escena del joc (i aquesta pantalla desapareix sola amb el menú).
// Si la sala no surt (una VPN que no passa la difusió...), "Per IP..." permet escriure l'adreça de l'amfitrió.
// Per internet (NetRelay): la sala té un codi curt, i s'hi entra amb "Entrar amb codi". Al navegador només hi ha això.
// Només parla amb la xarxa a través de NetGame i RoomDiscovery.
public class NetLobbyScreen : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    static readonly Color Panel = new Color(0.08f, 0.07f, 0.10f, 0.97f);
    static readonly Color OnlineCol = new Color(0.18f, 0.36f, 0.58f);
    static readonly Color RowCol = new Color(0.22f, 0.20f, 0.28f);
    static readonly Color BackCol = new Color(0.30f, 0.30f, 0.35f);
    static readonly Color ErrorCol = new Color(1f, 0.55f, 0.5f);
    static readonly Color Soft = new Color(1f, 0.9f, 0.75f);
    const int MaxRows = 5;

    enum State { None, Offline, Hosting, Connecting, Connected }
    enum OfflinePage { Browser, Create, ByIp, ByCode }

    private MainMenu menu;
    private float born;
    private State shown = State.None;
    private OfflinePage offlinePage = OfflinePage.Browser;
    private GameObject pendingSelect;     // el botó que es marcarà quan ja no hi hagi perill de clic doble
    private bool dirty;
    private bool fieldWasFocused;
    private float fieldUntil;
    private float statusUntil;
    private float startLockUntil;
    private float nextListRefresh;
    private float nextIp;
    private string connectingTo = "";

    const float StatusY = 0.87f; // al mòbil, on surten els avisos
    private TextMeshProUGUI statusText, titleText;
    // pàgines
    private RectTransform browserPage, createPage, ipPage, codePage, connectingPage, lobbyPage;
    // llista de sales
    private readonly Button[] rowBtns = new Button[MaxRows];
    private readonly TextMeshProUGUI[] rowLabels = new TextMeshProUGUI[MaxRows];
    private readonly CanvasGroup[] rowGroups = new CanvasGroup[MaxRows];
    private readonly RoomDiscovery.Room[] rowRooms = new RoomDiscovery.Room[MaxRows];
    private TextMeshProUGUI emptyText;
    private Button createBtn, byCodeBtn, byIpBtn, backBtn;
    // crear sala
    private TMP_InputField nameField;
    private Button createOkBtn, createLanBtn, createCancelBtn;
    // per IP
    private TMP_InputField ipField;
    private Button joinBtn, ipCancelBtn;
    // amb codi
    private TMP_InputField codeField;
    private Button codeOkBtn, codeCancelBtn;
    // connectant
    private TextMeshProUGUI connectingText;
    private Button cancelConnectBtn;
    // a la sala
    private TextMeshProUGUI roomTitle, waitText, hostIpText, avisAmfitrio;
    private readonly TextMeshProUGUI[] slotTexts = new TextMeshProUGUI[PlayerRef.MaxPlayers];
    private Button chefBtn, startBtn, leaveBtn;
    private TextMeshProUGUI leaveLabel;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init() { IsOpen = false; }

    public static void Open(MainMenu menu)
    {
        if (IsOpen) return;
        NetLobbyScreen s = new GameObject("JugarEnLinia").AddComponent<NetLobbyScreen>();
        s.menu = menu;
        s.Build();
    }

    void OnEnable() { NetGame.OnLobbyChanged += MarkDirty; }
    void OnDisable() { NetGame.OnLobbyChanged -= MarkDirty; }
    void MarkDirty() { dirty = true; }

    void Build()
    {
        IsOpen = true;
        born = Time.unscaledTime;
        // que l'Enter que ha obert la pantalla no premi cap botó d'aquí
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

        GameObject canvasGo = new GameObject("CanvasEnLinia", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 595; // per sobre de la tria de mode, per sota de la tria de xef
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        GameObject bg = new GameObject("Fons", typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(canvasGo.transform, false);
        RectTransform root = bg.GetComponent<RectTransform>();
        root.anchorMin = Vector2.zero; root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;
        bg.GetComponent<Image>().color = Panel;
        root = ZonaSegura.Dins(root);
        bool tactil = Plataforma.Tactil; // al mòbil: botons de 110 píxels o més, i els camps de text a dalt (a sota hi surt el teclat)

        TextMeshProUGUI title = titleText = Label(root, "JUGAR EN LÍNIA", tactil ? 64f : 80f, new Vector2(0.5f, tactil ? 0.95f : 0.9f), new Vector2(1600f, tactil ? 80f : 110f), UIStyle.Gold, true);
        UIStyle.Outline(title, 0.25f);
        statusText = Label(root, "", 30f, new Vector2(0.5f, tactil ? StatusY : 0.815f), new Vector2(1500f, tactil ? 50f : 56f), ErrorCol, true);

        // ---------- LES SALES DE LA XARXA ----------
        browserPage = Page(root, "Sales");
        bool web = Plataforma.Web; // al navegador no es poden buscar sales a la xarxa local ni entrar-hi per IP
        if (!web) Label(browserPage, "Sales a la teva xarxa (un jugador per " + (tactil ? "dispositiu" : "ordinador") + ", fins a 4):", 30f, new Vector2(0.5f, tactil ? 0.815f : 0.74f), new Vector2(1500f, tactil ? 40f : 50f), Soft, false);
        for (int i = 0; i < MaxRows; i++)
        {
            int captured = i;
            Button b = EndScreenUI.CreateButton(browserPage, "Sala", new Vector2(0.5f, tactil ? 0.735f - i * 0.113f : 0.655f - i * 0.08f), new Vector2(1000f, tactil ? 110f : 70f), RowCol, () => JoinRow(captured));
            rowBtns[i] = b;
            rowLabels[i] = b.GetComponentInChildren<TextMeshProUGUI>();
            rowLabels[i].richText = true;
            rowLabels[i].textWrappingMode = TextWrappingModes.NoWrap;
            rowGroups[i] = b.gameObject.AddComponent<CanvasGroup>();
            b.gameObject.SetActive(false);
        }
        emptyText = Label(browserPage, "", 30f, new Vector2(0.5f, 0.5f), new Vector2(1400f, 160f), new Color(1f, 1f, 1f, 0.7f), false);
        createBtn = EndScreenUI.CreateButton(browserPage, "CREAR SALA", new Vector2(web ? 0.28f : 0.18f, tactil ? 0.07f : 0.2f), new Vector2(380f, tactil ? 116f : 86f), UIStyle.Green, ShowCreate);
        byCodeBtn = EndScreenUI.CreateButton(browserPage, "Entrar amb codi", new Vector2(web ? 0.52f : 0.42f, tactil ? 0.07f : 0.2f), new Vector2(400f, tactil ? 116f : 86f), OnlineCol, ShowByCode);
        byIpBtn = EndScreenUI.CreateButton(browserPage, "Per IP...", new Vector2(0.63f, tactil ? 0.07f : 0.2f), new Vector2(280f, tactil ? 116f : 72f), OnlineCol, ShowByIp);
        byIpBtn.gameObject.SetActive(!web);
        backBtn = EndScreenUI.CreateButton(browserPage, "Tornar", new Vector2(web ? 0.74f : 0.81f, tactil ? 0.07f : 0.2f), new Vector2(260f, tactil ? 116f : 72f), BackCol, () => Close(true));
        if (!web) Label(browserPage, "Per internet: crea una sala i digues el codi als altres. A la llista, " + (Plataforma.Mobil ? "només les del mateix Wi-Fi." : "només les de la mateixa xarxa.") + " Si no surt cap sala, el tallafocs ha de deixar passar\n"
              + "els ports UDP " + NetGame.Port + " i " + NetGame.DiscoveryPort + "; també us podeu unir amb la IP de l'amfitrió.",
              24f, new Vector2(0.5f, tactil ? 0.177f : 0.085f), new Vector2(1700f, tactil ? 70f : 80f), new Color(1f, 0.95f, 0.88f, 0.65f), false);
        LinkRows(0);

        // ---------- CREAR SALA ----------
        createPage = Page(root, "CrearSala");
        Label(createPage, "Posa un nom a la sala (el veuran els altres):", 34f, new Vector2(0.5f, tactil ? 0.93f : 0.62f), new Vector2(1400f, 60f), Soft, false);
        nameField = BuildField(createPage, new Vector2(0.5f, tactil ? 0.81f : 0.51f), new Vector2(tactil ? 1000f : 720f, tactil ? 112f : 86f), "Nom de la sala", RoomDiscovery.MaxNameLength, CreateRoom);
        createOkBtn = EndScreenUI.CreateButton(createPage, web ? "CREAR" : "PER INTERNET", new Vector2(web ? 0.41f : 0.27f, tactil ? 0.57f : 0.36f), new Vector2(web ? 320f : 400f, tactil ? 116f : 86f), UIStyle.Green, CreateRoom);
        createLanBtn = EndScreenUI.CreateButton(createPage, "MATEIXA XARXA", new Vector2(0.51f, tactil ? 0.57f : 0.36f), new Vector2(420f, tactil ? 116f : 86f), OnlineCol, CreateLanRoom);
        createLanBtn.gameObject.SetActive(!web);
        createCancelBtn = EndScreenUI.CreateButton(createPage, "Cancel·lar", new Vector2(web ? 0.59f : 0.73f, tactil ? 0.57f : 0.36f), new Vector2(300f, tactil ? 116f : 72f), BackCol, ShowBrowser);
        Label(createPage, web ? "Un cop creada, digues el codi de la sala als altres." : "Per internet s'hi entra amb un codi, des de qualsevol lloc. A la mateixa xarxa, la sala surt a la llista dels altres.",
            26f, new Vector2(0.5f, tactil ? 0.46f : 0.27f), new Vector2(1700f, 50f), new Color(1f, 0.95f, 0.88f, 0.65f), false);
        Link(createOkBtn, null, web ? createCancelBtn : createLanBtn, null, null);
        Link(createLanBtn, createOkBtn, createCancelBtn, null, null);
        Link(createCancelBtn, web ? createOkBtn : createLanBtn, null, null, null);

        // ---------- PER IP ----------
        ipPage = Page(root, "PerIP");
        Label(ipPage, "Escriu la IP de l'amfitrió (la veu a la seva sala):", 34f, new Vector2(0.5f, tactil ? 0.93f : 0.62f), new Vector2(1400f, 60f), Soft, false);
        ipField = BuildField(ipPage, new Vector2(0.5f, tactil ? 0.81f : 0.51f), new Vector2(tactil ? 1000f : 720f, tactil ? 112f : 86f), "IP de l'amfitrió (p. ex. 192.168.1.20)", 64, Join);
        // al mòbil, un teclat amb el punt a mà. A l'Android el numèric només deixa escriure un punt: el de les adreces web
        if (tactil) ipField.keyboardType = Application.platform == RuntimePlatform.IPhonePlayer
            ? TouchScreenKeyboardType.NumbersAndPunctuation : TouchScreenKeyboardType.URL;
        joinBtn = EndScreenUI.CreateButton(ipPage, "UNIR-SE", new Vector2(0.41f, tactil ? 0.57f : 0.36f), new Vector2(320f, tactil ? 116f : 86f), OnlineCol, Join);
        ipCancelBtn = EndScreenUI.CreateButton(ipPage, "Cancel·lar", new Vector2(0.59f, tactil ? 0.57f : 0.36f), new Vector2(300f, tactil ? 116f : 72f), BackCol, ShowBrowser);
        Link(joinBtn, null, ipCancelBtn, null, null);
        Link(ipCancelBtn, joinBtn, null, null, null);

        // ---------- AMB CODI ----------
        codePage = Page(root, "AmbCodi");
        Label(codePage, "Escriu el codi de la sala (el veu qui l'ha creada):", 34f, new Vector2(0.5f, tactil ? 0.93f : 0.62f), new Vector2(1400f, 60f), Soft, false);
        codeField = BuildField(codePage, new Vector2(0.5f, tactil ? 0.81f : 0.51f), new Vector2(tactil ? 1000f : 720f, tactil ? 112f : 86f), "Codi (" + NetRelay.MidaCodi + " lletres i números)", 12, JoinCode);
        codeOkBtn = EndScreenUI.CreateButton(codePage, "UNIR-SE", new Vector2(0.41f, tactil ? 0.57f : 0.36f), new Vector2(320f, tactil ? 116f : 86f), OnlineCol, JoinCode);
        codeCancelBtn = EndScreenUI.CreateButton(codePage, "Cancel·lar", new Vector2(0.59f, tactil ? 0.57f : 0.36f), new Vector2(300f, tactil ? 116f : 72f), BackCol, ShowBrowser);
        Link(codeOkBtn, null, codeCancelBtn, null, null);
        Link(codeCancelBtn, codeOkBtn, null, null, null);

        // ---------- CONNECTANT ----------
        connectingPage = Page(root, "Connectant");
        connectingText = Label(connectingPage, "", 40f, new Vector2(0.5f, 0.5f), new Vector2(1500f, 120f), Color.white, true);
        cancelConnectBtn = EndScreenUI.CreateButton(connectingPage, "Cancel·lar", new Vector2(0.5f, 0.2f), new Vector2(300f, tactil ? 116f : 72f), BackCol, Leave);
        Link(cancelConnectBtn, null, null, null, null);

        // ---------- A LA SALA ----------
        lobbyPage = Page(root, "Sala");
        roomTitle = Label(lobbyPage, "", 50f, new Vector2(0.5f, tactil ? 0.78f : 0.74f), new Vector2(1500f, 70f), UIStyle.Gold, true);
        UIStyle.Outline(roomTitle, 0.2f);
        for (int i = 0; i < slotTexts.Length; i++)
        {
            Vector2 at = new Vector2(0.5f, tactil ? 0.67f - i * 0.095f : 0.645f - i * 0.07f);
            UIStyle.Panel(lobbyPage, "FonsJugador", at, at, new Vector2(-480f, -32f), new Vector2(480f, 32f));
            slotTexts[i] = Label(lobbyPage, "", 34f, at, new Vector2(920f, 60f), Color.white, false);
            slotTexts[i].richText = true;
        }
        chefBtn = EndScreenUI.CreateButton(lobbyPage, "Canviar de xef", new Vector2(0.5f, tactil ? 0.07f : 0.325f), new Vector2(380f, tactil ? 116f : 72f), OnlineCol, PickChef);
        startBtn = EndScreenUI.CreateButton(lobbyPage, "COMENÇAR", tactil ? new Vector2(0.8f, 0.07f) : new Vector2(0.5f, 0.225f), new Vector2(420f, tactil ? 116f : 86f), UIStyle.Green, StartGame);
        waitText = Label(lobbyPage, "", 32f, tactil ? new Vector2(0.8f, 0.07f) : new Vector2(0.5f, 0.225f), tactil ? new Vector2(600f, 110f) : new Vector2(1400f, 60f), new Color(0.6f, 1f, 0.65f), true);
        hostIpText = Label(lobbyPage, "", 24f, new Vector2(0.5f, tactil ? 0.22f : 0.15f), new Vector2(1600f, 40f), new Color(1f, 0.95f, 0.88f, 0.7f), false);
        if (tactil) avisAmfitrio = Label(lobbyPage, "Ets l'amfitrió: durant la partida, si surts del joc o bloqueges el mòbil, s'acaba per a tothom.",
            28f, new Vector2(0.5f, 0.29f), new Vector2(1600f, 42f), Soft, false);
        leaveBtn = EndScreenUI.CreateButton(lobbyPage, "Sortir", tactil ? new Vector2(0.2f, 0.07f) : new Vector2(0.5f, 0.075f), new Vector2(300f, tactil ? 116f : 72f), BackCol, Leave);
        leaveLabel = leaveBtn.GetComponentInChildren<TextMeshProUGUI>();

        Refresh();
    }

    // ---------- ACCIONS ----------

    void ShowBrowser() { SetOfflinePage(OfflinePage.Browser); }

    void ShowCreate()
    {
        string n = NetGame.LastRoomName;
        if (string.IsNullOrEmpty(n)) n = "Sala de cuina " + UnityEngine.Random.Range(10, 100);
        nameField.text = RoomDiscovery.CleanName(n);
        SetOfflinePage(OfflinePage.Create);
    }

    void ShowByIp()
    {
        if (string.IsNullOrEmpty(ipField.text)) ipField.text = Plataforma.Mobil && NetGame.LastAddress == "localhost" ? "" : NetGame.LastAddress;
        SetOfflinePage(OfflinePage.ByIp);
    }

    void ShowByCode() { SetOfflinePage(OfflinePage.ByCode); }

    void SetOfflinePage(OfflinePage p)
    {
        offlinePage = p;
        ClearStatus();
        shown = State.None; // es torna a muntar la pàgina
        Refresh();
    }

    void CreateRoom() { CreateRoom(true); }
    void CreateLanRoom() { CreateRoom(false); }

    void CreateRoom(bool internet)
    {
        if (NetGame.Active) return;
        string n = RoomDiscovery.CleanName(nameField != null ? nameField.text : "");
        if (n.Length == 0)
        {
            Status("Posa un nom a la sala");
            return;
        }
        ClearStatus();
        RoomDiscovery.StopBrowsing();
        NetGame.Host(n, internet);
        Refresh();
    }

    void JoinRow(int i)
    {
        if (NetGame.Active || i < 0 || i >= MaxRows || rowRooms[i] == null) return;
        RoomDiscovery.Room r = rowRooms[i];
        if (r.AltraVersio) { Status(NetVersio.Avis(r.versio)); return; }
        if (r.inGame) { Status("Aquesta partida ja ha començat"); return; }
        if (r.Full) { Status("Aquesta sala és plena"); return; }
        connectingTo = r.name;
        ClearStatus();
        RoomDiscovery.StopBrowsing();
        NetGame.JoinRoom(r.address, r.name);
        Refresh();
    }

    void Join()
    {
        if (NetGame.Active) return;
        string ip = ipField != null && ipField.text != null ? ipField.text.Trim() : "";
        if (ip.Length == 0 && Plataforma.Mobil) { Status("Escriu la IP de l'amfitrió"); return; }
        if (ip.Length == 0) ip = "localhost";
        connectingTo = ip;
        ClearStatus();
        RoomDiscovery.StopBrowsing();
        NetGame.Join(ip);
        Refresh();
    }

    void JoinCode()
    {
        if (NetGame.Active) return;
        string codi = NetRelay.NetejaCodi(codeField != null ? codeField.text : "");
        if (codi.Length < NetRelay.MidaCodi) { Status("El codi té " + NetRelay.MidaCodi + " lletres i números (sense I, O, 0 ni 1)"); return; }
        connectingTo = "la sala " + codi;
        ClearStatus();
        RoomDiscovery.StopBrowsing();
        NetGame.JoinCode(codi);
        Refresh();
    }

    void PickChef()
    {
        if (ChefSelectScreen.IsOpen) return;
        GameObject back = chefBtn.gameObject;
        ChefSelectScreen.Open(() =>
        {
            NetGame.SendChef();
            if (this != null) { pendingSelect = back; dirty = true; }
        }, () =>
        {
            if (this != null) pendingSelect = back;
        }, "Triar");
    }

    void StartGame()
    {
        if (Time.unscaledTime < startLockUntil) return;
        startLockUntil = Time.unscaledTime + 2f; // que un doble clic no la comenci dos cops
        NetGame.StartGame();
    }

    void Leave()
    {
        AudioManager.Play("ui_back");
        NetGame.Leave();
        offlinePage = OfflinePage.Browser;
        Refresh();
    }

    // ---------- ESTAT ----------

    static State Current()
    {
        if (NetGame.IsHost) return State.Hosting;
        if (NetGame.IsClientOnly) return NetGame.Connected && NetGame.MySlot >= 0 ? State.Connected : State.Connecting;
        return State.Offline;
    }

    void Refresh()
    {
        dirty = false;
        State s = Current();
        if (s != shown)
        {
            shown = s;
            bool offline = s == State.Offline;
            browserPage.gameObject.SetActive(offline && offlinePage == OfflinePage.Browser);
            createPage.gameObject.SetActive(offline && offlinePage == OfflinePage.Create);
            ipPage.gameObject.SetActive(offline && offlinePage == OfflinePage.ByIp);
            codePage.gameObject.SetActive(offline && offlinePage == OfflinePage.ByCode);
            connectingPage.gameObject.SetActive(s == State.Connecting);
            lobbyPage.gameObject.SetActive(s == State.Hosting || s == State.Connected);

            // al mòbil, quan s'escriu, el camp va on hi hauria el títol (el teclat tapa la meitat de sota)
            if (Plataforma.Tactil)
            {
                bool camp = offline && offlinePage != OfflinePage.Browser;
                titleText.gameObject.SetActive(!camp);
                statusText.rectTransform.anchorMin = statusText.rectTransform.anchorMax = new Vector2(0.5f, camp ? 0.71f : StatusY);
            }

            // només es busquen sales mentre es mira la llista
            if (offline && offlinePage == OfflinePage.Browser)
            {
                if (!RoomDiscovery.Browsing) RoomDiscovery.Browse();
                nextListRefresh = 0f;
            }
            else RoomDiscovery.StopBrowsing();

            switch (s)
            {
                case State.Offline:
                    if (offlinePage == OfflinePage.Browser) pendingSelect = createBtn.gameObject;
                    else if (offlinePage == OfflinePage.Create) pendingSelect = createOkBtn.gameObject;
                    else if (offlinePage == OfflinePage.ByCode) pendingSelect = codeOkBtn.gameObject;
                    else pendingSelect = joinBtn.gameObject;
                    break;
                case State.Hosting:
                case State.Connected:
                    bool host = s == State.Hosting;
                    startBtn.gameObject.SetActive(host);
                    waitText.gameObject.SetActive(!host);
                    hostIpText.text = NetRelay.EnUs ? CodeLine() : host ? HostIpLine() : "";
                    if (avisAmfitrio != null) avisAmfitrio.gameObject.SetActive(host);
                    leaveLabel.text = host ? "Tancar la sala" : "Sortir";
                    startLockUntil = 0f;
                    if (Plataforma.Tactil) // els botons en una fila
                    {
                        Link(leaveBtn, null, chefBtn, null, null);
                        Link(chefBtn, leaveBtn, host ? startBtn : null, null, null);
                        Link(startBtn, chefBtn, null, null, null);
                        pendingSelect = host ? startBtn.gameObject : chefBtn.gameObject;
                    }
                    else if (host)
                    {
                        Link(chefBtn, null, null, null, startBtn);
                        Link(startBtn, null, null, chefBtn, leaveBtn);
                        Link(leaveBtn, null, null, startBtn, null);
                        pendingSelect = startBtn.gameObject;
                    }
                    else
                    {
                        Link(chefBtn, null, null, null, leaveBtn);
                        Link(leaveBtn, null, null, chefBtn, null);
                        pendingSelect = chefBtn.gameObject;
                    }
                    ClearStatus();
                    break;
                case State.Connecting:
                    pendingSelect = cancelConnectBtn.gameObject;
                    break;
            }
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        if (s == State.Connecting)
            SetText(connectingText, "Entrant a " + (string.IsNullOrEmpty(connectingTo) ? "la sala" : connectingTo) + "...");
        else if (s == State.Hosting || s == State.Connected)
            RefreshLobby(s == State.Hosting);
    }

    void RefreshLobby(bool host)
    {
        string room = string.IsNullOrEmpty(NetGame.RoomName) ? "Sala" : NetGame.RoomName;
        SetText(roomTitle, room);
        if (NetRelay.EnUs) SetText(hostIpText, CodeLine());
        int me = NetGame.MySlot;
        for (int i = 0; i < slotTexts.Length; i++)
        {
            int chef = NetGame.ChefOfSlot(i);
            string who = PlayerControls.LabelFor(i) + (i == 0 ? " · Amfitrió" : "");
            string line;
            if (chef < 0) line = "<color=#FFFFFF66>" + who + " · lloc lliure</color>";
            else
            {
                string chefName = chef < ChefRoster.All.Length ? ChefRoster.All[chef].name : "?";
                line = "<color=#" + ColorUtility.ToHtmlStringRGB(PlayerControls.LabelColorFor(i)) + "><b>" + who + "</b></color>   ·   " + chefName
                     + (i == me ? "   <color=#FFCC4D>(tu)</color>" : "");
            }
            SetText(slotTexts[i], line);
        }
        if (!host)
            SetText(waitText, "Esperant que l'amfitrió comenci...  (" + Mathf.Max(1, NetGame.PlayerCount) + "/" + PlayerRef.MaxPlayers + ")");
    }

    // la llista de sales (cada mig segon; les sales responen cada segon)
    void RefreshRooms()
    {
        List<RoomDiscovery.Room> rooms = RoomDiscovery.Rooms;
        // primer les que s'hi pot entrar, després per nom
        rooms.Sort((a, b) => a.Joinable != b.Joinable ? (a.Joinable ? -1 : 1) : string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
        int n = Mathf.Min(rooms.Count, MaxRows);
        GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        bool changedCount = false;
        for (int i = 0; i < MaxRows; i++)
        {
            bool on = i < n;
            rowRooms[i] = on ? rooms[i] : null;
            if (rowBtns[i].gameObject.activeSelf != on) { rowBtns[i].gameObject.SetActive(on); changedCount = true; }
            if (!on) continue;
            RoomDiscovery.Room r = rooms[i];
            string state = r.AltraVersio ? "Una altra versió del joc" : r.inGame ? "En partida" : r.Full ? "Plena" : r.players + "/" + r.maxPlayers + " jugadors";
            SetText(rowLabels[i], "<b>" + r.name + "</b>   ·   " + state);
            rowGroups[i].alpha = r.Joinable ? 1f : 0.45f;
        }
        if (changedCount)
        {
            LinkRows(n);
            // la sala marcada ha desaparegut: es marca CREAR SALA
            if (sel != null && !sel.activeInHierarchy && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(createBtn.gameObject);
        }

        string empty = "";
        if (Plataforma.Web)
            empty = "Crea una sala i digues el codi als altres,\no entra a la d'algú amb el codi que et digui.";
        else if (n == 0 && XarxaLocal.SenseXarxa)
            empty = "Aquest mòbil no és a cap Wi-Fi.\n<size=80%>Amb dades mòbils podeu jugar per internet: crea una sala o entra-hi amb un codi.</size>";
        else if (n == 0)
        {
            int dots = 1 + (int)(Time.unscaledTime * 2f) % 3;
            empty = RoomDiscovery.SupportedOnThisPlatform
                ? "Buscant sales" + new string('.', dots) + "\n<size=80%>Encara no n'hi ha cap: crea'n una, o espera que algú la creï.</size>"
                : "En aquesta plataforma no es poden buscar sales: uneix-te per IP.";
        }
        SetText(emptyText, empty);
    }

    // la navegació amb el comandament: les sales en columna i els botons a sota
    void LinkRows(int n)
    {
        Button last = n > 0 ? rowBtns[n - 1] : null;
        for (int i = 0; i < n; i++)
            Link(rowBtns[i], null, null, i > 0 ? rowBtns[i - 1] : null, i < n - 1 ? rowBtns[i + 1] : createBtn);
        bool web = Plataforma.Web;
        Link(createBtn, null, byCodeBtn, last, null);
        Link(byCodeBtn, createBtn, web ? backBtn : byIpBtn, last, null);
        Link(byIpBtn, byCodeBtn, backBtn, last, null);
        Link(backBtn, web ? byCodeBtn : byIpBtn, null, last, null);
    }

    static void SetText(TextMeshProUGUI t, string s) { if (t != null && t.text != s) t.text = s; }

    void Status(string msg)
    {
        statusText.text = msg;
        statusUntil = Time.unscaledTime + 4f;
        AudioManager.Play("ui_back");
    }

    void ClearStatus()
    {
        statusUntil = 0f;
        if (statusText != null) statusText.text = "";
    }

    // el codi de la sala per internet (tothom el veu: qualsevol el pot dir a un altre)
    static string CodeLine()
    {
        return NetRelay.Codi.Length == 0 ? "Obrint la sala..."
            : "<size=44>Codi de la sala: <b><color=#FFCC4D>" + NetRelay.Codi + "</color></b></size>";
    }

    // la IP (o les IP) d'aquest ordinador, per si algú no veu la sala a la llista
    static string HostIpLine()
    {
        List<string> ips = new List<string>();
        List<XarxaLocal.Adreca> mobil = XarxaLocal.Adreces();
        if (mobil != null)
        {
            if (mobil.Count == 0) return "Aquest mòbil no és a cap Wi-Fi: connecta'l al dels altres o comparteix el teu, o no et trobaran.";
            foreach (XarxaLocal.Adreca a in mobil) if (!ips.Contains(a.ip)) ips.Add(a.ip);
        }
        else try
        {
            foreach (IPAddress a in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
            {
                if (a.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(a)) continue;
                string s = a.ToString();
                if (!ips.Contains(s)) ips.Add(s);
            }
        }
        catch (Exception e) { Debug.LogWarning("No s'ha pogut saber la IP local: " + e.Message); }

        string adv = RoomDiscovery.Advertising ? "" : "No s'ha pogut anunciar la sala a la xarxa.  ";
        if (ips.Count == 0) return adv + "Per unir-se per IP: mira la teva IP a la configuració de xarxa" + (Plataforma.Tactil ? "." : " (al mateix ordinador, localhost).");
        return adv + "Per unir-se per IP: <b><color=#FFCC4D>" + string.Join("   ·   ", ips) + "</color></b>";
    }

    // ---------- CADA FOTOGRAMA ----------

    void Update()
    {
        // l'estat pot canviar sense avís (p. ex. de "connectant" a "connectat")
        if (dirty || Current() != shown) Refresh();
        else if (shown == State.Hosting || shown == State.Connected) Refresh(); // jugadors i xefs

        if (shown == State.Offline && offlinePage == OfflinePage.Browser && Time.unscaledTime >= nextListRefresh)
        {
            nextListRefresh = Time.unscaledTime + 0.5f;
            RefreshRooms();
        }

        // al mòbil, l'amfitrió pot canviar de Wi-Fi amb la sala oberta: la seva IP, sempre al dia
        if (Plataforma.Mobil && !NetRelay.EnUs && shown == State.Hosting && Time.unscaledTime >= nextIp && XarxaLocal.Adreces() != null)
        {
            nextIp = Time.unscaledTime + 3f;
            SetText(hostIpText, HostIpLine());
        }

        // errors i avisos de la xarxa (p. ex. no s'ha pogut connectar)
        if (!string.IsNullOrEmpty(NetGame.StatusMessage))
        {
            statusText.text = NetGame.StatusMessage;
            NetGame.StatusMessage = null;
            statusUntil = Time.unscaledTime + 6f;
        }
        else if (statusUntil > 0f && Time.unscaledTime > statusUntil) ClearStatus();

        // el botó COMENÇAR es torna a poder prémer si no ha passat res
        if (startBtn != null) startBtn.interactable = Time.unscaledTime >= startLockUntil;

        // amb la tria de xef oberta a sobre, les tecles són seves
        if (ChefSelectScreen.IsOpen) { fieldWasFocused = false; return; }

        bool fieldFocused = (ipField != null && ipField.isFocused) || (nameField != null && nameField.isFocused) || (codeField != null && codeField.isFocused);
        bool early = Time.unscaledTime - born < 0.2f; // la mateixa tecla que ha obert la pantalla no hi fa res

        if (!early && pendingSelect != null)
        {
            EventSystem es = EventSystem.current;
            if (es != null && pendingSelect.activeInHierarchy && !fieldFocused) es.SetSelectedGameObject(pendingSelect);
            pendingSelect = null;
        }

        if (!early)
        {
            bool esc = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            bool east = GamepadInput.ActivePad != null && GamepadInput.ActivePad.buttonEast.wasPressedThisFrame;
            // al mòbil, el botó de tornar tanca el teclat; si el mateix toc arriba tard, no surt de la pàgina
            if (fieldFocused) fieldUntil = Time.unscaledTime + 0.3f;
            bool justClosed = Plataforma.Tactil && Time.unscaledTime < fieldUntil;
            if (esc && (fieldFocused || fieldWasFocused || justClosed))
            {
                // Esc dins d'un camp de text només en surt
                if (ipField != null) ipField.DeactivateInputField();
                if (nameField != null) nameField.DeactivateInputField();
                if (codeField != null) codeField.DeactivateInputField();
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
                fieldFocused = false;
            }
            else if (esc || east) Back();
        }
        fieldWasFocused = fieldFocused;
    }

    // Esc / B: segons l'estat, tornar, cancel·lar o sortir
    void Back()
    {
        if (Current() != State.Offline) { Leave(); return; }
        if (offlinePage != OfflinePage.Browser) { AudioManager.Play("ui_back"); ShowBrowser(); }
        else Close(true);
    }

    void Close(bool backToModes)
    {
        if (backToModes) AudioManager.Play("ui_back");
        IsOpen = false;
        RoomDiscovery.StopBrowsing();
        Destroy(gameObject);
        if (backToModes && menu != null) ModeSelectScreen.Open(menu);
    }

    void OnDestroy()
    {
        IsOpen = false;
        RoomDiscovery.StopBrowsing(); // (l'anunci de l'amfitrió, en canvi, continua: és del gestor de xarxa)
    }

    // ---------- CONSTRUCCIÓ ----------

    static RectTransform Page(RectTransform root, string name)
    {
        RectTransform p = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        p.SetParent(root, false);
        p.anchorMin = Vector2.zero; p.anchorMax = Vector2.one;
        p.offsetMin = p.offsetMax = Vector2.zero;
        p.gameObject.SetActive(false);
        return p;
    }

    static TextMeshProUGUI Label(Transform parent, string text, float size, Vector2 anchor, Vector2 box, Color color, bool bold)
    {
        TextMeshProUGUI tx = EndScreenUI.CreateText(parent, "Text", text, size, anchor, box, color, bold);
        tx.alignment = TextAlignmentOptions.Center;
        tx.raycastTarget = false;
        return tx;
    }

    static void Link(Button b, Button left, Button right, Button up, Button down)
    {
        Navigation n = new Navigation { mode = Navigation.Mode.Explicit };
        n.selectOnLeft = left;
        n.selectOnRight = right;
        n.selectOnUp = up;
        n.selectOnDown = down;
        b.navigation = n;
    }

    // un camp de text (es fa amb el teclat; el comandament no hi entra, però ja ve omplert)
    static TMP_InputField BuildField(RectTransform parent, Vector2 anchor, Vector2 size, string placeholder, int limit, Action submit)
    {
        GameObject go = new GameObject("Camp", typeof(RectTransform));
        go.SetActive(false); // el TMP_InputField s'ha de preparar abans d'activar-se (si no, no surt el cursor)
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.sizeDelta = size;
        rt.anchoredPosition = Vector2.zero;

        Image img = go.AddComponent<Image>();
        img.sprite = UIStyle.PanelSprite();
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 0.25f;
        img.color = Color.white;

        GameObject area = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
        RectTransform art = area.GetComponent<RectTransform>();
        art.SetParent(rt, false);
        art.anchorMin = Vector2.zero; art.anchorMax = Vector2.one;
        art.offsetMin = new Vector2(22f, 8f); art.offsetMax = new Vector2(-22f, -8f);

        TextMeshProUGUI ph = FieldText(art, "Placeholder", placeholder, 28f, new Color(1f, 1f, 1f, 0.4f));
        ph.fontStyle = FontStyles.Italic;
        TextMeshProUGUI tx = FieldText(art, "Text", "", 34f, Color.white);

        TMP_InputField f = go.AddComponent<TMP_InputField>();
        f.targetGraphic = img;
        f.textViewport = art;
        f.textComponent = tx;
        f.placeholder = ph;
        f.contentType = TMP_InputField.ContentType.Standard;
        f.lineType = TMP_InputField.LineType.SingleLine;
        f.characterLimit = limit;
        f.richText = false;
        f.customCaretColor = true;
        f.caretColor = UIStyle.Gold;
        f.caretWidth = 3;
        f.selectionColor = new Color(1f, 0.8f, 0.3f, 0.35f);
        ColorBlock cb = f.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        cb.selectedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        cb.pressedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        f.colors = cb;
        // fora de la navegació amb el comandament (cal el teclat per escriure)
        f.navigation = new Navigation { mode = Navigation.Mode.None };
        // Enter dins del camp = el botó principal de la pàgina
        f.onSubmit.AddListener(_ => submit());

        go.SetActive(true);
        return f;
    }

    static TextMeshProUGUI FieldText(RectTransform parent, string name, string text, float size, Color color)
    {
        TextMeshProUGUI t = EndScreenUI.CreateText(parent, name, text, size, new Vector2(0.5f, 0.5f), Vector2.zero, color, false);
        RectTransform r = t.rectTransform;
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.richText = false;
        t.raycastTarget = false;
        return t;
    }
}
