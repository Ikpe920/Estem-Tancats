using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Menú de pausa: Esc (teclat) o Start (comandament) durant la partida.
// Es crea sol a l'escena del joc, no cal posar-lo a cap objecte. També guarda el volum.
//
// Només s'obre si el joc no està ja pausat per una altra pantalla (triar plat, presentació del cap,
// canvi d'acte), perquè aquestes miren "timeScale == 0" i tornen el temps a 1 quan acaben.
// En línia, obrir-lo atura la partida de tothom (NetPause: els altres veuen "J2 ha posat pausa"); es pot
// obrir encara que la partida ja estigui aturada per un altre jugador, i en tancar-lo es deixa d'aturar.
public class PauseMenu : MonoBehaviour
{
    const string VolumeKey = "volume";
    const float VolumeStep = 0.1f;

    public static bool IsOpen { get; private set; }

    // després de clicar "Continuar", el clic que encara està premut no ha de disparar
    public static bool SuppressMouseFire;

    private GameObject root;
    private Button continueButton;
    private TextMeshProUGUI volumeText;
    private Button tutorialButton;
    private Button vibrationButton;
    private Button filmButton;
    private Button disparButton; // només al mòbil
    private TextMeshProUGUI helpText;
    private Button restartButton, menuButton;
    private string menuLabel = "Menú principal"; // en línia canvia (sortir / tancar la partida per a tothom)

    // "Tornar a començar" i "Menú principal" demanen una segona pulsació (no es perd la partida per error)
    const float ConfirmTime = 3f;
    const string ConfirmLabel = "Segur? Torna-hi a prémer";
    private Button armedButton;
    private string armedLabel;
    private float armedUntil;

    // l'últim fotograma en què hi havia una pantalla pròpia oberta (triar plat, presentació del cap...)
    private int lastCustomScreenFrame = -10;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init()
    {
        IsOpen = false;
        SuppressMouseFire = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // si alguna cosa falla aquí, que no aturi els altres scripts que esperen l'escena (Unity els crida
    // un darrere l'altre i un error talla la resta: per exemple, el que crea les taules i les caixes)
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        try { OnSceneLoadedSafe(scene, mode); }
        catch (System.Exception e) { Debug.LogException(e); }
    }

    static void OnSceneLoadedSafe(Scene scene, LoadSceneMode mode)
    {
        IsOpen = false;
        SuppressMouseFire = false;
        AudioListener.volume = PlayerPrefs.GetFloat(VolumeKey, 1f); // el volum guardat, a totes les escenes

        if (scene.name == SceneNames.Game && FindAnyObjectByType<PauseMenu>() == null)
            new GameObject("PauseMenu").AddComponent<PauseMenu>();
    }

    void Start()
    {
        Build();
        root.SetActive(false);
        GamepadInput.OnModeChanged += OnInputModeChanged;
        pausaPendent = Plataforma.Mobil && !Application.isFocused; // s'ha sortit del joc mentre es carregava
    }

    void OnDestroy()
    {
        GamepadInput.OnModeChanged -= OnInputModeChanged;
        if (IsOpen) Time.timeScale = 1f;
        IsOpen = false;
    }

    // si es canvia de teclat a comandament (o de comandament) amb la pausa oberta, els textos d'ajuda també
    void OnInputModeChanged()
    {
        if (IsOpen) RefreshVibration();
    }

    void Update()
    {
        if (GamepadInput.CustomScreens > 0) lastCustomScreenFrame = Time.frameCount;
        if (pausaPendent) PausaSola();
        if (armedButton != null && Time.unscaledTime >= armedUntil) Disarm();
        if (!PlayerControls.PausePressed(IsOpen)) return;

        if (IsOpen) Resume();
        else TryOpen();
    }

    // si la finestra perd el focus enmig de la partida, pausem
    void OnApplicationFocus(bool focused)
    {
        if (Plataforma.Tactil) { if (!focused) PausaSola(); return; }
        // en línia no: el joc dels altres no s'atura (i dos jocs al mateix ordinador es treuen el focus)
        if (!focused && !NetGame.Active) TryOpen();
    }

