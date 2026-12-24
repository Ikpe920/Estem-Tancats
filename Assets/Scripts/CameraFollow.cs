using UnityEngine;
using System.Collections;

public class CameraFollow : MonoBehaviour
{
    public static CameraFollow Instance { get; set; }

    public Transform target;
    public float smooth = 10f;

    private Vector3 shakeOffset = Vector3.zero;
    private Coroutine shakeRoutine;
    private float shakeMag, shakeStart, shakeDur; // la sacsejada en curs (per no tallar-la amb una de més fluixa)
    private float baseZ;
    private Camera cam;

    [Header("Límits")]
    public bool clampToArena = true; // la càmera no surt de la sala (no es veu el buit de fora)

    [Header("Cooperatiu")]
    public float coopMaxZoom = 1.45f;  // com a molt, la vista es fa aquestes vegades més gran per veure tothom
    public float coopMargin = 2.2f;    // marge (unitats) al voltant dels jugadors
    public float zoomSmooth = 3f;      // com de pressa s'obre i es tanca la vista
    private float sceneSize;           // la mida de la vista de l'escena (la de l'ordinador)
    private float baseSize;            // la d'una partida sola: al mòbil, més tancada (Plataforma.Vista)

    void Awake()
    {
        Instance = this;
        baseZ = transform.position.z;
        cam = GetComponent<Camera>();
        if (cam != null)
        {
            sceneSize = cam.orthographicSize;
            cam.orthographicSize = baseSize = sceneSize * Plataforma.Vista;
        }
    }

    void Start()
    {
        // en començar, la càmera ja està sobre el jugador (sense lliscament inicial)
        if (target != null)
            transform.position = ClampToArena(new Vector3(target.position.x, target.position.y, transform.position.z));
    }

    public void Shake(float duration, float magnitude)
    {
        if (duration <= 0f || magnitude <= 0f) return;
        if (shakeRoutine != null)
        {
            // una sacsejada fluixa (un cop normal) no talla una de forta que encara dura (matar un cap)
            float remaining = shakeMag * (1f - Mathf.Clamp01((Time.unscaledTime - shakeStart) / shakeDur));
            if (magnitude < remaining) return;
            StopCoroutine(shakeRoutine);
        }
        shakeMag = magnitude;
        shakeStart = Time.unscaledTime;
        shakeDur = duration;
        shakeRoutine = StartCoroutine(DoShake(duration, magnitude));
    }

    private IEnumerator DoShake(float duration, float magnitude)
    {
        float elapsed = 0f;
        Vector3 startOffset = shakeOffset;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float damper = 1f - Mathf.Clamp01(elapsed / duration);
            float x = Random.Range(-1f, 1f) * magnitude * damper;
            float y = Random.Range(-1f, 1f) * magnitude * damper;
            shakeOffset = new Vector3(x, y, 0f);
            yield return null;
        }
        shakeOffset = Vector3.zero;
        shakeRoutine = null;
    }

    void LateUpdate()
    {
        if (target == null) return;
        if (baseZ == 0f) baseZ = transform.position.z;

        // una partida sola: segueix el jugador, com sempre; en cooperatiu, el centre dels que estan drets
        Vector2 focus = target.position;
        bool coop = PlayerRef.IsCoop && !NetGame.Active; // en línia, cada ordinador segueix el seu xef
        if (coop)
        {
            if (PlayerHealth.IsDying && PlayerHealth.DyingPlayer != null) focus = PlayerHealth.DyingPlayer.transform.position; // el que cau l'últim
            else focus = PlayerRef.Center();
        }
        UpdateZoom(coop);

        Vector3 desired = ClampToArena(new Vector3(focus.x, focus.y, baseZ));
        Vector3 currentNoShake = transform.position - shakeOffset;
        Vector3 basePos = Vector3.Lerp(currentNoShake, desired, 1f - Mathf.Exp(-smooth * Time.deltaTime)); // igual a qualsevol fps
        transform.position = new Vector3(basePos.x + shakeOffset.x, basePos.y + shakeOffset.y, baseZ);
    }

    // cooperatiu: obre la vista just el que cal perquè tots els jugadors drets hi càpiguen (amb marge)
    void UpdateZoom(bool coop)
    {
        if (cam == null || !cam.orthographic || sceneSize <= 0f) return;
        baseSize = sceneSize * Plataforma.Vista; // es pot canviar a Opcions a mitja partida
        if (coop && PlayerHealth.IsDying) return; // durant la caiguda final la vista no canvia
        float want = baseSize;
        if (coop)
        {
            bool any = false;
            Vector2 min = Vector2.zero, max = Vector2.zero;
            foreach (PlayerHealth p in PlayerRef.All)
            {
                if (p == null || p.IsDown) continue;
                Vector2 q = p.transform.position;
                if (!any) { min = max = q; any = true; }
                else { min = Vector2.Min(min, q); max = Vector2.Max(max, q); }
            }
            if (any)
            {
                float needH = (max.y - min.y) * 0.5f + coopMargin;
                float needW = ((max.x - min.x) * 0.5f + coopMargin) / Mathf.Max(0.1f, cam.aspect);
                want = Mathf.Clamp(Mathf.Max(needH, needW), baseSize, sceneSize * coopMaxZoom);
            }
        }
        else if (Mathf.Approximately(cam.orthographicSize, baseSize)) return; // una partida sola: no es toca res

        float size = Mathf.Lerp(cam.orthographicSize, want, 1f - Mathf.Exp(-zoomSmooth * Time.deltaTime));
        if (Mathf.Abs(size - want) < 0.002f) size = want;
        cam.orthographicSize = size;
    }

    // manté la vista dins de la sala (fins a la vora de fora de les parets)
    Vector3 ClampToArena(Vector3 p)
    {
        if (!clampToArena || cam == null || !cam.orthographic) return p;
        ArenaWalls a = ArenaWalls.Instance;
        if (a == null) return p;

        Vector2 half = a.size * 0.5f + Vector2.one * a.thickness;
        float viewH = cam.orthographicSize;
        float viewW = viewH * cam.aspect;
        Vector2 center = a.transform.position;

        // si la sala fos més petita que la vista, la càmera es queda al centre
        float rangeX = Mathf.Max(0f, half.x - viewW);
        float rangeY = Mathf.Max(0f, half.y - viewH);

        p.x = Mathf.Clamp(p.x, center.x - rangeX, center.x + rangeX);
        p.y = Mathf.Clamp(p.y, center.y - rangeY, center.y + rangeY);
        return p;
    }
}