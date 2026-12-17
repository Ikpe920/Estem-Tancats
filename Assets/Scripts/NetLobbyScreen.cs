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
//  JUGAR EN LÍNIA: la sala d'espera (al menú principal)
// =====================================================================
// Un jugador per ordinador, fins a 4. Un crea la partida (l'amfitrió) i els altres s'hi uneixen
// escrivint la seva IP. Quan l'amfitrió prem COMENÇAR, tothom passa a l'escena del joc
// (i aquesta pantalla desapareix sola amb el menú).
// Només parla amb la xarxa a través de NetGame.
public class NetLobbyScreen : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    static readonly Color Panel = new Color(0.08f, 0.07f, 0.10f, 0.97f);
    static readonly Color OnlineCol = new Color(0.18f, 0.36f, 0.58f);
    static readonly Color BackCol = new Color(0.30f, 0.30f, 0.35f);
    static readonly Color ErrorCol = new Color(1f, 0.55f, 0.5f);

    enum State { None, Offline, Hosting, Connecting, Connected }

    private MainMenu menu;
    private float born;
    private State shown = State.None;
    private GameObject pendingSelect;     // el botó que es marcarà quan ja no hi hagi perill de clic doble
    private bool dirty;
    private bool fieldWasFocused;
    private float statusUntil;
    private float startLockUntil;
    private string connectingTo = "";

    // pàgines
    private RectTransform offlinePage, hostPage, clientPage;
    private TextMeshProUGUI statusText;
    // sense connexió
    private Button hostBtn, joinBtn, backBtn;
    private TMP_InputField ipField;
    // amfitrió
    private TextMeshProUGUI hostIpText, hostPlayersText;
    private Button startBtn, cancelHostBtn;
    // client
    private TextMeshProUGUI clientText, clientPlayersText;
    private Button leaveBtn;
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
        // que l'Enter que ha confirmat el xef no premi cap botó d'aquí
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

        TextMeshProUGUI title = Label(root, "JUGAR EN LÍNIA", 80f, new Vector2(0.5f, 0.88f), new Vector2(1600f, 110f), UIStyle.Gold, true);
        UIStyle.Outline(title, 0.25f);
        Label(root, "Un jugador per ordinador, fins a 4.\nJugueu a la mateixa xarxa (o amb una VPN). Per internet, l'amfitrió ha d'obrir el port "
              + NetGame.Port + " (UDP).", 28f, new Vector2(0.5f, 0.765f), new Vector2(1500f, 100f), new Color(1f, 0.95f, 0.88f), false);
        statusText = Label(root, "", 30f, new Vector2(0.5f, 0.67f), new Vector2(1500f, 60f), ErrorCol, true);

        // ---------- SENSE CONNEXIÓ ----------
        offlinePage = Page(root, "SenseConnexio");
        hostBtn = EndScreenUI.CreateButton(offlinePage, "CREAR PARTIDA", new Vector2(0.5f, 0.555f), new Vector2(520f, 90f), UIStyle.Green, Host);
        Label(offlinePage, "o uneix-te a la partida d'un altre (escriu la IP de l'amfitrió):", 28f, new Vector2(0.5f, 0.445f), new Vector2(1400f, 50f), new Color(1f, 0.9f, 0.75f), false);
        ipField = BuildField(offlinePage, new Vector2(0.44f, 0.35f), new Vector2(600f, 80f));
        joinBtn = EndScreenUI.CreateButton(offlinePage, "UNIR-SE", new Vector2(0.68f, 0.35f), new Vector2(260f, 80f), OnlineCol, Join);
        backBtn = EndScreenUI.CreateButton(offlinePage, "Tornar", new Vector2(0.5f, 0.1f), new Vector2(300f, 72f), BackCol, () => Close(true));
        Link(hostBtn, null, null, null, joinBtn);
        Link(joinBtn, null, null, hostBtn, backBtn);
        Link(backBtn, null, null, joinBtn, null);

        // ---------- AMFITRIÓ ----------
        hostPage = Page(root, "Amfitrio");
        TextMeshProUGUI you = Label(hostPage, "Ets l'amfitrió", 46f, new Vector2(0.5f, 0.585f), new Vector2(1200f, 70f), UIStyle.Gold, true);
        UIStyle.Outline(you, 0.2f);
        hostIpText = Label(hostPage, "", 32f, new Vector2(0.5f, 0.475f), new Vector2(1500f, 150f), Color.white, false);
        hostPlayersText = Label(hostPage, "", 40f, new Vector2(0.5f, 0.355f), new Vector2(800f, 60f), new Color(0.6f, 1f, 0.65f), true);
        startBtn = EndScreenUI.CreateButton(hostPage, "COMENÇAR", new Vector2(0.5f, 0.24f), new Vector2(420f, 90f), UIStyle.Green, StartGame);
        cancelHostBtn = EndScreenUI.CreateButton(hostPage, "Cancel·lar", new Vector2(0.5f, 0.1f), new Vector2(300f, 72f), BackCol, Leave);
        Link(startBtn, null, null, null, cancelHostBtn);
        Link(cancelHostBtn, null, null, startBtn, null);

        // ---------- CLIENT ----------
        clientPage = Page(root, "Client");
        clientText = Label(clientPage, "", 40f, new Vector2(0.5f, 0.5f), new Vector2(1500f, 120f), Color.white, true);
        clientPlayersText = Label(clientPage, "", 40f, new Vector2(0.5f, 0.38f), new Vector2(800f, 60f), new Color(0.6f, 1f, 0.65f), true);
        leaveBtn = EndScreenUI.CreateButton(clientPage, "Cancel·lar", new Vector2(0.5f, 0.1f), new Vector2(300f, 72f), BackCol, Leave);
        leaveLabel = leaveBtn.GetComponentInChildren<TextMeshProUGUI>();
        Link(leaveBtn, null, null, null, null);

        Refresh();
    }

    // ---------- ACCIONS ----------

    void Host()
    {
        ClearStatus();
        NetGame.Host();
        Refresh();
    }

    void Join()
    {
        if (NetGame.Active) return;
        string ip = ipField != null && ipField.text != null ? ipField.text.Trim() : "";
        if (ip.Length == 0) ip = "localhost";
        connectingTo = ip;
        ClearStatus();
        NetGame.Join(ip);
        Refresh();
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
        Refresh();
    }

    // ---------- ESTAT ----------

    static State Current()
    {
        if (NetGame.IsHost) return State.Hosting;
        if (NetGame.IsClientOnly) return NetGame.Connected ? State.Connected : State.Connecting;
        return State.Offline;
    }

    void Refresh()
    {
        dirty = false;
        State s = Current();
        if (s != shown)
        {
            shown = s;
            offlinePage.gameObject.SetActive(s == State.Offline);
            hostPage.gameObject.SetActive(s == State.Hosting);
            clientPage.gameObject.SetActive(s == State.Connecting || s == State.Connected);
            switch (s)
            {
                case State.Offline:
                    if (ipField != null && string.IsNullOrEmpty(ipField.text)) ipField.text = NetGame.LastAddress;
                    pendingSelect = hostBtn.gameObject;
                    break;
                case State.Hosting:
                    hostIpText.text = HostIpLine();
                    startLockUntil = 0f;
                    pendingSelect = startBtn.gameObject;
                    break;
                case State.Connecting:
                    leaveLabel.text = "Cancel·lar";
                    pendingSelect = leaveBtn.gameObject;
                    break;
                case State.Connected:
                    leaveLabel.text = "Sortir";
                    pendingSelect = leaveBtn.gameObject;
                    ClearStatus();
                    break;
            }
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        string players = "Jugadors: " + Mathf.Max(1, NetGame.PlayerCount) + "/4";
        if (s == State.Hosting) SetText(hostPlayersText, players);
        if (s == State.Connecting)
        {
            SetText(clientText, "Connectant a " + connectingTo + "...");
            SetText(clientPlayersText, "");
        }
        else if (s == State.Connected)
        {
            SetText(clientText, "Connectat! Esperant que l'amfitrió comenci...");
            SetText(clientPlayersText, players);
        }
    }

    static void SetText(TextMeshProUGUI t, string s) { if (t != null && t.text != s) t.text = s; }

    void ClearStatus()
    {
        statusUntil = 0f;
        if (statusText != null) statusText.text = "";
    }

    // la IP (o les IP) d'aquest ordinador a la xarxa local, per dir-la als altres
    static string HostIpLine()
    {
        List<string> ips = new List<string>();
        try
        {
            foreach (IPAddress a in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
            {
                if (a.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(a)) continue;
                string s = a.ToString();
                if (!ips.Contains(s)) ips.Add(s);
            }
        }
        catch (Exception e) { Debug.LogWarning("No s'ha pogut saber la IP local: " + e.Message); }

        if (ips.Count == 0)
            return "No s'ha pogut saber la teva IP: mira-la a la configuració de xarxa (a Windows, amb ipconfig).\n"
                 + "<size=80%>Per provar-ho al mateix ordinador, l'altre pot escriure localhost.</size>";
        return "Els altres jugadors han d'escriure aquesta IP:\n<size=130%><b><color=#FFCC4D>" + string.Join("   ·   ", ips) + "</color></b></size>\n"
             + "<size=80%>(al mateix ordinador, localhost)</size>";
    }

    // ---------- CADA FOTOGRAMA ----------

    void Update()
    {
        // l'estat pot canviar sense avís (p. ex. de "connectant" a "connectat")
        if (dirty || Current() != shown) Refresh();
        else if (shown == State.Hosting || shown == State.Connected) Refresh(); // el nombre de jugadors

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

        bool fieldFocused = ipField != null && ipField.isFocused;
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
            if (esc && (fieldFocused || fieldWasFocused))
            {
                // Esc dins del camp de la IP només en surt
                if (ipField != null) ipField.DeactivateInputField();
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
        switch (Current())
        {
            case State.Offline: Close(true); break;
            default: Leave(); break;
        }
    }

    void Close(bool backToModes)
    {
        if (backToModes) AudioManager.Play("ui_back");
        IsOpen = false;
        Destroy(gameObject);
        if (backToModes && menu != null) ModeSelectScreen.Open(menu);
    }

    void OnDestroy() { IsOpen = false; }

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

    // el camp per escriure la IP (es fa amb el teclat; el comandament no hi entra)
    TMP_InputField BuildField(RectTransform parent, Vector2 anchor, Vector2 size)
    {
        GameObject go = new GameObject("CampIP", typeof(RectTransform));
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

        TextMeshProUGUI ph = FieldText(art, "Placeholder", "IP de l'amfitrió (p. ex. 192.168.1.20)", 28f, new Color(1f, 1f, 1f, 0.4f));
        ph.fontStyle = FontStyles.Italic;
        TextMeshProUGUI tx = FieldText(art, "Text", "", 34f, Color.white);

        TMP_InputField f = go.AddComponent<TMP_InputField>();
        f.targetGraphic = img;
        f.textViewport = art;
        f.textComponent = tx;
        f.placeholder = ph;
        f.contentType = TMP_InputField.ContentType.Standard;
        f.lineType = TMP_InputField.LineType.SingleLine;
        f.characterLimit = 64;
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
        // Enter dins del camp = unir-se
        f.onSubmit.AddListener(_ => Join());

        // s'activa de debò quan es mostra la pàgina (i llavors s'hi posa l'última IP)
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