    void OnApplicationPause(bool paused) { if (paused && Plataforma.Tactil) PausaSola(); }

    // ---------- LA PAUSA AUTOMÀTICA DEL MÒBIL ----------

    private bool pausaPendent; // s'ha sortit del joc quan no es podia obrir la pausa: s'obre tan aviat com es pugui

    void PausaSola()
    {
        pausaPendent = false;
        // en línia, només si som l'amfitrió i no hi ha ningú més
        if (NetGame.Active && (!NetGame.IsHost || NetPause.HasRemotePlayers || NetGame.RunEnded)) return;
        TryOpen(true);
        if (IsOpen) return;
        // el jugador ja torna a mirar, i una altra pantalla té el joc aturat (o s'està morint): no cal
        bool aturat = GamepadInput.CustomScreens > 0 || Time.timeScale == 0f || PlayerHealth.IsDying || Iris.Busy;
        pausaPendent = !(aturat && Application.isFocused && !CicleVida.Fora);
    }

    // sola = en sortir del joc (mòbil): també enmig d'una pausa d'impacte o de l'avís de pujar de nivell. Tots dos
    // comproven si algú més ha tocat el temps, i en continuar el joc torna a la velocitat normal
    void TryOpen(bool sola = false)
    {
        if (IsOpen || root == null) return;
        if (PlayerHealth.IsDying) return;
        // una altra pantalla ja ha pausat el joc (o una pausa d'impacte); en línia, sí sobre la pausa d'un altre jugador
        bool aturat = sola ? Time.timeScale == 0f : Time.timeScale < 0.5f;
        if (aturat && !NetPause.PausedByNetOnly) return;
        // ni sobre una pantalla pròpia (triar plat, presentació del cap, canvi d'acte...), ni el mateix
        // fotograma que es tanca: l'Esc / Start que la tanca no ha d'obrir la pausa
        if (GamepadInput.CustomScreens > 0 || Time.frameCount - lastCustomScreenFrame <= 1) return;

        Disarm();
        IsOpen = true;
        if (!NetGame.Active) Time.timeScale = 0f; // en línia l'atura la pausa en línia (NetPause), per a tothom
        RefreshVolume();
        RefreshTutorialButton();
        RefreshVibration();
        RefreshFilm();
        if (disparButton != null) SetLabel(disparButton, "Disparar: " + ControlsTactils.NomDispar);
        // en línia, "tornar a començar" tallaria la connexió i faria una partida sola: no hi és
        if (restartButton != null) restartButton.gameObject.SetActive(!NetGame.Active);
        // en línia: el client només surt ell; l'amfitrió tanca la partida de tothom (tots tornen al menú)
        menuLabel = !NetGame.Active ? "Menú principal" : NetGame.IsHost ? "Tancar la partida (tothom)" : "Sortir al menú";
        if (menuButton != null) SetLabel(menuButton, menuLabel);
        if (tactil && menuButton != null) // al mòbil van de costat: en línia, el del menú queda sol al mig
            ((RectTransform)menuButton.transform).anchoredPosition = new Vector2(NetGame.Active ? 0f : ColumnaX, FilaY(1));
        root.SetActive(true);
        if (!sola) AudioManager.Play("ui_click");

        // perquè es pugui navegar amb el comandament
        if (EventSystem.current != null && continueButton != null && GamepadInput.Mode != GamepadInput.ControlMode.Tactil)
            EventSystem.current.SetSelectedGameObject(continueButton.gameObject);
    }

    public void Resume()
    {
        if (!IsOpen) return;
        Disarm();
        IsOpen = false;
        root.SetActive(false);
        AudioManager.Play("ui_back");
        if (!NetGame.Active) Time.timeScale = 1f; // en línia, la pausa en línia el torna a 1 quan ningú més l'aturi
        SuppressMouseFire = true;
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
    }

