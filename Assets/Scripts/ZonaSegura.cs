using UnityEngine;

// =====================================================================
//  LA ZONA SEGURA DE LA PANTALLA (mòbil)
// =====================================================================
// La part de la pantalla sense la càmera, les cantonades rodones ni la barra de gestos (Screen.safeArea).
// Els fons van directament al canvas (han de tapar-ho tot); els textos i els botons, dins de ZonaSegura.Dins(canvas).
// A l'ordinador no fa res: Dins torna el mateix canvas.
public class ZonaSegura : MonoBehaviour
{
    private RectTransform rt;
    private Rect vista;
    private int ample, alt;

    public static RectTransform Dins(Transform canvas)
    {
        if (!Plataforma.Tactil) return (RectTransform)canvas;
        GameObject go = new GameObject("ZonaSegura", typeof(RectTransform));
        go.transform.SetParent(canvas, false);
        ZonaSegura z = go.AddComponent<ZonaSegura>();
        z.Ajusta();
        return z.rt;
    }

    void Update()
    {
        // el mòbil es pot girar del revés, i la càmera canvia de costat
        if (Screen.width != ample || Screen.height != alt || Screen.safeArea != vista) Ajusta();
    }

    void Ajusta()
    {
        if (rt == null) rt = (RectTransform)transform;
        ample = Screen.width;
        alt = Screen.height;
        vista = Screen.safeArea;
        if (ample <= 0 || alt <= 0) return;
        rt.anchorMin = new Vector2(vista.xMin / ample, vista.yMin / alt);
        rt.anchorMax = new Vector2(vista.xMax / ample, vista.yMax / alt);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
