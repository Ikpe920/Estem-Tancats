using System.Collections;
using UnityEngine;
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

    // un rètol a dalt de la pantalla durant uns segons
    IEnumerator ShowNotice(string msg)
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
        UIStyle.Panel(go.transform, "Fons", at, at, new Vector2(-600f, -55f), new Vector2(600f, 55f));
        TextMeshProUGUI t = EndScreenUI.CreateText(go.transform, "Avis", msg, 34f, at, new Vector2(1140f, 100f), Color.white, true);
        t.raycastTarget = false;
        UIStyle.Outline(t, 0.2f);

        float end = Time.unscaledTime + 4f;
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
        if (ChefSelectScreen.IsOpen || ModeSelectScreen.IsOpen || NetLobbyScreen.IsOpen || CoopLobbyScreen.IsOpen
            || OptionsScreen.IsOpen || RebostScreen.IsOpen || CodexScreen.IsOpen) return;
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

    // en línia: primer es tria el xef, i després la sala d'espera (crear o unir-se a una partida)
    public void PlayOnline()
    {
        Time.timeScale = 1f;
        if (ChefSelectScreen.IsOpen || NetLobbyScreen.IsOpen) return;
        BossRush.Active = false;
        DailyChallenge.Active = false;
        CoopLocal.ClearLobby();
        ChefSelectScreen.Open(() =>
        {
            RunStats.Reset();
            if (this != null) NetLobbyScreen.Open(this);
        }, BackToModes);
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