    void Restart()
    {
        if (!Confirm(restartButton, "Tornar a començar")) return;
        IsOpen = false;
        Time.timeScale = 1f;
        RunStats.Reset();
        if (BossRush.Active) BossRush.Begin(); // torna a començar els caps seguits
        Iris.LoadScene(SceneNames.Game);
    }

    void GoToMenu()
    {
        if (!Confirm(menuButton, menuLabel, NetGame.IsHost ? "Segur? Tothom tornarà al menú" : ConfirmLabel)) return;
        IsOpen = false;
        Time.timeScale = 1f;
        // en sortir de l'escena del joc es tanca la connexió (EstemNetworkManager): als altres els arriba
        // "L'amfitrió ha tancat la partida" (si és l'amfitrió) o "J2 s'ha desconnectat" (si és un client)
        Iris.LoadScene(SceneNames.MainMenu);
    }

    // true si és la segona pulsació (dins del temps); si no, canvia el text i espera
    bool Confirm(Button b, string label, string confirmText = ConfirmLabel)
    {
        if (b == null) return true;
        if (armedButton == b && Time.unscaledTime < armedUntil) { Disarm(); return true; }
        Disarm();
        armedButton = b;
        armedLabel = label;
        armedUntil = Time.unscaledTime + ConfirmTime;
        SetLabel(b, confirmText);
        return false;
    }

    // torna el text original al botó que esperava la confirmació
    void Disarm()
    {
        if (armedButton != null) SetLabel(armedButton, armedLabel);
        armedButton = null;
    }

    static void SetLabel(Button b, string text)
    {
        TextMeshProUGUI t = b.GetComponentInChildren<TextMeshProUGUI>();
        if (t == null) return;
        t.enableAutoSizing = true; // el text de confirmació és més llarg
        t.fontSizeMin = 18f;
        t.fontSizeMax = 30f;
        t.text = text;
    }

    void EnableTutorial()
    {
        TutorialHints.Done = false;
        RefreshTutorialButton();
    }

    void RefreshTutorialButton()
    {
        if (tutorialButton == null) return;
        TextMeshProUGUI t = tutorialButton.GetComponentInChildren<TextMeshProUGUI>();
        if (t == null) return;
        t.enableAutoSizing = true; // el text "activat" és més llarg
        t.fontSizeMin = 18f;
        t.fontSizeMax = 30f;
        t.text = TutorialHints.Done ? "Tornar a veure el tutorial" : "Tutorial activat (propera partida)";
    }

    void ToggleVibration()
    {
        GamepadInput.Vibration = !GamepadInput.Vibration;
        RefreshVibration();
        if (GamepadInput.Vibration) GamepadInput.Rumble(0.4f, 0.4f, 0.2f); // perquè es noti que torna a anar
    }

    void RefreshVibration()
    {
        if (vibrationButton == null) return;
        TextMeshProUGUI t = vibrationButton.GetComponentInChildren<TextMeshProUGUI>();
        if (t != null) t.text = GamepadInput.UsingGamepad && !GamepadInput.CanRumble
            ? "Vibració: no disponible en aquest comandament"
            : (Plataforma.Tactil ? "Vibració: " : "Vibració del comandament: ") + (GamepadInput.Vibration ? "Sí" : "No");
        if (helpText != null && GamepadInput.Mode == GamepadInput.ControlMode.Tactil)
        {
            helpText.text = ""; // es toquen els botons
            return;
        }
        if (helpText != null)
            helpText.text = GamepadInput.UsingGamepad
                ? GamepadInput.StartButton() + " o " + GamepadInput.East() + " per continuar"
                : "Esc per continuar";
        if (helpText != null)
            helpText.text += "   ·   Mantén " + (GamepadInput.UsingGamepad ? GamepadInput.SelectButton() : "Tab") + " per veure els teus plats";
    }

    void ToggleFilm()
    {
        FilmFilter.Enabled = !FilmFilter.Enabled;
        RefreshFilm();
    }

    void RefreshFilm()
    {
        if (filmButton == null) return;
        TextMeshProUGUI t = filmButton.GetComponentInChildren<TextMeshProUGUI>();
        if (t != null) t.text = "Filtre de pel·lícula antiga: " + (FilmFilter.Enabled ? "Sí" : "No");
    }

