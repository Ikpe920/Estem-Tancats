using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;

// =====================================================================
//  JUGAR COOPERATIU: la sala del cooperatiu local (al menú principal)
// =====================================================================
// Dos jugadors al mateix ordinador: el J1 amb teclat i ratolí (sempre hi és) i el J2 amb un comandament.
// El J2 s'uneix prement Start · Select (Share) o A / Creu al seu comandament, i en surt amb B / Cercle.
// COMENÇAR (o Enter, o Start al comandament del J2) comença la partida quan hi ha el J2;
// Tornar (o Esc) torna a la tria de mode. El que es tria es guarda a CoopLocal (SetLobby) per a la partida.
// Mentre és oberta, el comandament del J2 queda agafat (no mou els menús del J1).
public class CoopLobbyScreen : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    static readonly Color Panel = new Color(0.08f, 0.07f, 0.10f, 0.97f);
    static readonly Color BackCol = new Color(0.30f, 0.30f, 0.35f);
    static readonly Color SlotCol = new Color(0.16f, 0.12f, 0.12f, 1f);

    private MainMenu menu;
    private float born;
    private float joinedAt;
    private bool started;

    private Gamepad pad;                                      // el comandament del J2 (null: encara no s'hi ha unit)
    private readonly List<Gamepad> twins = new List<Gamepad>(); // les seves còpies virtuals (Steam / DS4Windows)
    private readonly List<Gamepad> pressed = new List<Gamepad>();

    private TextMeshProUGUI j2Title, j2Text, hintText;
    private Image j2Slot;
    private Button startBtn;
    private int padsVistos;  // al mòbil: quants comandaments hi havia l'últim cop que s'ha escrit el text

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init() { IsOpen = false; }

    public static void Open(MainMenu menu)
    {
        if (IsOpen) return;
        CoopLobbyScreen s = new GameObject("JugarCooperatiu").AddComponent<CoopLobbyScreen>();
        s.menu = menu;
        s.Build();
    }

    void Build()
    {
        IsOpen = true;
        born = Time.unscaledTime;
        CoopLocal.ClearLobby();
        // que l'Enter que ha confirmat el xef no premi cap botó d'aquí
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);

        GameObject canvasGo = new GameObject("CanvasCooperatiu", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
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
        bool tactil = Plataforma.Tactil;

        TextMeshProUGUI title = Label(root, "JUGAR COOPERATIU", 80f, new Vector2(0.5f, 0.88f), new Vector2(1600f, 110f), UIStyle.Gold, true);
        UIStyle.Outline(title, 0.25f);
        Label(root, (tactil ? "Dos xefs a la mateixa pantalla." : "Dos xefs al mateix ordinador.") + " L'experiència i el nivell són de tots dos,\nperò cadascú tria els seus plats.",
              28f, new Vector2(0.5f, 0.765f), new Vector2(1500f, 100f), new Color(1f, 0.95f, 0.88f), false);

        // J1: sempre hi és
        Slot(root, new Vector2(0.3f, 0.48f), PlayerControls.LabelColorFor(0), out TextMeshProUGUI j1Title, out TextMeshProUGUI j1Text);
        j1Title.text = PlayerControls.LabelFor(0);
        j1Text.text = (tactil ? "Pantalla tàctil" : "Teclat i ratolí") + "\n<size=75%><color=#9CFFA6>A punt!</color></size>";

        // J2: espera un comandament
        j2Slot = Slot(root, new Vector2(0.7f, 0.48f), PlayerControls.LabelColorFor(1), out j2Title, out j2Text);
        j2Title.text = PlayerControls.LabelFor(1);

        hintText = Label(root, "", 26f, new Vector2(0.5f, 0.235f), new Vector2(1500f, 50f), new Color(1f, 0.9f, 0.75f), false);

        startBtn = EndScreenUI.CreateButton(root, "COMENÇAR", new Vector2(0.62f, 0.12f), new Vector2(420f, tactil ? 116f : 90f), UIStyle.Green, StartGame);
        Button back = EndScreenUI.CreateButton(root, "Tornar", new Vector2(0.36f, 0.12f), new Vector2(300f, tactil ? 116f : 72f), BackCol, () => Close(true));
        Link(back, null, startBtn);
        Link(startBtn, back, null);

        Refresh();
    }

    // una targeta per jugador
    Image Slot(RectTransform root, Vector2 anchor, Color color, out TextMeshProUGUI head, out TextMeshProUGUI body)
    {
        GameObject go = new GameObject("Jugador", typeof(RectTransform), typeof(Image));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(root, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.sizeDelta = new Vector2(560f, 340f);
        Image img = go.GetComponent<Image>();
        img.sprite = UIStyle.PanelSprite();
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 0.25f;
        img.color = SlotCol;
        img.raycastTarget = false;

        head = Label(rt, "", 64f, new Vector2(0.5f, 0.78f), new Vector2(520f, 90f), color, true);
        UIStyle.Outline(head, 0.2f);
        body = Label(rt, "", 32f, new Vector2(0.5f, 0.38f), new Vector2(520f, 180f), Color.white, false);
        body.textWrappingMode = TextWrappingModes.Normal;
        return img;
    }

    // ---------- ACCIONS ----------

    void Join(Gamepad g)
    {
        pad = g;
        joinedAt = Time.unscaledTime;
        GamepadInput.Claim(g);
        foreach (Gamepad t in twins) GamepadInput.Claim(t);
        AudioManager.Play("set");
        GamepadInput.Rumble(g, 0.3f, 0.4f, 0.2f);
        if (Plataforma.Tactil) GamepadInput.PassaATactil(); // el comandament és del J2: el J1 segueix amb la pantalla
        Refresh();
    }

    void LeaveSlot()
    {
        ReleasePads();
        AudioManager.Play("ui_back");
        Refresh();
    }

    void ReleasePads()
    {
        if (pad != null) GamepadInput.Release(pad);
        foreach (Gamepad t in twins) GamepadInput.Release(t);
        pad = null;
        twins.Clear();
    }

    void StartGame()
    {
        if (started || pad == null) return;
        started = true;
        CoopLocal.SetLobby(pad, twins);
        ReleasePads(); // a la partida, el comandament el torna a agafar el J2 (PlayerControls)
        BossRush.Active = false;
        DailyChallenge.Active = false;
        Time.timeScale = 1f;
        IsOpen = false;
        Destroy(gameObject);
        Iris.LoadScene(SceneNames.Story); // com El Servei: la història i després la partida
    }

    void Refresh()
    {
        bool joined = pad != null;
        string join = GamepadInput.StartButton() + " · " + GamepadInput.SelectButton() + " · " + GamepadInput.South();
        if (joined)
        {
            j2Text.text = "Comandament\n<size=70%>" + pad.displayName + "</size>\n<size=75%><color=#9CFFA6>A punt!</color></size>";
            j2Slot.color = SlotCol;
            hintText.text = "COMENÇAR (Enter, o " + GamepadInput.StartButton() + " al comandament del J2) · "
                          + GamepadInput.East() + ": el J2 surt · Esc: tornar";
        }
        else
        {
            j2Text.text = "<color=#FFFFFF99>Esperant un comandament...</color>\n<size=75%>Prem " + join + " per unir-te</size>";
            j2Slot.color = new Color(SlotCol.r, SlotCol.g, SlotCol.b, 0.6f);
            hintText.text = Gamepad.all.Count == 0
                ? "Connecta un comandament per al J2"
                : "El J2 s'uneix amb el seu comandament · Esc: tornar";
        }
        // al mòbil: el J2 necessita un comandament Bluetooth
        if (Plataforma.Tactil)
        {
            padsVistos = Gamepad.all.Count;
            if (joined) hintText.text = "Toca COMENÇAR";
            else if (padsVistos > 0) hintText.text = "El J2 s'uneix amb el seu comandament";
            else
            {
                j2Text.text = "Cal un <b>comandament Bluetooth</b>\n<size=75%><color=#FFFFFF99>Encara no n'hi ha cap de connectat</color></size>";
                hintText.text = "Per jugar dos en un mòbil, el J2 necessita un comandament Bluetooth: connecta'l als paràmetres del telèfon";
            }
        }
        startBtn.interactable = joined;
    }

    // ---------- CADA FOTOGRAMA ----------

    void Update()
    {
        if (started) return;
        bool early = Time.unscaledTime - born < 0.2f; // la mateixa tecla que ha obert la pantalla no hi fa res

        // el comandament del J2 no ha de prémer els botons de la pantalla (l'EventSystem els llegeix tots):
        // aquí el J1 fa servir el ratolí i les tecles (Enter, Esc)
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            EventSystem.current.SetSelectedGameObject(null);

        // el comandament del J2 s'ha desconnectat
        if (pad != null && !pad.added) { ReleasePads(); Refresh(); }
        else if (Plataforma.Tactil && Gamepad.all.Count != padsVistos) Refresh(); // se n'ha connectat o desconnectat un

        if (early) return;

        if (pad == null)
        {
            Gamepad g = CoopLocal.DetectJoin(pressed);
            if (g != null)
            {
                twins.Clear();
                twins.AddRange(pressed);
                Join(g);
                return;
            }
        }
        else
        {
            if (pad.buttonEast.wasPressedThisFrame) { LeaveSlot(); return; }
            if (pad.startButton.wasPressedThisFrame && Time.unscaledTime - joinedAt > 0.3f) { StartGame(); return; }
        }

        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) && pad != null) { StartGame(); return; }
        bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;
        // B a un comandament que no és el del J2 també torna enrere
        bool east = pad == null && GamepadInput.ActivePad != null && GamepadInput.ActivePad.buttonEast.wasPressedThisFrame;
        if (esc || east) Close(true);
    }

    void Close(bool backToModes)
    {
        if (backToModes) AudioManager.Play("ui_back");
        ReleasePads();
        CoopLocal.ClearLobby();
        IsOpen = false;
        Destroy(gameObject);
        if (backToModes && menu != null) ModeSelectScreen.Open(menu);
    }

    void OnDestroy()
    {
        IsOpen = false;
        if (!started) ReleasePads();
    }

    // ---------- CONSTRUCCIÓ ----------

    static TextMeshProUGUI Label(Transform parent, string text, float size, Vector2 anchor, Vector2 box, Color color, bool bold)
    {
        TextMeshProUGUI tx = EndScreenUI.CreateText(parent, "Text", text, size, anchor, box, color, bold);
        tx.alignment = TextAlignmentOptions.Center;
        tx.raycastTarget = false;
        return tx;
    }

    static void Link(Button b, Button left, Button right)
    {
        Navigation n = new Navigation { mode = Navigation.Mode.Explicit };
        n.selectOnLeft = left;
        n.selectOnRight = right;
        b.navigation = n;
    }
}
