using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Número de dany que surt del client en rebre un cop.
// Blanc i petit als cops normals; groc, gran i amb "!" als crítics.
public class DamageNumber : MonoBehaviour
{
    // posa-ho a false si només vols veure els números dels crítics
    public static bool showNormalHits = true;

    static readonly Color NormalColor = new Color(1f, 0.97f, 0.9f, 1f);
    static readonly Color CritColor = new Color(1f, 0.85f, 0.15f, 1f);

    // els números es reaprofiten: crear un text de TextMeshPro a cada cop és car
    static readonly Stack<DamageNumber> pool = new Stack<DamageNumber>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetPool() { pool.Clear(); recent.Clear(); actius = 0; }

    // al mòbil, un topall de números alhora a la pantalla (els crítics en tenen més)
    const int MaxMobil = 24, MaxMobilCrit = 40;
    static int actius;
    void OnEnable() { actius++; }
    void OnDisable() { actius--; }

    private TextMeshPro tmp;
    private Vector3 start;
    private float born;
    private float life;
    private float rise;
    private bool crit;
    private Color color;

    // els números normals que acaben de sortir (per ajuntar-hi els cops seguits al mateix client)
    static readonly List<DamageNumber> recent = new List<DamageNumber>();
    private int value;

    public static void Spawn(Vector2 pos, int amount, bool isCrit)
    {
        if (amount <= 0) return;
        if (NetFx.Relaying) NetFx.Send(NetFxKind.DamageNumber, pos, default, amount, isCrit ? 1f : 0f);
        if (!isCrit && !showNormalHits) return;

        // un cop normal a tocar d'un número que acaba de sortir: se suma a aquell ("+48" en lloc de deu números)
        if (!isCrit)
        {
            for (int i = recent.Count - 1; i >= 0; i--)
            {
                DamageNumber r = recent[i];
                if (r == null || !r.gameObject.activeSelf || r.crit || Time.time - r.born > 0.4f) { recent.RemoveAt(i); continue; } // un reaprofitat com a crític ja no hi suma
                if (((Vector2)r.start - pos).sqrMagnitude > 0.8f * 0.8f) continue;
                r.value += amount;
                r.tmp.SetText("{0}", r.value); // sense crear cadenes noves
                r.tmp.fontSize = Mathf.Min(5.5f, 3.2f + r.value * 0.04f) * Accessibility.TextMul; // creix una mica
                r.born = Time.time;
                return;
            }
        }

        if (Plataforma.Mobil && actius >= (isCrit ? MaxMobilCrit : MaxMobil)) return;

        // una mica d'atzar perquè els números d'una explosió no es tapin entre ells
        Vector2 p = pos + new Vector2(Random.Range(-0.35f, 0.35f), Random.Range(0f, 0.25f));

        DamageNumber dn = Take();
        dn.transform.position = p;
        dn.transform.localScale = Vector3.one;

        TextMeshPro t = dn.tmp;
        if (isCrit) t.SetText("{0}!", amount);
        else t.SetText("{0}", amount);
        t.fontSize = (isCrit ? 6f : 3.2f) * Accessibility.TextMul;
        t.color = isCrit ? CritColor : NormalColor;
        t.outlineWidth = isCrit ? 0.3f : 0.25f;

        dn.start = p;
        dn.value = amount;
        if (!isCrit) recent.Add(dn);
        dn.born = Time.time;
        dn.crit = isCrit;
        dn.life = isCrit ? 0.85f : 0.55f;
        dn.rise = isCrit ? 1.8f : 1.2f;
        dn.color = isCrit ? CritColor : NormalColor;
        dn.gameObject.SetActive(true);
    }

    // un número de la reserva, o un de nou si no n'hi ha cap de lliure
    static DamageNumber Take()
    {
        while (pool.Count > 0)
        {
            DamageNumber free = pool.Pop();
            if (free != null) return free; // els de l'escena anterior ja no existeixen
        }

        GameObject go = new GameObject("Dany");

        TextMeshPro t = go.AddComponent<TextMeshPro>();
        if (TMP_Settings.defaultFontAsset != null) t.font = TMP_Settings.defaultFontAsset;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.outlineColor = new Color32(45, 26, 30, 255);
        t.sortingOrder = 61;
        t.rectTransform.sizeDelta = new Vector2(4f, 1f);
        t.textWrappingMode = TextWrappingModes.NoWrap;

        DamageNumber dn = go.AddComponent<DamageNumber>();
        dn.tmp = t;
        return dn;
    }

    void Release()
    {
        gameObject.SetActive(false);
        recent.Remove(this); // que un número ja retirat no rebi més cops
        pool.Push(this);
    }

    void Update()
    {
        float k = (Time.time - born) / life;
        if (k >= 1f) { Release(); return; }

        // puja ràpid i frena
        float ease = 1f - (1f - k) * (1f - k);
        transform.position = start + Vector3.up * rise * ease;

        // "pop": entra gran i s'encongeix (més als crítics)
        float pop = crit
            ? Mathf.Lerp(1.7f, 1f, Mathf.Clamp01(k / 0.18f))
            : Mathf.Lerp(1.25f, 1f, Mathf.Clamp01(k / 0.12f));
        transform.localScale = Vector3.one * pop;

        // s'esvaeix al final
        float alpha = k < 0.6f ? 1f : 1f - (k - 0.6f) / 0.4f;
        Color c = color;
        c.a = alpha;
        tmp.color = c;
    }
}
