using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    // "Jugar" obre la tria de mode: El Servei (la partida normal) o el Menú Degustació (els 8 caps)
    public void Play()
    {
        Time.timeScale = 1f;
        // ni tampoc si hi ha Opcions, Rebost o Receptari oberts a sobre
        if (ChefSelectScreen.IsOpen || ModeSelectScreen.IsOpen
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
        ChefSelectScreen.Open(() => Iris.LoadScene(SceneNames.Story), BackToModes);
    }

    // el repte del dia: 15 onades amb la regla d'avui (sense la història)
    public void PlayDaily()
    {
        Time.timeScale = 1f;
        if (ChefSelectScreen.IsOpen) return;
        BossRush.Active = false;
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