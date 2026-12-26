using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

public class MainMenu : MonoBehaviour
{
    void Start()
    {
        // al menú no hi ha d'haver cap partida en línia oberta (ni el cooperatiu local de l'última partida)
        if (NetGame.Active) NetGame.Leave();
        NetGame.RunEnded = false; // les pantalles finals de la partida següent ja no són en línia (si no se n'obre una altra)
        CoopLocal.ClearLobby();
        // un avís de la xarxa (p. ex. "L'amfitrió ha tancat la partida")
        if (!string.IsNullOrEmpty(NetGame.StatusMessage))
        {
            string msg = NetGame.StatusMessage;
            NetGame.StatusMessage = null;
            StartCoroutine(ShowNotice(msg));
        }
    }

    // ---------- EL BOTÓ DE TORNAR DE L'ANDROID ----------
    // el primer cop avisa i el segon tanca el joc
    const float TempsSortir = 2.5f;
    private float sortirFins = -1f;
    private int frameOcupat; // l'últim fotograma amb una altra pantalla a sobre (el toc que la tanca no compta aquí)

    void Update()
    {
        if (!Plataforma.Tactil || !Plataforma.PotSortir) return;
        if (PantallaOberta || Iris.Busy) { frameOcupat = Time.frameCount; sortirFins = -1f; return; }
        Keyboard kb = Keyboard.current;
        if (kb == null || !kb.escapeKey.wasPressedThisFrame || Time.frameCount - frameOcupat <= 1) return;
        if (Time.unscaledTime < sortirFins) { Quit(); return; }
        sortirFins = Time.unscaledTime + TempsSortir;
        StartCoroutine(ShowNotice("Torna enrere un altre cop per sortir del joc", TempsSortir - 0.6f));
    }

    static bool PantallaOberta => ChefSelectScreen.IsOpen || ModeSelectScreen.IsOpen || NetLobbyScreen.IsOpen || CoopLobbyScreen.IsOpen
        || OptionsScreen.IsOpen || RebostScreen.IsOpen || CodexScreen.IsOpen;

    // un rètol a dalt de la pantalla durant uns segons
    IEnumerator ShowNotice(string msg, float seconds = 4f)
    {
        GameObject go = new GameObject("AvisXarxa", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        Canvas canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 650;
        CanvasScaler scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        CanvasGroup group = go.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        Vector2 at = new Vector2(0.5f, 0.9f);
        Transform zona = ZonaSegura.Dins(go.transform);
        UIStyle.Panel(zona, "Fons", at, at, new Vector2(-600f, -55f), new Vector2(600f, 55f));
        TextMeshProUGUI t = EndScreenUI.CreateText(zona, "Avis", msg, 34f, at, new Vector2(1140f, 100f), Color.white, true);
        t.raycastTarget = false;
        UIStyle.Outline(t, 0.2f);

        float end = Time.unscaledTime + seconds;
        while (Time.unscaledTime < end) yield return null;
        for (float a = 1f; a > 0f; a -= Time.unscaledDeltaTime / 0.6f)
        {
            group.alpha = a;
            yield return null;
        }
        Destroy(go);
    }

    // "Jugar" obre la tria de mode: El Servei (la partida normal) o el Menú Degustació (els 8 caps)
    public void Play()
    {
        Time.timeScale = 1f;
        // ni tampoc si hi ha Opcions, Rebost o Receptari oberts a sobre
        if (PantallaOberta) return;
        ModeSelectScreen.Open(this);
    }

    // El Servei: primer es tria el xef, i després comença la història
    public void PlayNormal()
    {
        Time.timeScale = 1f;
        if (ChefSelectScreen.IsOpen) return;
        BossRush.Active = false;
        DailyChallenge.Active = false;
        CoopLocal.ClearLobby(); // un sol jugador
        ChefSelectScreen.Open(() => Iris.LoadScene(SceneNames.Story), BackToModes);
    }

    // cooperatiu local: primer es tria el xef (els dos xefs són el mateix), i després la sala on s'uneix el J2
    // amb un comandament; des d'allà comença El Servei (la història i la partida)
    public void PlayLocalCoop()
    {
        Time.timeScale = 1f;
        if (ChefSelectScreen.IsOpen || CoopLobbyScreen.IsOpen) return;
        BossRush.Active = false;
        DailyChallenge.Active = false;
        CoopLocal.ClearLobby();
        ChefSelectScreen.Open(() =>
        {
            if (this != null) CoopLobbyScreen.Open(this);
        }, BackToModes);
    }

    // en línia: primer la llista de sales de la xarxa (crear-ne una o entrar-hi); el xef es tria a la sala
    public void PlayOnline()
    {
        Time.timeScale = 1f;
        if (ChefSelectScreen.IsOpen || NetLobbyScreen.IsOpen) return;
        if (Plataforma.Web)
        {
            // un navegador no pot obrir sales ni buscar-ne a la xarxa: falta el servidor que uneixi els jugadors
            StartCoroutine(ShowNotice("El joc en línia encara no funciona a la versió web", 2.5f));
            return;
        }
        BossRush.Active = false;
        DailyChallenge.Active = false;
        CoopLocal.ClearLobby();
        RunStats.Reset();
        NetLobbyScreen.Open(this);
    }

    // el repte del dia: 15 onades amb la regla d'avui (sense la història)
    public void PlayDaily()
    {
        Time.timeScale = 1f;
        if (ChefSelectScreen.IsOpen) return;
        BossRush.Active = false;
        CoopLocal.ClearLobby();
        ChefSelectScreen.Open(() =>
        {
            RunStats.Reset();
            DailyChallenge.Begin();
            Iris.LoadScene(SceneNames.Game);
        }, BackToModes);
    }

    // el Menú Degustació: els 8 caps seguits, contra rellotge (sense història)
    public void PlayBossRush() { PlayBossRush(BossRush.Menu.Classic); }

    public void PlayBossRush(BossRush.Menu m)
    {
        Time.timeScale = 1f;
        if (ChefSelectScreen.IsOpen) return;
        CoopLocal.ClearLobby();
        ChefSelectScreen.Open(() =>
        {
            RunStats.Reset();
            DailyChallenge.Active = false;
            BossRush.Begin(m);
            Iris.LoadScene(SceneNames.Game);
        }, BackToModes);
    }

    // enrere des de la tria de xef: es torna a la tria de mode, no al menú principal
    void BackToModes()
    {
        if (this != null) ModeSelectScreen.Open(this);
    }

    public void Quit()
    {
        Debug.Log("Sortir");
        Application.Quit();
    }
}