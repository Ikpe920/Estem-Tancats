using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Mirror;

// els dibuixos dels plats que els altres ordinadors també han de veure
public enum DishFx : byte
{
    Fuet,     // vec = centre del cop respecte al xef, a = amplada, b = alçada
    Sopa,     // a = radi, b = segons
    Pastis,   // a = radi
    Bomba,    // extra 0 = es deixa a terra, 1 = ha esclatat (l'explosió va a part)
    FocDash,  // a = radi
    Gel,      // a = radi, b = segons
    Cava,     // a = radi
    Flames,   // vec = direcció * abast, a = mig angle, b = quantitat
    Olives,   // a = quantes, b = radi, vec = (graus per segon, angle) / 100
}

// =====================================================================
//  ELS PLATS EN LÍNIA: cada ordinador ensenya als altres els plats del seu xef
// =====================================================================
// El mal el fa sempre l'ordinador de qui té el plat; aquí només hi ha el dibuix.
// Viatja com un efecte més (NetFxKind.Dish), en un sol missatge per cop. El que surt del xef es dibuixa
// on es veu el xef en aquella pantalla (que va una mica endarrerit), no on era a la del seu ordinador.
public static class NetDish
{
    static NetDishRunner runner;

    public static void Send(DishFx fx, Component owner, Vector2 pos, Vector2 vec = default, float a = 0f, float b = 0f, byte extra = 0)
    {
        if (!NetGame.Active) return;
        NetworkIdentity ni = owner != null ? owner.GetComponentInParent<NetworkIdentity>() : null;
        NetFx.Send(NetFxKind.Dish, pos, vec, a, b, new Color32((byte)fx, extra, 0, 255), null, ni != null ? ni.netId : 0);
    }

    // des de NetFx.Apply
    public static void Play(NetFxMsg m)
    {
        NetworkIdentity ni = null;
        if (m.netId != 0)
        {
            if (NetworkServer.active) NetworkServer.spawned.TryGetValue(m.netId, out ni);
            else NetworkClient.spawned.TryGetValue(m.netId, out ni);
        }
        Transform chef = ni != null ? ni.transform : null;
        Vector2 at = chef != null ? (Vector2)chef.position : m.pos;
        if (runner == null) runner = new GameObject("PlatsEnLinia").AddComponent<NetDishRunner>();
        switch ((DishFx)m.color.r)
        {
            case DishFx.Fuet:
                runner.StartCoroutine(FuetWhip.Show(chef != null ? at + m.vec : m.pos, m.a, m.b, m.vec.x < 0f ? -1f : 1f));
                break;
            case DishFx.Sopa: runner.StartCoroutine(runner.Sopa(m.pos, m.a, Mathf.Min(m.b, 8f))); break;
            case DishFx.Pastis: runner.StartCoroutine(PieRain.Fall(m.pos, m.a, runner)); break;
            case DishFx.Bomba:
                if (m.color.g == 0) runner.Bomba(m.pos);
                else runner.TreuBomba(m.pos);
                break;
            case DishFx.FocDash: runner.StartCoroutine(runner.FocDash(m.pos, m.a)); break;
            case DishFx.Gel: FrostZone.Spawn(m.pos, m.a, 1f, Mathf.Min(m.b, 8f), true); break;
            case DishFx.Cava: CavaPop.Show(at, m.a); break;
            case DishFx.Flames: runner.StartCoroutine(runner.Flames(chef, m.pos, m.vec, m.a, m.b)); break;
            case DishFx.Olives:
                if (chef == null) break;
                if (!chef.TryGetComponent(out NetOlives o)) o = chef.gameObject.AddComponent<NetOlives>();
                o.Set(Mathf.RoundToInt(m.a), m.b, m.vec.x * 100f, m.vec.y * 100f);
                break;
        }
    }
}

// fa els dibuixos que duren una estona (se'n va amb l'escena)
public class NetDishRunner : MonoBehaviour
{
    const int MaxBombes = 40;
    class Bomb { public SpriteRenderer sr; public Vector2 pos; public float born; }
    readonly List<Bomb> bombes = new List<Bomb>();

    void Update()
    {
        for (int i = bombes.Count - 1; i >= 0; i--)
        {
            Bomb b = bombes[i];
            float t = Time.time - b.born;
            // si l'avís que ha esclatat no arriba, se'n va sola
            if (b.sr == null || t > BombDropper.Fuse + 1f) { Treu(i); continue; }
            if (t > 0.6f) BombDropper.Blink(b.sr, b.pos);
        }
    }

    public void Bomba(Vector2 pos)
    {
        if (bombes.Count >= MaxBombes) Treu(0);
        bombes.Add(new Bomb { sr = BombDropper.Draw(pos), pos = pos, born = Time.time });
    }

    public void TreuBomba(Vector2 pos)
    {
        for (int i = 0; i < bombes.Count; i++)
            if ((bombes[i].pos - pos).sqrMagnitude < 0.01f) { Treu(i); return; }
    }

    void Treu(int i)
    {
        if (bombes[i].sr != null) Destroy(bombes[i].sr.gameObject);
        bombes.RemoveAt(i);
    }

    public IEnumerator Sopa(Vector2 pos, float radius, float life)
    {
        SpriteRenderer sr = SoupTrail.Draw(pos, radius);
        for (float t = 0f; t < life; t += 0.5f)
        {
            SoupTrail.Animate(sr, pos, radius, t, life);
            yield return new WaitForSeconds(0.5f);
        }
        if (sr != null) Destroy(sr.gameObject);
    }

    public IEnumerator FocDash(Vector2 pos, float radius)
    {
        SpriteRenderer sr = DashFireTrail.Draw(pos, radius);
        for (float t = 0f; t < 1.5f; t += 0.3f)
        {
            DashFireTrail.Animate(sr, pos, radius, t);
            yield return new WaitForSeconds(0.3f);
        }
        if (sr != null) Destroy(sr.gameObject);
    }

    // el raig segueix el xef fins que arriba l'avís següent
    public IEnumerator Flames(Transform chef, Vector2 pos, Vector2 vec, float half, float amount)
    {
        for (float t = 0f; t < Flamethrower.NetEvery; t += Time.deltaTime)
        {
            using (NetFx.LocalOnly())
                Fx.FlameJet(chef != null ? (Vector2)chef.position : pos, vec.normalized, vec.magnitude, half, amount);
            yield return null;
        }
    }
}

// les olives que giren al voltant del xef d'un altre ordinador (s'esborren si deixen d'arribar avisos)
public class NetOlives : MonoBehaviour
{
    const int Max = 24;
    readonly List<Transform> olives = new List<Transform>();
    float radius, speed, angle, until;

    public void Set(int count, float r, float degreesPerSecond, float angleNow)
    {
        radius = r;
        speed = degreesPerSecond;
        angle = angleNow;
        until = Time.unscaledTime + OrbitingOlives.NetEvery * 3f;
        count = Mathf.Clamp(count, 0, Max);
        while (olives.Count < count) olives.Add(OrbitingOlives.Draw(transform));
        while (olives.Count > count) Treu();
    }

    void Treu()
    {
        Transform o = olives[olives.Count - 1];
        olives.RemoveAt(olives.Count - 1);
        if (o != null) Destroy(o.gameObject);
    }

    // després que la xarxa hagi mogut el xef
    void LateUpdate()
    {
        if (Time.unscaledTime > until) while (olives.Count > 0) Treu();
        angle += speed * Time.deltaTime;
        OrbitingOlives.Place(olives, transform.position, angle, radius);
    }

    void OnDestroy() { while (olives.Count > 0) Treu(); }
}
