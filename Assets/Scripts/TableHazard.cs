using UnityEngine;

// LA SALA: 4 taules; si se'n trenca una, torna a sortir als 15 segons
public class TableHazard : MonoBehaviour
{
    private Vector2[] spots;
    private GameObject[] tables;
    private float[] respawnAt;

    void Start()
    {
        Vector2 size = HazardManager.ArenaSize;
        Vector2 c = HazardManager.ArenaCenter;
        float dx = size.x * 0.27f;
        float dy = size.y * 0.22f;

        spots = new Vector2[]
        {
            c + new Vector2(-dx, -dy), c + new Vector2(dx, -dy),
            c + new Vector2(-dx, dy),  c + new Vector2(dx, dy)
        };

        tables = new GameObject[spots.Length];
        respawnAt = new float[spots.Length];

        for (int i = 0; i < spots.Length; i++) tables[i] = BuildTable(spots[i]);
    }

    void Update()
    {
        for (int i = 0; i < spots.Length; i++)
        {
            if (tables[i] != null)
            {
                respawnAt[i] = 0f;
                continue;
            }

            if (respawnAt[i] == 0f) respawnAt[i] = Time.time + 15f;
            else if (Time.time >= respawnAt[i] && !HazardManager.Paused)
            {
                // si hi ha algú just on ha de sortir, no l'encaixem dins la taula: ho tornem a provar d'aquí a un moment
                if (!SpotFree(spots[i])) { respawnAt[i] = Time.time + 1f; continue; }
                tables[i] = BuildTable(spots[i]);
                respawnAt[i] = 0f;
            }
        }
    }

    static readonly System.Collections.Generic.List<Collider2D> hits = new System.Collections.Generic.List<Collider2D>();
    static ContactFilter2D anything;
    static bool filterReady;

    // el lloc de la taula (amb una mica de marge) no té cap client ni el xef a sobre
    static bool SpotFree(Vector2 pos)
    {
        if (!filterReady) { anything = new ContactFilter2D(); anything.NoFilter(); filterReady = true; }
        hits.Clear();
        Physics2D.OverlapBox(pos, Table.UprightSize + Vector2.one * 0.6f, 0f, anything, hits);
        bool free = true;
        foreach (Collider2D h in hits)
        {
            if (h == null) continue;
            if (h.GetComponentInParent<Enemy>() != null || h.GetComponentInParent<PlayerHealth>() != null) { free = false; break; }
        }
        hits.Clear();
        return free;
    }

    GameObject BuildTable(Vector2 pos)
    {
        GameObject go = new GameObject("Taula");
        go.transform.SetParent(transform, false);
        go.transform.position = pos;

        // el col·lisionador fa la mida de la taula (2,4 x 1,2); el dibuix i l'ombra són fills
        BoxCollider2D col = go.AddComponent<BoxCollider2D>();
        col.size = Table.UprightSize;

        Table.AddVisual(go.transform, PropArt.TableUpright(), Table.UprightSize);

        go.AddComponent<Table>();
        NetWorld.TrackProp(go); // en línia: els clients la veuen i la poden bolcar
        return go;
    }
}
