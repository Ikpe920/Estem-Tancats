using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// =====================================================================
//  LLISTES QUE ES DESPLACEN AMB EL DIT (mòbil)
// =====================================================================
// LlistaTactil.Crea(marc) converteix un requadre en una llista: el que hi ha dins de Contingut es veu a través
// del marc i es mou arrossegant. Amb comandament, la llista segueix sola el botó seleccionat.
public class LlistaTactil : MonoBehaviour
{
    public RectTransform Contingut { get; private set; }

    private RectTransform marc;
    private ScrollRect scroll;
    private GameObject vist; // l'últim botó que s'ha fet visible
    private readonly Vector3[] cantons = new Vector3[4];

    public static LlistaTactil Crea(RectTransform marc)
    {
        LlistaTactil l = marc.gameObject.AddComponent<LlistaTactil>();
        l.marc = marc;
        marc.gameObject.AddComponent<RectMask2D>();
        marc.gameObject.AddComponent<Image>().color = Color.clear; // també es pot arrossegar pels forats
        l.Contingut = MenuScreens.Rect(marc, "Llista", new Vector2(0f, 1f), Vector2.one, Vector2.zero, Vector2.zero);
        l.Contingut.pivot = new Vector2(0.5f, 1f);

        // la barra del costat només ensenya on som (no es toca)
        RectTransform barra = MenuScreens.Rect(marc.parent, "Barra", new Vector2(marc.anchorMax.x, marc.anchorMin.y), marc.anchorMax, new Vector2(8f, 0f), new Vector2(20f, 0f));
        Image fons = barra.gameObject.AddComponent<Image>();
        fons.color = new Color(1f, 1f, 1f, 0.12f);
        fons.raycastTarget = false;
        Image pom = MenuScreens.Rect(barra, "Pom", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
        pom.color = UIStyle.Gold;
        pom.raycastTarget = false;
        Scrollbar sb = barra.gameObject.AddComponent<Scrollbar>();
        sb.handleRect = pom.rectTransform;
        sb.direction = Scrollbar.Direction.BottomToTop;
        sb.transition = Selectable.Transition.None;
        sb.navigation = new Navigation { mode = Navigation.Mode.None };

        ScrollRect s = l.scroll = marc.gameObject.AddComponent<ScrollRect>();
        s.viewport = marc;
        s.content = l.Contingut;
        s.horizontal = false;
        s.verticalScrollbar = sb;
        s.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        // un dit sempre es mou una mica: amb el marge de sèrie (10 píxels), molts tocs es prendrien per arrossegaments
        if (EventSystem.current != null) EventSystem.current.pixelDragThreshold = Mathf.Max(10, Screen.height / 45);
        return l;
    }

    // l'alçada de tot el contingut; torna a dalt de tot
    public void Alt(float alt)
    {
        scroll.StopMovement();
        Contingut.sizeDelta = new Vector2(0f, alt);
        Contingut.anchoredPosition = Vector2.zero;
    }

    void LateUpdate()
    {
        if (!GamepadInput.UsingGamepad) { vist = null; return; }
        GameObject sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (sel == vist) return;
        vist = sel;
        if (sel == null || !sel.transform.IsChildOf(Contingut)) return;
        ((RectTransform)sel.transform).GetWorldCorners(cantons);
        float perDalt = marc.InverseTransformPoint(cantons[1]).y - marc.rect.yMax;
        float perBaix = marc.rect.yMin - marc.InverseTransformPoint(cantons[0]).y;
        if (perDalt > 0f) Contingut.anchoredPosition -= new Vector2(0f, perDalt);
        else if (perBaix > 0f) Contingut.anchoredPosition += new Vector2(0f, perBaix);
    }
}