    void ChangeVolume(float delta)
    {
        float v = Mathf.Clamp01(Mathf.Round((AudioListener.volume + delta) * 10f) / 10f);
        AudioListener.volume = v;
        PlayerPrefs.SetFloat(VolumeKey, v);
        PlayerPrefs.Save();
        RefreshVolume();
    }

    void RefreshVolume()
    {
        if (volumeText != null)
            volumeText.text = "Volum: " + Mathf.RoundToInt(AudioListener.volume * 100f) + "%";
    }

    // ---------- LA INTERFÍCIE (es crea per codi, com la dels plats) ----------

    void Build()
    {
        // un canvas propi per sobre de tot, que s'escala amb la pantalla
        GameObject canvasGo = new GameObject("PauseCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        // fons fosc que tapa el joc (i els clics)
        root = new GameObject("Pausa", typeof(RectTransform), typeof(Image));
        root.transform.SetParent(canvasGo.transform, false);
        RectTransform rt = root.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        root.GetComponent<Image>().color = new Color(0.06f, 0.04f, 0.06f, 0.82f);

        Transform p = root.transform;
        if (Plataforma.Tactil) { BuildTactil(ZonaSegura.Dins(p)); return; }
        EndScreenUI.CreateText(p, "Titol", "PAUSA", 96f, new Vector2(0.5f, 0.83f), new Vector2(900f, 140f),
            new Color(1f, 0.8f, 0.3f), true);

        Vector2 size = new Vector2(420f, 80f);
        continueButton = EndScreenUI.CreateButton(p, "Continuar", new Vector2(0.5f, 0.69f), size,
            new Color(0.20f, 0.45f, 0.25f), Resume);
        restartButton = EndScreenUI.CreateButton(p, "Tornar a començar", new Vector2(0.5f, 0.605f), size,
            new Color(0.55f, 0.33f, 0.12f), Restart);
        menuButton = EndScreenUI.CreateButton(p, "Menú principal", new Vector2(0.5f, 0.52f), size,
            new Color(0.30f, 0.30f, 0.35f), GoToMenu);

        // tornar a veure el tutorial a la propera partida
        tutorialButton = EndScreenUI.CreateButton(p, "Tornar a veure el tutorial", new Vector2(0.5f, 0.435f), size,
            new Color(0.25f, 0.35f, 0.50f), EnableTutorial);

        // volum: [-]  Volum: 80%  [+]
        Vector2 small = new Vector2(80f, 80f);
        EndScreenUI.CreateButton(p, "-", new Vector2(0.40f, 0.345f), small,
            new Color(0.30f, 0.30f, 0.35f), () => ChangeVolume(-VolumeStep));
        volumeText = EndScreenUI.CreateText(p, "Volum", "", 40f, new Vector2(0.5f, 0.345f), new Vector2(260f, 80f),
            Color.white);
        volumeText.raycastTarget = false; // que no tapi els botons del costat
        EndScreenUI.CreateButton(p, "+", new Vector2(0.60f, 0.345f), small,
            new Color(0.30f, 0.30f, 0.35f), () => ChangeVolume(VolumeStep));

        // vibració del comandament: sí / no
        vibrationButton = EndScreenUI.CreateButton(p, "", new Vector2(0.5f, 0.258f), new Vector2(420f, 64f),
            new Color(0.30f, 0.30f, 0.35f), ToggleVibration);

        // filtre de pel·lícula antiga: sí / no
        filmButton = EndScreenUI.CreateButton(p, "", new Vector2(0.5f, 0.183f), new Vector2(420f, 64f),
            new Color(0.40f, 0.30f, 0.18f), ToggleFilm);

        helpText = EndScreenUI.CreateText(p, "Ajuda", "", 28f, new Vector2(0.5f, 0.09f),
            new Vector2(900f, 60f), new Color(0.85f, 0.78f, 0.65f));
        helpText.raycastTarget = false;
    }

    // ---------- AL MÒBIL ----------
    // Botons més grans, a dues columnes (en una de sola no hi cabrien). Les mides, amb la pantalla de 1920x1080:
    // cada fila fa 125 d'alt i en deixa 20 fins a la següent.
    const float ColumnaX = 290f;
    private bool tactil;

    static float FilaY(int fila) { return 225f - 145f * fila; }

    void BuildTactil(Transform p)
    {
        tactil = true;
        Color gris = new Color(0.30f, 0.30f, 0.35f);
        Vector2 mida = new Vector2(550f, 125f), petit = new Vector2(125f, 125f);

        TextMeshProUGUI titol = EndScreenUI.CreateText(p, "Titol", "PAUSA", 96f, new Vector2(0.5f, 0.5f), new Vector2(900f, 130f),
            new Color(1f, 0.8f, 0.3f), true);
        titol.raycastTarget = false;
        titol.rectTransform.anchoredPosition = new Vector2(0f, 385f);

        continueButton = Boto(p, "Continuar", new Vector2(-ColumnaX, FilaY(0)), mida, new Color(0.20f, 0.45f, 0.25f), Resume);
        // com es dispara: es pot anar provant a mitja partida
        disparButton = Boto(p, "Disparar: " + ControlsTactils.NomDispar, new Vector2(ColumnaX, FilaY(0)), mida, new Color(0.55f, 0.22f, 0.18f), () =>
        {
            ControlsTactils.CanviaDispar();
            SetLabel(disparButton, "Disparar: " + ControlsTactils.NomDispar);
        });
        restartButton = Boto(p, "Tornar a començar", new Vector2(-ColumnaX, FilaY(1)), mida, new Color(0.55f, 0.33f, 0.12f), Restart);
        menuButton = Boto(p, "Menú principal", new Vector2(ColumnaX, FilaY(1)), mida, gris, GoToMenu);
        tutorialButton = Boto(p, "Tornar a veure el tutorial", new Vector2(-ColumnaX, FilaY(2)), mida, new Color(0.25f, 0.35f, 0.50f), EnableTutorial);
        vibrationButton = Boto(p, "", new Vector2(ColumnaX, FilaY(2)), mida, gris, ToggleVibration);
        filmButton = Boto(p, "", new Vector2(-ColumnaX, FilaY(3)), mida, new Color(0.40f, 0.30f, 0.18f), ToggleFilm);

        // volum: [-]  Volum: 80%  [+]
        Boto(p, "-", new Vector2(ColumnaX - 212f, FilaY(3)), petit, gris, () => ChangeVolume(-VolumeStep));
        volumeText = EndScreenUI.CreateText(p, "Volum", "", 40f, new Vector2(0.5f, 0.5f), new Vector2(290f, 80f), Color.white);
        volumeText.raycastTarget = false;
        volumeText.rectTransform.anchoredPosition = new Vector2(ColumnaX, FilaY(3));
        Boto(p, "+", new Vector2(ColumnaX + 212f, FilaY(3)), petit, gris, () => ChangeVolume(VolumeStep));

        // només amb comandament
        helpText = EndScreenUI.CreateText(p, "Ajuda", "", 28f, new Vector2(0.5f, 0.5f), new Vector2(1100f, 60f), new Color(0.85f, 0.78f, 0.65f));
        helpText.raycastTarget = false;
        helpText.rectTransform.anchoredPosition = new Vector2(0f, FilaY(3) - 120f);
    }

    static Button Boto(Transform p, string text, Vector2 pos, Vector2 mida, Color color, UnityEngine.Events.UnityAction accio)
    {
        Button b = EndScreenUI.CreateButton(p, text, new Vector2(0.5f, 0.5f), mida, color, accio);
        ((RectTransform)b.transform).anchoredPosition = pos;
        TextMeshProUGUI t = b.GetComponentInChildren<TextMeshProUGUI>();
        t.enableAutoSizing = true; // n'hi ha que s'allarguen
        t.fontSizeMin = 18f;
        t.fontSizeMax = 34f;
        return b;
    }
}
