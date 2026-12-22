using UnityEngine;
using UnityEngine.SceneManagement;

// pantalla de victòria: has sobreviscut a totes les onades
public class Win : MonoBehaviour
{
    System.Collections.IEnumerator Start()
    {
        Time.timeScale = 1f;

        Canvas canvas = EndScreenUI.SceneCanvas(); // el de l'escena, no el del filtre ni el del cercle
        if (canvas == null) yield break;

        // l'escena final: els clients surten, el xef gira el cartell a TANCAT... (es pot saltar)
        yield return WinCutscene.Play(canvas);

        // títol, retrat del xef, estadístiques que compten cap amunt i confeti
        EndScreenFx.Build(canvas, true);

        // el cartell de pel·lícula muda del final
        Intertitle.ShowAsync(BossRush.Active ? "I el xef es va acabar el menú.\nFins a l'últim plat." : Intertitle.WinText(), true, 2.4f);

        // els botons per continuar
        // (en línia: l'amfitrió torna a jugar amb tothom i els clients l'esperen; vegeu EndScreenOnline)
        EndScreenUI.CreateEndButtons(canvas, Restart, Menu);
    }

    public void Restart()
    {
        RunStats.Reset();
        if (BossRush.Active) BossRush.Begin(); // torna a començar els caps seguits
        Iris.LoadScene(SceneNames.Game);
    }

    public void Menu()
    {
        Iris.LoadScene(SceneNames.MainMenu);
    }
}
