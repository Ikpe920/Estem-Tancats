using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using TMPro;

// botons i textos compartits per les pantalles de final de partida (Game Over i victòria)
public static class EndScreenUI
{
    // crea un boto ancorat a la pantalla
    public static Button CreateButton(Transform parent, string label, Vector2 anchor, Vector2 size, Color color, UnityAction onClick)
    {
        GameObject go = new GameObject("Boto " + label, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = Vector2.zero;

        Image img = go.GetComponent<Image>(); // el fons del boto
        img.color = color;

        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        colors.fadeDuration = 0.08f;
        btn.colors = colors;

        btn.onClick.AddListener(() => AudioManager.Play("ui_click")); // so de clic a tots els botons
        if (onClick != null) btn.onClick.AddListener(onClick);

        // el text del boto, estirat per tot el requadre
        GameObject textGo = new GameObject("Text", typeof(RectTransform));
        textGo.transform.SetParent(go.transform, false);

        RectTransform trt = textGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = textGo.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null) tmp.font = TMP_Settings.defaultFontAsset;
        tmp.text = label;
        tmp.fontSize = Mathf.RoundToInt(Mathf.Clamp(size.y * 0.38f, 16f, 34f));
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.raycastTarget = false;

        UIStyle.StyleButton(btn, color); // aspecte en píxel, com la resta del joc
        return btn;
    }

    // els botons del final de la partida. Sense xarxa: "Tornar a jugar" i "Menú principal".
    // En línia (la partida l'ha acabada l'amfitrió per a tothom): ho porta EndScreenOnline
    public static void CreateEndButtons(Canvas canvas, UnityAction restart, UnityAction menu)
    {
        if (canvas == null) return;
        if (NetGame.RunEnded)
        {
            canvas.gameObject.AddComponent<EndScreenOnline>();
            return;
        }
        Transform zona = ZonaSegura.Dins(canvas.transform);
        CreateButton(zona, "Tornar a jugar", new Vector2(0.38f, EndButtonY), EndButtonSize, new Color(0.20f, 0.45f, 0.25f), restart);
        CreateButton(zona, "Menú principal", new Vector2(0.62f, EndButtonY), EndButtonSize, new Color(0.30f, 0.30f, 0.35f), menu);
        if (Plataforma.Tactil) canvas.gameObject.AddComponent<EndScreenBack>().menu = menu;
    }

    // al mòbil, més grans i una mica més avall (a sobre hi ha la targeta)
    public static float EndButtonY => Plataforma.Tactil ? 0.2f : 0.22f;
    public static Vector2 EndButtonSize => Plataforma.Tactil ? new Vector2(420f, 116f) : new Vector2(320f, 72f);

    // el botó de tornar de l'Android a les pantalles finals: surt al menú
    // (si hi ha el cartell de "FI" a sobre, només tanca el cartell)
    public static bool BackPressed()
    {
        return Plataforma.Tactil && !Iris.Busy && GamepadInput.CustomScreens == 0
            && UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame;
    }

    // crea un text ancorat a la pantalla
    public static TextMeshProUGUI CreateText(Transform parent, string objName, string text, float fontSize, Vector2 anchor, Vector2 box, Color color, bool bold = false)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = box;
        rt.anchoredPosition = Vector2.zero;

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null) tmp.font = TMP_Settings.defaultFontAsset;
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = color;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        return tmp;
    }

    // troba un text de l'escena pel nom del GameObject
    // el canvas de l'escena oberta (no els que duren entre escenes, com el del filtre de pel·lícula o
    // el del cercle de les transicions, que no reben clics)
    public static Canvas SceneCanvas()
    {
        Canvas found = null;
        foreach (GameObject root in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            Canvas c = root.GetComponentInChildren<Canvas>(true);
            if (c == null) continue;
            if (c.GetComponent<GraphicRaycaster>() != null) { ExpandScaler(c); return c; }
            if (found == null) found = c;
        }
        // perquè els botons funcionin, el canvas ha de poder rebre clics
        if (found != null && found.GetComponent<GraphicRaycaster>() == null) found.gameObject.AddComponent<GraphicRaycaster>();
        ExpandScaler(found);
        return found;
    }

    // els canvas de les escenes ajusten només per l'amplada: en pantalles més estretes que 16:9 la
    // interfície es tallaria per dalt i per baix. "Expand" fa que sempre hi càpiga sencera.
    public static void ExpandScaler(Canvas c)
    {
        if (c == null) return;
        CanvasScaler cs = c.GetComponent<CanvasScaler>();
        if (cs != null && cs.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
            cs.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
    }

    // les pantalles que s'obren a sobre del menú (Opcions, Rebost, Receptari) desactiven el canvas de
    // l'escena: si no, la navegació automàtica (fletxes / comandament) s'escapa cap als botons de sota.
    // Cal cridar-ho ABANS de crear el canvas propi (que penja d'un objecte arrel, no del de l'escena).
    public static CanvasGroup LockSceneCanvas(out bool wasInteractable)
    {
        wasInteractable = true;
        Canvas sc = SceneCanvas();
        if (sc == null) return null;
        CanvasGroup g = sc.GetComponent<CanvasGroup>();
        if (g == null) g = sc.gameObject.AddComponent<CanvasGroup>();
        wasInteractable = g.interactable;
        g.interactable = false;
        return g;
    }

    public static void UnlockSceneCanvas(CanvasGroup g, bool wasInteractable)
    {
        if (g != null) g.interactable = wasInteractable;
    }

    public static TextMeshProUGUI FindText(string name)
    {
        foreach (TextMeshProUGUI t in UnityEngine.Object.FindObjectsByType<TextMeshProUGUI>())
        {
            if (t.gameObject.name == name) return t;
        }
        return null;
    }
}

