using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class WindHazard : MonoBehaviour
{
    public float force = 3.2f;       // velocitat extra que t'empeny
    public float warningTime = 1.5f; // només es veuen les línies de vent
    public float gustTime = 3.5f;    // la ràfega empeny de debò

    private Camera cam;
    private float nextStreak;
    // en línia, al client: només les ratlles, segons l'empenta que l'amfitrió posa al jugador d'aquí
    [System.NonSerialized] public bool visualOnly;

    private static readonly Vector2[] Directions = { Vector2.left, Vector2.right, Vector2.up, Vector2.down };

    IEnumerator Start()
    {
        cam = Camera.main;
        if (visualOnly) yield break;

        yield return new WaitForSeconds(4f);

        while (true)
        {
            while (HazardManager.Paused) yield return null; // una prova d'un cap: espera
            Vector2 dir = Directions[Random.Range(0, Directions.Length)];

            // 1. avís
            float t = 0f;
            while (t < warningTime)
            {
                t += Time.deltaTime;
                Streaks(dir, 0.12f);
                yield return null;
            }

            // 2. ràfega
            t = 0f;
            while (t < gustTime)
            {
                t += Time.deltaTime;
                float ramp = Mathf.Clamp01(t / 0.5f) * Mathf.Clamp01((gustTime - t) / 0.5f);
                if (HazardManager.Paused) break; // la ràfega para de cop
                Push(dir * force * ramp);
                Streaks(dir, 0.08f); // prou ratlles sense omplir l'escena d'objectes
                yield return null;
            }

            Push(Vector2.zero);

            yield return new WaitForSeconds(Random.Range(5f, 9f));
        }
    }

    void Update()
    {
        if (!visualOnly) return;
        PlayerMovement pm = PlayerRef.Movement;
        if (pm != null && pm.externalPush.sqrMagnitude > 0.25f) Streaks(pm.externalPush.normalized, 0.08f);
    }

    void Streaks(Vector2 dir, float interval)
    {
        if (cam == null || Time.time < nextStreak) return;
        nextStreak = Time.time + interval;

        float hh = cam.orthographicSize;
        float hw = hh * cam.aspect;
        bool horizontal = Mathf.Abs(dir.x) > 0.5f;
        float reach = horizontal ? hw : hh;
        float span = horizontal ? hh : hw;
        Vector2 perp = new Vector2(-dir.y, dir.x);

        Vector2 pos = (Vector2)cam.transform.position - dir * (reach + 1f) + perp * Random.Range(-span, span);

        GameObject go = new GameObject("Vent");
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        go.transform.localScale = new Vector3(Random.Range(1f, 2.2f), 0.05f, 1f);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = HazardFx.Square();
        sr.color = new Color(1f, 1f, 1f, 0.3f);
        sr.sortingOrder = 50;

        WindStreak s = go.AddComponent<WindStreak>();
        s.velocity = dir * 22f;
        s.life = (reach * 2f + 3f) / 22f;
    }

    // cooperatiu: el vent empeny tots els jugadors drets (un de caigut no es mou: s'ha de poder reviure)
    static void Push(Vector2 push)
    {
        IReadOnlyList<PlayerHealth> all = PlayerRef.All;
        for (int i = 0; i < all.Count; i++)
        {
            PlayerHealth ph = all[i];
            if (ph == null) continue;
            PlayerMovement pm = ph.GetComponent<PlayerMovement>();
            if (pm != null) pm.externalPush = ph.IsDown ? Vector2.zero : push;
        }
    }

    void OnDestroy()
    {
        if (visualOnly) return;
        Push(Vector2.zero);
    }
}
