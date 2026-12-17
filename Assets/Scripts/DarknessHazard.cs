using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  LA TEULADA: foscor amb un cercle de llum al voltant del xef
// =====================================================================

public class DarknessHazard : MonoBehaviour
{
    private static DarknessHazard instance;

    public float lightRadius = 6f;  // com de gran és el cercle de llum
    public float darkness = 0.82f;  // 0 = res de foscor, 1 = negre total

    private SpriteRenderer overlay;
    private float level = 1f;
    private float lightScale = 1f; // cooperatiu: el cercle s'eixampla perquè hi càpiguen tots els jugadors
    private float flashUntil;

    // el llamp il·lumina l'escena un instant
    public static void Flash()
    {
        if (instance != null) instance.flashUntil = Time.time + 0.2f;
    }

    void Awake()
    {
        instance = this;
    }

    void Start()
    {
        int size = 512;
        float worldSize = 70f; // unitats que cobreix la capa

        GameObject go = new GameObject("Foscor");
        go.transform.SetParent(transform, false);
        overlay = go.AddComponent<SpriteRenderer>();
        overlay.sprite = DarkSprite(lightRadius, darkness, size, worldSize);
        overlay.sortingOrder = 90; // per sobre de tot el món, per sota de la interfície
    }

    // la textura de la foscor es fa un sol cop per a cada mida de llum (fer-la costa: 512x512 píxels)
    static readonly System.Collections.Generic.Dictionary<Vector2, Sprite> cache = new System.Collections.Generic.Dictionary<Vector2, Sprite>();

    static Sprite DarkSprite(float lightRadius, float darkness, int size, float worldSize)
    {
        Vector2 key = new Vector2(lightRadius, darkness);
        Sprite cached;
        if (cache.TryGetValue(key, out cached) && cached != null) return cached;

        float unitsPerPixel = worldSize / size;

        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;

        Color32[] px = new Color32[size * size];
        Vector2 center = new Vector2(size / 2f, size / 2f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center) * unitsPerPixel;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(lightRadius * 0.45f, lightRadius, dist));
                px[y * size + x] = new Color32(4, 6, 18, (byte)(a * darkness * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();

        Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size / worldSize);
        cache[key] = sp;
        return sp;
    }

    void LateUpdate()
    {
        if (overlay == null) return;

        // la llum va al centre dels jugadors drets (en solitari, el xef de sempre). En cooperatiu, la pantalla
        // és una per a tots: el cercle creix fins que tothom queda dins de la zona ben il·luminada
        if (PlayerRef.Count > 0)
        {
            Vector2 c = PlayerRef.Center();
            overlay.transform.position = new Vector3(c.x, c.y, 0f);
            float want = 1f;
            if (PlayerRef.IsCoop)
            {
                float far = 0f;
                IReadOnlyList<PlayerHealth> all = PlayerRef.All;
                for (int i = 0; i < all.Count; i++)
                    if (all[i] != null && !all[i].IsDown) far = Mathf.Max(far, Vector2.Distance(all[i].transform.position, c));
                float inner = lightRadius * 0.5f; // fins aquí la llum és plena
                want = Mathf.Max(1f, (far + inner) / inner);
            }
            lightScale = Mathf.MoveTowards(lightScale, want, 2f * Time.unscaledDeltaTime);
            overlay.transform.localScale = new Vector3(lightScale, lightScale, 1f);
        }

        float target = Time.time < flashUntil ? 0.15f : 1f;
        level = Mathf.MoveTowards(level, target, 8f * Time.unscaledDeltaTime);
        overlay.color = new Color(1f, 1f, 1f, level);
    }
}