// el botó de tornar de l'Android a la pantalla final sense xarxa
public class EndScreenBack : MonoBehaviour
{
    public UnityAction menu;

    void Update() { if (EndScreenUI.BackPressed()) menu?.Invoke(); }
}

// =====================================================================
//  PANTALLA FINAL EN LÍNIA: tothom hi és connectat (la sessió no es talla en acabar la partida)
// =====================================================================
// L'amfitrió: "Tornar a jugar" (tothom torna a l'escena del joc, a la mateixa sessió) i "Sortir al menú"
// (tanca la partida de tothom). Els clients: "Esperant l'amfitrió..." i "Sortir al menú".
// Si la connexió s'ha perdut (l'amfitrió ha marxat), només l'avís i "Menú principal".
public class EndScreenOnline : MonoBehaviour
{
    const float RestartDelay = 2f; // que tothom hagi arribat a la pantalla final abans de tornar a començar

    enum Mode { None, Host, Client, Lost }

    static Vector2 Left => new Vector2(0.38f, EndScreenUI.EndButtonY);
    static Vector2 Right => new Vector2(0.62f, EndScreenUI.EndButtonY);
    static Vector2 Size => EndScreenUI.EndButtonSize;
    static readonly Color Green = new Color(0.20f, 0.45f, 0.25f), Grey = new Color(0.30f, 0.30f, 0.35f);

    private Mode mode = Mode.None;
    private GameObject holder;
    private Button restartButton;
    private TextMeshProUGUI infoText;
    private float since;
    private bool done;      // ja s'ha clicat (tornar a jugar o sortir)
    private string lostMessage;
    private int shownPlayers = -1;

    void Start() { since = Time.unscaledTime; Refresh(); }

    void Update()
    {
        Refresh();
        if (EndScreenUI.BackPressed())
        {
            if (mode == Mode.Lost) Menu(); else Leave();
        }
        if (mode == Mode.Host)
        {
            if (restartButton != null) restartButton.interactable = !done && Time.unscaledTime >= since + RestartDelay;
            int n = NetGame.PlayerCount;
            if (infoText != null && n != shownPlayers)
            {
                shownPlayers = n;
                infoText.text = n <= 1 ? "Ja no hi ha ningú més connectat" : "Tornareu a jugar tots junts (" + n + " jugadors)";
            }
        }
    }

    Mode Wanted()
    {
        if (!NetGame.Active) return Mode.Lost;
        return NetGame.IsHost ? Mode.Host : Mode.Client;
    }

    void Refresh()
    {
        if (done && mode != Mode.None) return;
        Mode want = Wanted();
        if (want == mode) return;
        mode = want;
        if (holder != null) Destroy(holder);
        restartButton = null;
        infoText = null;
        shownPlayers = -1;

        holder = new GameObject("BotonsEnLinia", typeof(RectTransform));
        holder.transform.SetParent(transform, false);
        RectTransform rt = (RectTransform)holder.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        Transform p = ZonaSegura.Dins(holder.transform);

        switch (mode)
        {
            case Mode.Host:
                restartButton = EndScreenUI.CreateButton(p, "Tornar a jugar", Left, Size, Green, Restart);
                restartButton.interactable = false;
                EndScreenUI.CreateButton(p, "Sortir al menú", Right, Size, Grey, Leave);
                infoText = EndScreenUI.CreateText(p, "InfoXarxa", "", 26f, new Vector2(0.5f, Plataforma.Tactil ? 0.09f : 0.13f), new Vector2(900f, 50f),
                    new Color(0.85f, 0.78f, 0.65f));
                infoText.raycastTarget = false;
                break;
            case Mode.Client:
                EndScreenUI.CreateText(p, "EsperantAmfitrio", "Esperant l'amfitrió...", 30f, Left, new Vector2(420f, 72f),
                    new Color(1f, 0.85f, 0.5f), true).raycastTarget = false;
                EndScreenUI.CreateButton(p, "Sortir al menú", Right, Size, Grey, Leave);
                break;
            case Mode.Lost:
                if (lostMessage == null) lostMessage = string.IsNullOrEmpty(NetGame.StatusMessage) ? "L'amfitrió ha tancat la partida" : NetGame.StatusMessage;
                EndScreenUI.CreateText(p, "AvisXarxa", lostMessage, 26f, Left, new Vector2(460f, 90f),
                    new Color(1f, 0.6f, 0.5f), true).raycastTarget = false;
                EndScreenUI.CreateButton(p, "Menú principal", Right, Size, Grey, Menu);
                break;
        }
    }

    // l'amfitrió: una partida nova per a tothom, a la mateixa sessió (els clients segueixen connectats)
    void Restart()
    {
        if (done || !NetGame.IsHost) return;
        done = true;
        NetGame.StartGame();
    }

    void Leave()
    {
        if (done) return;
        done = true;
        NetGame.Leave(); // l'amfitrió: tothom torna al menú ("L'amfitrió ha tancat la partida")
        Iris.LoadScene(SceneNames.MainMenu);
    }

    void Menu()
    {
        if (done) return;
        done = true;
        Iris.LoadScene(SceneNames.MainMenu);
    }
}
