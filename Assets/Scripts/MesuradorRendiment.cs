using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// =====================================================================
//  MESURADOR DE RENDIMENT (opció del mòbil, apagat de sèrie)
// =====================================================================
// Un requadre petit a baix, al mig, mentre es juga: els fotogrames per segon d'ara, el temps mitjà i el pitjor
// dels últims 5 segons, i quants clients hi ha. També funciona a la build final (no cal cap cable).
// Només refà el text dos cops per segon i no crea memòria a cada fotograma. No rep tocs.
public class MesuradorRendiment : MonoBehaviour
{
    const float Tram = 0.5f; // es compta per trams de mig segon...
    const int Trams = 10;    // ...i se'n guarden 10 (5 segons)

    static MesuradorRendiment instancia;

    private GameObject arrel;
    private TextMeshProUGUI text;
    private bool escenaJoc;
    private readonly int[] fotogrames = new int[Trams];
    private readonly float[] temps = new float[Trams], pitjor = new float[Trams];
    private int tram;

    public static bool Opcio
    {
        get { return PlayerPrefs.GetInt("mobil_mesurador", 0) == 1; }
        set
        {
            PlayerPrefs.SetInt("mobil_mesurador", value ? 1 : 0);
            PlayerPrefs.Save();
            Sincronitza();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instancia = null; }

    // crea o treu el mesurador (en arrencar, en canviar l'opció i en canviar el mode de prova)
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    public static void Sincronitza()
    {
        bool cal = Plataforma.Tactil && Opcio;
        if (cal == (instancia != null)) return;
        if (!cal)
        {
            Destroy(instancia.gameObject);
            instancia = null;
            return;
        }
        GameObject go = new GameObject("MesuradorRendiment");
        DontDestroyOnLoad(go);
        instancia = go.AddComponent<MesuradorRendiment>();
    }

    void Awake()
    {
        Construeix();
        escenaJoc = SceneManager.GetActiveScene().name == SceneNames.Game;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instancia == this) instancia = null;
    }

    void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        escenaJoc = s.name == SceneNames.Game;
        arrel.SetActive(false); // que la càrrega de l'escena no compti
    }

    void Construeix()
    {
        arrel = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler)); // sense GraphicRaycaster: no tapa res
        arrel.transform.SetParent(transform, false);
        Canvas canvas = arrel.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 95; // per sobre dels controls, per sota dels plats, el tutorial i la pausa
        CanvasScaler scaler = arrel.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        // 500 d'ample: hi cap entre els controls encara que siguin grans i la pantalla sigui 4:3
        Vector2 baix = new Vector2(0.5f, 0f);
        RectTransform fons = MenuScreens.Rect(ZonaSegura.Dins(arrel.transform), "Fons", baix, baix, new Vector2(-250f, 8f), new Vector2(250f, 78f));
        Image img = fons.gameObject.AddComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0.6f);
        img.raycastTarget = false;
        text = MenuScreens.Text(fons, "", 26f, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(484f, 66f), Color.white, false);
        text.enableAutoSizing = false;
        text.fontSize = 25f;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        arrel.SetActive(false);
    }

    void Update()
    {
        // només mentre es juga: als menús taparia el botó de tornar
        bool on = escenaJoc && Time.timeScale > 0f && !PauseMenu.IsOpen && GamepadInput.CustomScreens == 0
            && !BoonManager.AnyOffering && !Iris.Busy;
        if (on != arrel.activeSelf)
        {
            arrel.SetActive(on);
            if (on) Buida();
            return; // aquest fotograma encara és del menú
        }
        if (!on) return;

        float dt = Time.unscaledDeltaTime;
        fotogrames[tram]++;
        temps[tram] += dt;
        if (dt > pitjor[tram]) pitjor[tram] = dt;
        if (temps[tram] < Tram) return;

        int n = 0;
        float total = 0f, max = 0f;
        for (int i = 0; i < Trams; i++)
        {
            n += fotogrames[i];
            total += temps[i];
            if (pitjor[i] > max) max = pitjor[i];
        }
        // SetText amb números no crea cadenes noves
        text.SetText("{0} fps · {1} clients\nmitjana {2:1} ms · pitjor {3:1} ms",
            Mathf.Round(fotogrames[tram] / temps[tram]), Enemy.Alive, total / n * 1000f, max * 1000f);

        tram = (tram + 1) % Trams;
        fotogrames[tram] = 0;
        temps[tram] = pitjor[tram] = 0f;
    }

    void Buida()
    {
        System.Array.Clear(fotogrames, 0, Trams);
        System.Array.Clear(temps, 0, Trams);
        System.Array.Clear(pitjor, 0, Trams);
        tram = 0;
        text.SetText("...");
    }
}
