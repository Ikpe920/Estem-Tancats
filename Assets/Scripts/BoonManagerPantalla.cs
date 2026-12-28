using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// =====================================================================
//  LA PANTALLA DELS PLATS (l'altra meitat de BoonManager.cs)
// =====================================================================
// Aquí hi ha només el que es veu i es toca: les cartes, curar-se, canviar les cartes, la barra
// d'experiència i la làmina "ELS TEUS PLATS". Què fa cada plat, quins surten i quan: BoonManager.cs.
public partial class BoonManager
{
    // ---------- TOCAR I MARCAR LES CARTES ----------

    // el primer toc marca la carta (es fa gran i surt "TRIAR"); el segon la tria. Curar-se, igual.
    private bool curarTocat;
    private int cartaTocada = -1; // la que ha marcat el dit (la que marca el comandament no compta)
    bool AmbDit => !IsSecondary && GamepadInput.Mode == GamepadInput.ControlMode.Tactil;

    void TocaCarta(int i, Boon b)
    {
        if (!Plataforma.Tactil || cartaTocada == i) { Choose(b); return; }
        if (!PrimerToc()) return;
        SetPadFocus(i);
        cartaTocada = i;
        if (i < cardFx.Count && cardFx[i] != null) cardFx[i].transform.SetAsLastSibling(); // marcada és més gran: per sobre de les del costat
        if (curarTocat) { curarTocat = false; RefreshHealButton(); }
    }

    void TocaCurar()
    {
        if (!Plataforma.Tactil || curarTocat) { ChooseHeal(); return; }
        if (!PrimerToc()) return;
        SetPadFocus(-1);
        cartaTocada = -1;
        curarTocat = true;
        RefreshHealButton();
    }

    bool PrimerToc()
    {
        if (picking || Time.unscaledTime < offerUnlockAt) return false; // acaben de sortir
        offerUnlockAt = Time.unscaledTime + 0.25f; // un doble toc sense voler no tria res
        AudioManager.Play("ui_click");
        return true;
    }

    // els textos d'ajuda diuen els botons del comandament (el company només en té)
    bool PadUI => IsSecondary || GamepadInput.UsingGamepad;

    void SetPadFocus(int i)
    {
        padFocus = i;
        for (int k = 0; k < cardFx.Count; k++)
            if (cardFx[k] != null) cardFx[k].focused = k == i;
    }

    // els textos d'ajuda diuen les tecles o els botons del comandament, segons amb què es jugui
    void RefreshPadTexts()
    {
        if (AmbDit) SetPadFocus(-1); // el que havia marcat el comandament no compta com a primer toc
        curarTocat = false;
        cartaTocada = -1;
        if (subtitleText != null)
            subtitleText.text = PadUI
                ? "Creueta: triar · " + GamepadInput.South() + ": agafar · " + GamepadInput.West() + ": curar · " + GamepadInput.North() + ": canviar"
                : AmbDit ? "Toca un plat per mirar-lo i torna-hi a tocar per triar-lo"
                : "Clica un plat o prem la seva tecla";
        if (subtitleText != null) subtitleText.text = TablesText() + "  ·  " + subtitleText.text;
        RefreshHealButton();
        RefreshRerollButton();
        if (PadUI && padFocus < 0 && panel != null && panel.activeSelf) SetPadFocus(0);
    }

    void RefreshTakenText()
    {
        // si algú ha cablejat un text a mà, el fem servir com abans
        if (takenText != null)
        {
            string s = "Plats: ";
            bool first = true;
            foreach (Boon b in taken.Keys)
            {
                if (!first) s += " · ";
                s += b.name + (taken[b] > 1 ? " x" + taken[b] : "");
                first = false;
            }
            takenText.text = s;
            return;
        }

        RefreshTakenStrip();
    }

    // ---------- LA INTERFÍCIE (es crea sola si no la cableges) ----------
    //
    // Estil: targetes de carta de restaurant en pixel art. Marc fosc gruixut, paper cru,
    // capçalera de tovalles de quadres amb el plat dibuixat a sobre, i la tecla per triar-lo.
    // Les icones dels plats són a Assets/Resources/Dishes (una per plat, pel nom).

    static readonly Color Frame = new Color(0.16f, 0.11f, 0.13f, 1f);   // marc fosc
    static readonly Color Paper = new Color(0.96f, 0.92f, 0.82f, 1f);   // paper de la carta
    static readonly Color Ink = new Color(0.24f, 0.15f, 0.12f, 1f);     // tinta del nom
    static readonly Color InkSoft = new Color(0.45f, 0.33f, 0.26f, 1f); // tinta de la descripció
    static readonly Color Gold = new Color(1f, 0.8f, 0.3f, 1f);

    // La interfície dels plats es mesura en píxels de la pantalla. La d'un mòbil és petita i en té molts: els topalls en
    // píxels la deixarien minúscula. Al mòbil es mesura com si la zona segura fos d'uns 1600x900, i el canvas ho amplia.
    // A l'ordinador, en pantalles de més de 1920x1080 (1440p, 4K) es mesura com a 1080p i també s'amplia: si no,
    // les cartes hi quedaven petites i el text no hi cabia.
    const float AmpliacioTactil = 1.2f;
    private float escala;  // píxels de pantalla per píxel d'aquí (0: encara no s'ha mirat)
    private bool tactil;

    float Escala
    {
        get
        {
            if (escala <= 0f)
            {
                tactil = Plataforma.Tactil;
                escala = tactil ? Mathf.Max(0.1f, Mathf.Min(Screen.width / 1920f, Screen.height / 1080f) * AmpliacioTactil) : Mathf.Max(1f, Mathf.Min(Screen.width / 1920f, Screen.height / 1080f));
            }
            return escala;
        }
    }

    float Ample { get { float e = Escala; return (tactil ? Screen.safeArea.width : Screen.width) / e; } }
    float Alt { get { float e = Escala; return (tactil ? Screen.safeArea.height : Screen.height) / e; } }

    // al mòbil: els botons de baix (uns 110 píxels de referència) i el cartell del títol; les cartes, al mig del que queda
    const float BotoTactilH = 92f, MargeBaix = 28f;
    int MidaTitol => Mathf.RoundToInt(Mathf.Clamp(Mathf.Max(240f, Alt) * 0.045f, 22f, 52f));
    float PeuTitol => Mathf.Max(240f, Alt) * 0.02f + MidaTitol * 2.9f;

    // "píxel" de la interfície: marcs i detalls es dibuixen amb múltiples d'aquest valor
    float PixelUnit()
    {
        return Mathf.Max(2f, Mathf.Round(Mathf.Max(240f, Alt) / 270f));
    }

    // ---- petites eines per muntar la interfície ----

    RectTransform MakeRect(Transform parent, string objName, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = aMin;
        r.anchorMax = aMax;
        r.offsetMin = oMin;
        r.offsetMax = oMax;
        return r;
    }

    // rectangle de mida fixa, ancorat a un punt
    RectTransform MakeFixed(Transform parent, string objName, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = anchor;
        r.anchorMax = anchor;
        r.pivot = pivot;
        r.sizeDelta = size;
        r.anchoredPosition = pos;
        return r;
    }

    Image Box(Transform parent, string objName, Color col, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        RectTransform r = MakeRect(parent, objName, aMin, aMax, oMin, oMax);
        Image img = r.gameObject.AddComponent<Image>();
        img.color = col;
        img.raycastTarget = false;
        return img;
    }

    Image FixedBox(Transform parent, string objName, Color col, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        RectTransform r = MakeFixed(parent, objName, anchor, pivot, pos, size);
        Image img = r.gameObject.AddComponent<Image>();
        img.color = col;
        img.raycastTarget = false;
        return img;
    }

    // text que omple el seu pare
    TextMeshProUGUI Label(Transform parent, string text, float size, TextAlignmentOptions align, Color color, bool bold, bool autoSize)
    {
        GameObject go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);

        RectTransform r = go.GetComponent<RectTransform>();
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null) tmp.font = TMP_Settings.defaultFontAsset;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.color = color;
        tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        tmp.textWrappingMode = TextWrappingModes.Normal;
        tmp.raycastTarget = false;
        if (autoSize)
        {
            tmp.enableAutoSizing = true;
            tmp.fontSizeMax = size;
            tmp.fontSizeMin = Mathf.Max(8f, size * 0.6f);
        }
        return tmp;
    }

    // ---- icones dels plats ----

    // "Escudella i carn d'olla" -> "escudella_i_carn_d_olla" (el nom del fitxer a Resources/Dishes)
    static string Slug(string name)
    {
        string d = (name ?? "").Normalize(NormalizationForm.FormD);
        StringBuilder sb = new StringBuilder();
        foreach (char ch in d.ToLowerInvariant())
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsLetterOrDigit(ch) ? ch : '_');
        }
        return sb.ToString().Trim('_');
    }

    // la icona d'un plat, des de qualsevol lloc (el Receptari)
    public static Sprite DishIcon(Boon boon)
    {
        if (boon == null) return null;
        return boon.icon != null ? boon.icon : Resources.Load<Sprite>("Dishes/" + Slug(boon.name));
    }

    public static string DishKey(Boon boon) { return boon != null ? Slug(boon.name) : ""; }

    // la icona del plat: la que tingui el boon, i si no, la de Resources/Dishes amb el seu nom
    Sprite GetIcon(Boon boon)
    {
        if (boon.icon != null) return boon.icon;

        Sprite s;
        if (iconCache.TryGetValue(boon.name, out s)) return s;

        s = Resources.Load<Sprite>("Dishes/" + Slug(boon.name));
        iconCache[boon.name] = s;
        return s;
    }

    // ---------- EL TEXT DE LA CARTA: què fa el plat, i les xifres del nivell que agafes ("Dany: 3 → 4") ----------

    string DescribeBoon(Boon b)
    {
        if (b.type == BoonType.Evolution)
            return b.description + "\n<color=#A8650A>Substitueix: " + (b.evolvesFrom != null ? b.evolvesFrom.name : "") + " (en conserva l'efecte)</color>";

        int have = restBoons.Contains(b) ? 0 : LevelOf(b);
        int levels = shiny.Contains(b) ? 2 : 1; // la carta brillant puja dos nivells de cop
        string text = b.description + "\n" + EffectNumbers(b.type, b.amount, b.levelAmount, have, levels);
        if (b.type2 != BoonType.None) text += "\n" + EffectNumbers(b.type2, b.amount2, 0f, have, levels);
        return text.TrimEnd('\n');
    }

    string EffectNumbers(BoonType type, float amount, float levelAmount, int have, int levels)
    {
        int done;
        timesApplied.TryGetValue(type, out done);
        return DishText.Xifres(type, DishText.Quantitats(type, amount, levelAmount, have, levels, done), have, have + levels, CurrentStats());
    }

    // com està ara el jugador d'aquests plats
    DishText.Estat CurrentStats()
    {
        DishText.Estat s = new DishText.Estat
        {
            enJoc = true, player = OwnerIndex, convidat = NetGame.IsPuppetWorld,
            killsPerHeal = killsPerHeal, flawlessHeal = flawlessHeal, options = optionsPerOffer, rerolls = rerollsPerOffer,
            fireMul = DamageKind.FireMul, area = DishArea.Of(OwnerIndex), magnet = XpCoin.MagnetOf(OwnerIndex),
            teFoc = TypeStacks(BoonType.Flame) > 0 || TypeStacks(BoonType.Soup) > 0 || Evo.Has(EvoId.PollastreSafra, OwnerIndex)
        };
        if (shooting != null)
        {
            s.damage = shooting.damage; s.fireRate = shooting.fireRate; s.projectileSpeed = shooting.projectileSpeed;
            s.extraShots = shooting.extraShots; s.sideShot = shooting.sideShotDamage; s.pierce = shooting.pierce; s.bounces = shooting.bounces;
            s.explosionRadius = shooting.explosionRadius; s.slowFactor = shooting.slowFactor; s.slowDuration = shooting.slowDuration;
            s.crit = shooting.critChance; s.critMul = shooting.critMultiplier;
            s.projectileScale = shooting.projectileScale; s.knockback = shooting.knockback; s.pizzes = shooting.boomerangShots;
        }
        if (health != null) { s.maxLives = health.maxLives; s.invulnerability = health.invulnerabilityTime; s.dodge = health.dodgeChance; }
        if (movement != null)
        {
            s.moveSpeed = movement.speed; s.dashCooldown = movement.dashCooldown;
            if (movement.TryGetComponent(out DashDamage dash)) s.dashDamage = dash.damage;
            if (movement.TryGetComponent(out OrbitingOlives olives)) s.olives = olives.count;
            if (movement.TryGetComponent(out PanelletsRing ring)) s.panellets = ring.count;
            // les habilitats de foc: l'Ona de calor (El Xef) i el Forn de llenya (El Pizzer)
            if (movement.TryGetComponent(out ChefAbility ability) && (ability.Chef == 0 || ability.Chef == 4)) s.teFoc = true;
        }
        return s;
    }

    // etiqueta de la carta segons el tipus de plat
    static string TagFor(Boon boon, out Color col)
    {
        if (boon.type == BoonType.Evolution) { col = new Color(0.80f, 0.55f, 0.08f); return "PLAT ESTRELLA"; }
        if (boon.type2 != BoonType.None && boon.amount2 < 0f) // el segon efecte és dolent
        {
            col = new Color(0.72f, 0.16f, 0.14f);
            return "AMB RISC";
        }
        if (IsSpecialty(boon)) { col = new Color(0.42f, 0.26f, 0.64f); return "ESPECIALITAT"; }
        if (IsConsumable(boon)) { col = new Color(0.17f, 0.45f, 0.30f); return "DEL DIA"; }
        col = new Color(0.20f, 0.38f, 0.60f);
        return "COMPLEMENT";
    }

    // tovalles de quadres amb el color del plat (textura petita, es veu amb píxels grossos)
    Texture2D MakeGingham(Color baseCol, int tw, int th)
    {
        Color mid = new Color(baseCol.r * 0.88f, baseCol.g * 0.88f, baseCol.b * 0.88f, 1f);
        Color light = Color.Lerp(mid, Color.white, 0.38f);
        Color deep = new Color(mid.r * 0.72f, mid.g * 0.72f, mid.b * 0.72f, 1f);

        Texture2D tex = new Texture2D(tw, th, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Clamp;

        Color[] px = new Color[tw * th];
        for (int y = 0; y < th; y++)
        {
            for (int x = 0; x < tw; x++)
            {
                bool sx = ((x / 2) % 2) == 0;
                bool sy = ((y / 2) % 2) == 0;
                px[y * tw + x] = (sx && sy) ? deep : (sx || sy) ? mid : light;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    // ---- les cartes ----

    void BuildCards(Boon[] picked)
    {
        if (panel == null) BuildPanel();
        if (panel == null) return;

        // esborra les cartes de l'oferta anterior
        for (int i = Cos.childCount - 1; i >= 0; i--)
        {
            GameObject child = Cos.GetChild(i).gameObject;
            if (child.name.StartsWith("Carta"))
            {
                child.SetActive(false); // així no es veu un parpelleig d'un fotograma
                Destroy(child);
            }
        }

        picking = false;
        cardFx.Clear();
        curarTocat = false;
        cartaTocada = -1;
        if (AmbDit) padFocus = -1; // cartes noves: cap de marcada

        // les cartes es dimensionen segons la pantalla (el Canvas treballa en píxels)
        float sw = Mathf.Max(320f, Ample);
        float sh = Mathf.Max(240f, Alt);
        int n = Mathf.Max(1, picked.Length);
        float w = Mathf.Clamp(Mathf.Min(sw * 0.2f, sw * 0.92f / (n * 1.07f)), 150f, 384f); // amb 3 o 4 cartes, més amples
        float h = Mathf.Clamp(sh * 0.54f, 190f, 680f); // tot l'espai entre el títol i el botó de curar
        float gap = w * 0.07f;
        float cardY = sh * 0.05f; // les cartes van una mica amunt, els serveis queden a sota
        if (tactil)
        {
            // més grans, i centrades entre el títol i els botons
            w = Mathf.Clamp((sw - 80f) / (n * 1.07f), 150f, 400f);
            h = Mathf.Clamp(sh * 0.61f, 190f, 590f);
            gap = w * 0.07f;
            cardY = (MargeBaix + BotoTactilH - PeuTitol) * 0.5f;
        }

        float totalW = picked.Length * w + (picked.Length - 1) * gap;

        for (int i = 0; i < picked.Length; i++)
        {
            Vector2 pos = new Vector2(-totalW / 2f + w / 2f + i * (w + gap), cardY);
            BuildCard(picked[i], i, pos, w, h);
        }
    }

    void BuildCard(Boon boon, int index, Vector2 pos, float w, float h)
    {
        float u = PixelUnit();
        float edge = u;                          // gruix del marc
        float pad = u * 2f;
        float hh = Mathf.Round(h * (tactil ? 0.34f : 0.36f)); // alçada de la capçalera (la resta, per al text)
        float iconSize = hh * 0.8f;
        float keyH = u * (tactil ? 14f : 7f);
        int titleSize = Mathf.RoundToInt(Mathf.Clamp(w * 0.105f, 15f, 30f));
        int descSize = Mathf.RoundToInt(tactil ? Mathf.Clamp(w * 0.09f, 14f, 28f) : Mathf.Clamp(w * 0.075f, 12f, 24f));
        int tagSize = Mathf.RoundToInt(Mathf.Clamp(w * 0.05f, 9f, 15f));

        Vector2 top = new Vector2(0.5f, 1f);
        Vector2 mid = new Vector2(0.5f, 0.5f);

        // arrel: invisible, rep els clics, i DishCardFx la mou i l'escala
        GameObject card = new GameObject("Carta" + index, typeof(RectTransform), typeof(Image), typeof(Button), typeof(CanvasGroup), typeof(DishCardFx));
        card.transform.SetParent(Cos, false);

        RectTransform rt = card.GetComponent<RectTransform>();
        rt.anchorMin = mid;
        rt.anchorMax = mid;
        rt.pivot = mid;
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = pos;

        Image hit = card.GetComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);

        Button btn = card.GetComponent<Button>();
        btn.targetGraphic = hit;
        btn.transition = Selectable.Transition.None; // el ressalt el fa DishCardFx
        Navigation nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;
        Boon chosen = boon;
        btn.onClick.AddListener(() => TocaCarta(index, chosen));

        // ombra dura (desplaçada), marc i paper
        Box(card.transform, "Ombra", new Color(0f, 0f, 0f, 0.5f), Vector2.zero, Vector2.one,
            new Vector2(u * 2f, -u * 2f), new Vector2(u * 2f, -u * 2f));
        // el marc, del color de la raresa (les postres i els plats estrella, el de sempre)
        Rarity rarity = RarityOf(boon);
        bool showRarity = boon.type != BoonType.Evolution && !restBoons.Contains(boon);
        Color frameCol = showRarity && rarity != Rarity.Comu ? Color.Lerp(Frame, RarityColor(rarity), 0.85f) : Frame;
        if (shiny.Contains(boon)) frameCol = new Color(1f, 0.9f, 0.4f);
        Image frame = Box(card.transform, "Vora", frameCol, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Box(card.transform, "Paper", Paper, Vector2.zero, Vector2.one, new Vector2(edge, edge), new Vector2(-edge, -edge));

        // capçalera de tovalles de quadres
        RectTransform hdr = MakeRect(card.transform, "Capcalera", new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(edge, -(edge + hh)), new Vector2(-edge, -edge));

        Texture2D tex = MakeGingham(boon.color,
            Mathf.Max(8, Mathf.RoundToInt((w - 2f * edge) / (u * 2f))),
            Mathf.Max(6, Mathf.RoundToInt(hh / (u * 2f))));
        RectTransform ginghamRt = MakeRect(hdr, "Quadres", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        RawImage gingham = ginghamRt.gameObject.AddComponent<RawImage>();
        gingham.texture = tex;
        gingham.raycastTarget = false;

        Box(hdr, "Linia", Frame, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, u));

        // l'ombra del plat a terra, i el plat
        Image shadow = FixedBox(hdr, "OmbraPlat", new Color(0f, 0f, 0f, 0.28f), mid, mid,
            new Vector2(0f, -iconSize * 0.34f), new Vector2(iconSize * 0.85f, iconSize * 0.16f));
        shadow.sprite = SpriteFactory.Circle();

        RectTransform iconRt = MakeFixed(hdr, "Plat", mid, mid, new Vector2(0f, hh * 0.02f), new Vector2(iconSize, iconSize));
        Image iimg = iconRt.gameObject.AddComponent<Image>();
        iimg.raycastTarget = false;
        iimg.preserveAspect = true;
        Sprite iconSprite = GetIcon(boon);
        if (iconSprite != null)
        {
            iimg.sprite = iconSprite;
            iimg.color = Color.white;
        }
        else
        {
            // si no hi ha dibuix d'aquest plat, un cercle del seu color
            iimg.sprite = SpriteFactory.Circle();
            iimg.color = boon.color;
        }

        // etiqueta del tipus de plat (a dalt a l'esquerra)
        Color tagCol;
        string tag = TagFor(boon, out tagCol);
        float tagH = tagSize * 1.5f + u;
        float tagW = tag.Length * tagSize * 0.68f + u * 4f;
        RectTransform tagRt = MakeFixed(hdr, "Etiqueta", new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(u * 2f, -u * 2f), new Vector2(tagW, tagH));
        Image tagFrame = tagRt.gameObject.AddComponent<Image>();
        tagFrame.color = Frame;
        tagFrame.raycastTarget = false;
        Image tagFace = Box(tagRt, "Fons", tagCol, Vector2.zero, Vector2.one,
            new Vector2(u * 0.5f, u * 0.5f), new Vector2(-u * 0.5f, -u * 0.5f));
        Label(tagFace.rectTransform, tag, tagSize, TextAlignmentOptions.Center, Paper, true, false).textWrappingMode = TextWrappingModes.NoWrap; // en una sola línia

        // a baix de la capçalera: la raresa (i si la carta és brillant)
        if (showRarity && (rarity != Rarity.Comu || shiny.Contains(boon)))
        {
            string rtxt = (shiny.Contains(boon) ? "BRILLANT ×2 · " : "") + RarityName(rarity);
            float rW = rtxt.Length * tagSize * 0.68f + u * 4f;
            RectTransform rRt = MakeFixed(hdr, "Raresa", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, u * 2f), new Vector2(rW, tagSize * 1.5f + u));
            Image rFrame = rRt.gameObject.AddComponent<Image>();
            rFrame.color = Frame;
            rFrame.raycastTarget = false;
            Image rFace = Box(rRt, "Fons", shiny.Contains(boon) ? new Color(0.85f, 0.65f, 0.1f) : Color.Lerp(RarityColor(rarity), Color.black, 0.25f), Vector2.zero, Vector2.one,
                new Vector2(u * 0.5f, u * 0.5f), new Vector2(-u * 0.5f, -u * 0.5f));
            Label(rFace.rectTransform, rtxt, tagSize, TextAlignmentOptions.Center, Paper, true, false).textWrappingMode = TextWrappingModes.NoWrap; // en una sola línia
        }

        // a dalt a la dreta: NOU, o el nivell al qual el pujaràs
        int have = taken.ContainsKey(boon) ? taken[boon] : 0;
        if (!IsConsumable(boon) && !restBoons.Contains(boon))
        {
            int next = have + (shiny.Contains(boon) ? 2 : 1);
            string haveText = have == 0 ? "NOU" : (next >= MaxLevel(boon) ? "NIVELL MÀX" : "NIVELL " + next);
            float haveW = haveText.Length * tagSize * 0.68f + u * 4f;
            RectTransform haveRt = MakeFixed(hdr, "Tens", new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-u * 2f, -u * 2f), new Vector2(haveW, tagH));
            Image haveFrame = haveRt.gameObject.AddComponent<Image>();
            haveFrame.color = Frame;
            haveFrame.raycastTarget = false;
            Image haveFace = Box(haveRt, "Fons", new Color(0.24f, 0.17f, 0.15f, 1f), Vector2.zero, Vector2.one,
                new Vector2(u * 0.5f, u * 0.5f), new Vector2(-u * 0.5f, -u * 0.5f));
            Label(haveFace.rectTransform, haveText, tagSize, TextAlignmentOptions.Center, Gold, true, false);
        }

        // el nom (fins a dues línies)
        float nameH = titleSize * 2.4f;
        float bodyTop = edge + hh + pad;
        RectTransform nameRt = MakeRect(card.transform, "Nom", new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(edge + pad, -(bodyTop + nameH)), new Vector2(-(edge + pad), -bodyTop));
        Label(nameRt, boon.name, titleSize, TextAlignmentOptions.Center, Ink, true, true);

        // separador: dues ratlles i un quadradet al mig
        float sepY = bodyTop + nameH + u;
        float lineW = w * 0.14f;
        Color sepCol = new Color(0.72f, 0.58f, 0.40f, 1f);
        FixedBox(card.transform, "SepEsq", sepCol, top, top, new Vector2(-(lineW / 2f + u * 3f), -sepY), new Vector2(lineW, u));
        FixedBox(card.transform, "SepDre", sepCol, top, top, new Vector2(lineW / 2f + u * 3f, -sepY), new Vector2(lineW, u));
        FixedBox(card.transform, "SepCentre", new Color(0.85f, 0.52f, 0.2f, 1f), top, top,
            new Vector2(0f, -sepY + u), new Vector2(u * 3f, u * 3f));

        // la descripció, entre el separador i la tecla
        float descTop = sepY + u * 4f;
        RectTransform descRt = MakeRect(card.transform, "Descripcio", Vector2.zero, Vector2.one,
            new Vector2(edge + pad, edge + pad + keyH + pad), new Vector2(-(edge + pad), -descTop));
        string descText = DescribeBoon(boon);
        List<SetBonus> completes = SetsCompletedBy(boon);
        if (completes.Count > 0) // si en completa més d'un, el primer sencer i els altres pel nom (tots no hi caben)
        {
            descText += "\n<color=#A8650A><b>Conjunt " + completes[0].name + ":</b> " + completes[0].effect;
            for (int k = 1; k < completes.Count; k++) descText += (k == 1 ? ". També: " : ", ") + completes[k].name;
            descText += "</color>";
        }
        Label(descRt, descText, descSize, TextAlignmentOptions.Top, InkSoft, false, true);

        // si aquest plat completa un conjunt, una cinta daurada a la capçalera
        if (completes.Count > 0)
        {
            string ribbon = "CONJUNT";
            float ribW = ribbon.Length * tagSize * 0.68f + u * 4f;
            RectTransform ribRt = MakeFixed(hdr, "EtiquetaConjunt", new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(u * 2f, u * 3f), new Vector2(ribW, tagH));
            Image ribFrame = ribRt.gameObject.AddComponent<Image>();
            ribFrame.color = Frame;
            ribFrame.raycastTarget = false;
            Image ribFace = Box(ribRt, "Fons", Gold, Vector2.zero, Vector2.one,
                new Vector2(u * 0.5f, u * 0.5f), new Vector2(-u * 0.5f, -u * 0.5f));
            Label(ribFace.rectTransform, ribbon, tagSize, TextAlignmentOptions.Center, Ink, true, false);
        }

        // la tecla per triar-lo (1, 2, 3...), com una tecla de teclat; al mòbil, una franja que diu què fa el proper toc
        RectTransform keyRt = MakeFixed(card.transform, "Tecla", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, edge + pad), new Vector2(tactil ? w - 2f * (edge + pad) : keyH, keyH));
        Image keyFrame = keyRt.gameObject.AddComponent<Image>();
        keyFrame.color = Frame;
        keyFrame.raycastTarget = false;
        Image keyFace = Box(keyRt, "Cara", Paper, Vector2.zero, Vector2.one,
            new Vector2(u * 0.5f, u * 1.5f), new Vector2(-u * 0.5f, -u * 0.5f));
        TextMeshProUGUI keyText = Label(keyFace.rectTransform, tactil && !IsSecondary ? DishCardFx.TextToca : (index + 1).ToString(), keyH * 0.6f, TextAlignmentOptions.Center, Ink, true, false);

        // animació: entrada, plat que floteja i ressalt en passar-hi el ratolí
        DishCardFx fx = card.GetComponent<DishCardFx>();
        fx.border = frame;
        fx.icon = iconRt;
        fx.borderNormal = frameCol; // el color de la raresa (o de la carta brillant), no el marc de sempre
        fx.borderHover = Gold;
        fx.basePos = pos;
        fx.delay = index * 0.07f;
        fx.lift = u * 3f;
        fx.bob = u * 0.8f;
        if (tactil)
        {
            fx.creix = 0.12f; // la marcada es llegeix més bé
            if (!IsSecondary) // el J2 tria amb el comandament
            {
                fx.franja = keyFace;
                fx.franjaText = keyText;
            }
        }
        fx.Own(tex);
        fx.Init();
        cardFx.Add(fx);
        fx.focused = index == padFocus; // en canviar les cartes, la marca es manté al mateix lloc
    }

    // Un canvas propi per a la pantalla de plats i la tira de plats actius. Abans s'agafava "un canvas
    // qualsevol" de l'escena, però ara n'hi ha més (pausa, fletxes, tutorial) i podia agafar-ne un
    // que s'escala amb la pantalla: les cartes sortien petites. Aquest és com el de l'escena: 1 píxel = 1 píxel.
    private Canvas uiCanvas;

    Canvas UiCanvas()
    {
        if (uiCanvas != null) return uiCanvas;

        GameObject canvasGo = new GameObject("PlatsCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        uiCanvas = canvasGo.GetComponent<Canvas>();
        uiCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        uiCanvas.sortingOrder = 100; // per sobre del HUD i de les fletxes, per sota del tutorial i la pausa
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = Escala;
        // les cartes d'un company no es poden clicar amb el ratolí (el ratolí és del J1)
        if (IsSecondary) canvasGo.GetComponent<GraphicRaycaster>().enabled = false;
        return uiCanvas;
    }

    void BuildPanel()
    {
        Canvas canvas = UiCanvas();

        GameObject panelGo = new GameObject("BoonsPanel", typeof(RectTransform), typeof(Image));
        panelGo.transform.SetParent(canvas.transform, false);
        panelGo.transform.SetAsLastSibling();

        RectTransform rt = panelGo.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;

        Image bg = panelGo.GetComponent<Image>();
        bg.color = new Color(0.06f, 0.04f, 0.06f, 0.86f);

        panel = panelGo;
        cos = ZonaSegura.Dins(panelGo.transform);
    }

    // on van les cartes, el títol i els botons (al mòbil, la zona segura; si no, el panell mateix)
    private Transform cos;
    Transform Cos => cos != null ? cos : panel.transform;

    // ---------- EL TÍTOL ("Tria un plat") ----------

    void BuildTitle()
    {
        if (panel == null) BuildPanel();
        if (panel == null) return;
        if (titleText != null) return;

        float sw = Mathf.Max(320f, Ample);
        float sh = Mathf.Max(240f, Alt);
        float u = PixelUnit();
        int size = MidaTitol;
        float bannerH = size * (tactil ? 2.9f : 2.5f);
        float bannerW = Mathf.Clamp(sh * (tactil ? 1.1f : 0.9f), 360f, sw * 0.8f);
        Vector2 top = new Vector2(0.5f, 1f);

        // un cartell granat amb filets daurats
        RectTransform ban = MakeFixed(Cos, "Titol", top, top, new Vector2(0f, -sh * (tactil ? 0.02f : 0.04f)), new Vector2(bannerW, bannerH));
        Image banFrame = ban.gameObject.AddComponent<Image>();
        banFrame.color = Frame;
        banFrame.raycastTarget = false;
        Box(ban, "Fons", new Color(0.30f, 0.12f, 0.14f, 1f), Vector2.zero, Vector2.one, new Vector2(u, u), new Vector2(-u, -u));
        Box(ban, "FiletDalt", Gold, new Vector2(0f, 1f), Vector2.one, new Vector2(u * 2f, -u * 3f), new Vector2(-u * 2f, -u * 2f));
        Box(ban, "FiletBaix", Gold, Vector2.zero, new Vector2(1f, 0f), new Vector2(u * 2f, u * 2f), new Vector2(-u * 2f, u * 3f));

        RectTransform titleRt = MakeRect(ban, "Text", Vector2.zero, Vector2.one,
            new Vector2(u * 4f, bannerH * 0.30f), new Vector2(-u * 4f, -u * 3f));
        titleText = Label(titleRt, "Tria un plat", size, TextAlignmentOptions.Center, Paper, true, false);

        RectTransform subRt = MakeRect(ban, "Subtitol", Vector2.zero, new Vector2(1f, 0f),
            new Vector2(u * 4f, u * 4f), new Vector2(-u * 4f, bannerH * 0.34f));
        subtitleText = Label(subRt, "Clica un plat o prem la seva tecla", size * (tactil ? 0.5f : 0.4f), TextAlignmentOptions.Center,
            new Color(0.95f, 0.8f, 0.5f), false, tactil);

        // una paella a cada costat del cartell
        Sprite deco = Resources.Load<Sprite>("Dishes/paella_mixta");
        if (deco != null)
        {
            float ds = bannerH * 0.95f;
            Image left = FixedBox(ban, "DecoEsq", Color.white, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-u * 2f, 0f), new Vector2(ds, ds));
            left.sprite = deco;
            left.preserveAspect = true;

            Image right = FixedBox(ban, "DecoDre", Color.white, new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(u * 2f, 0f), new Vector2(ds, ds));
            right.sprite = deco;
            right.preserveAspect = true;
        }
    }

    // ---------- L'OPCIÓ DE CURAR (en lloc d'agafar un plat) ----------

    void BuildHealButton()
    {
        if (panel == null) BuildPanel();
        if (panel == null) return;
        if (healButton != null) return;

        float sw = Mathf.Max(320f, Ample);
        float sh = Mathf.Max(240f, Alt);
        float u = PixelUnit();
        float w = Mathf.Clamp(sw * 0.34f, 280f, 560f);
        float h = Mathf.Clamp(sh * 0.08f, 46f, 80f);
        float y = -sh * 0.30f; // a sota de les cartes
        if (tactil) { h = BotoTactilH; y = -sh * 0.5f + MargeBaix + h * 0.5f; }

        GameObject go = new GameObject("BotoCurar", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(Cos, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(0f, y);

        // mateix llenguatge que les cartes: marc fosc, cara verda i una ratlla de llum a dalt
        Image frame = go.GetComponent<Image>();
        frame.color = Frame;

        Image face = Box(rt, "Fons", new Color(0.20f, 0.42f, 0.28f, 1f), Vector2.zero, Vector2.one,
            new Vector2(u, u), new Vector2(-u, -u));
        Box(face.rectTransform, "Llum", new Color(1f, 1f, 1f, 0.18f), new Vector2(0f, 1f), Vector2.one,
            new Vector2(0f, -u), Vector2.zero);

        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = face;
        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.3f, 1.3f, 1.3f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.7f);
        colors.fadeDuration = 0.08f;
        btn.colors = colors;
        btn.onClick.AddListener(TocaCurar);

        TextMeshProUGUI label = Label(face.rectTransform, "", Mathf.Clamp(h * 0.34f, 13f, 26f),
            TextAlignmentOptions.Center, Color.white, true, true);

        healButton = btn;
        healLabel = label;
    }

    void RefreshHealButton()
    {
        if (healButton == null || healLabel == null) return;

        bool full = health == null || health.CurrentLives >= health.maxLives;

        healButton.interactable = !full;
        healLabel.text = full
            ? "Cors plens"
            : AmbDit ? (curarTocat ? "Torna-hi a tocar per curar-te" : "Curar " + healAmount + (healAmount > 1 ? " cors" : " cor") + " en lloc d'un plat")
            : "Curar " + healAmount + (healAmount > 1 ? " cors" : " cor") + " en lloc d'un plat (" + (PadUI ? GamepadInput.West() : "H") + ")";
        healLabel.color = full ? new Color(0.62f, 0.62f, 0.62f, 1f) : Color.white;
    }

    void BuildRerollButton()
    {
        if (panel == null) BuildPanel();
        if (panel == null) return;
        if (rerollButton != null) return;

        float sw = Mathf.Max(320f, Ample);
        float sh = Mathf.Max(240f, Alt);
        float u = PixelUnit();
        float w = Mathf.Clamp(sw * 0.34f, 280f, 560f);
        float h = Mathf.Clamp(sh * 0.08f, 46f, 80f);
        float y = -sh * 0.30f - h * 1.2f; // just a sota del botó de curar
        if (tactil) { h = BotoTactilH; y = -sh * 0.5f + MargeBaix + h * 0.5f; } // al mòbil, al costat

        GameObject go = new GameObject("BotoCanviar", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(Cos, false);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(w, h);
        rt.anchoredPosition = new Vector2(0f, y);

        Image frame = go.GetComponent<Image>();
        frame.color = Frame;

        Image face = Box(rt, "Fons", new Color(0.25f, 0.36f, 0.55f, 1f), Vector2.zero, Vector2.one,
            new Vector2(u, u), new Vector2(-u, -u));
        Box(face.rectTransform, "Llum", new Color(1f, 1f, 1f, 0.18f), new Vector2(0f, 1f), Vector2.one,
            new Vector2(0f, -u), Vector2.zero);

        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = face;
        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.3f, 1.3f, 1.3f, 1f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
        colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.7f);
        colors.fadeDuration = 0.08f;
        btn.colors = colors;
        btn.onClick.AddListener(TryReroll);

        TextMeshProUGUI label = Label(face.rectTransform, "", Mathf.Clamp(h * 0.34f, 13f, 26f),
            TextAlignmentOptions.Center, Color.white, true, true);

        rerollButton = btn;
        rerollLabel = label;
    }

    void RefreshRerollButton()
    {
        if (rerollButton == null || rerollLabel == null) return;

        bool hidden = rerollsPerOffer <= 0;
        rerollButton.gameObject.SetActive(!hidden);
        if (tactil && healButton != null) // de costat; si no es pot canviar, curar-se al mig
        {
            RectTransform hr = (RectTransform)healButton.transform, rr = (RectTransform)rerollButton.transform;
            float x = hidden ? 0f : (hr.sizeDelta.x + 24f) * 0.5f;
            hr.anchoredPosition = new Vector2(-x, hr.anchoredPosition.y);
            rr.anchoredPosition = new Vector2(x, rr.anchoredPosition.y);
        }
        if (hidden) return;

        bool can = rerollsLeft > 0 && CanReroll();
        rerollButton.interactable = can;
        rerollLabel.text = rerollsLeft > 0
            ? "Canviar les cartes" + (AmbDit ? "" : " (" + (PadUI ? GamepadInput.North() : "R") + ")") + " · " + rerollsLeft + (rerollsLeft > 1 ? " canvis" : " canvi")
            : "Cap canvi restant";
        rerollLabel.color = can ? Color.white : new Color(0.62f, 0.62f, 0.62f, 1f);
    }

    void ChooseHeal()
    {
        if (picking) return;
        if (Time.unscaledTime < offerUnlockAt) return; // acaben de sortir: encara no es pot triar
        if (health == null || health.CurrentLives >= health.maxLives) return;

        picking = true; // això tanca la pantalla, i no s'agafa cap plat
        health.Heal(healAmount);
        Debug.Log("Has triat curar-te en lloc d'agafar un plat");
    }

    // ---------- ELS PLATS QUE TENS ----------
    // Mentre jugues només es veu un comptador petit sota els cors ("34 plats · 13 conjunts · Tab").
    // Mantenint premut Tab (o Select / Share al comandament) surt la làmina sencera al mig de la pantalla,
    // amb tots els plats i els conjunts (nom i què fan). També funciona amb el menú de pausa obert.

    void BuildTakenText()
    {
        // el comptador
        Canvas canvas = UiCanvas();
        Transform zona = ZonaSegura.Dins(canvas.transform);
        float fs = tactil ? 19f : Mathf.Max(15f, Alt * 0.021f);
        // al mòbil, entre els cors (més grans, mira HUD) i el botó PLATS
        RectTransform cr = MakeFixed(zona, "ComptadorPlats", new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(16f, tactil ? -68f : -Mathf.Max(52f, Alt * 0.058f)), new Vector2(fs * 26f, fs * 1.5f));
        collectionCounter = Label(cr, "", fs, TextAlignmentOptions.Left, Gold, true, false);
        collectionCounter.textWrappingMode = TextWrappingModes.NoWrap;
        UIStyle.Outline(collectionCounter);
        BuildXpBar(canvas, zona);

        // la làmina: un canvas propi per sobre de tot (també de la pausa)
        GameObject cgo = new GameObject("ColleccioPlats", typeof(Canvas));
        collectionRoot = cgo;
        Canvas c = cgo.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 650;
        if (Escala != 1f) cgo.AddComponent<CanvasScaler>().scaleFactor = Escala; // (per defecte, mida constant en píxels)
        Box(cgo.transform, "Fosc", new Color(0f, 0f, 0f, 0.62f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        float u = PixelUnit();
        Vector2 size = new Vector2(Mathf.Max(480f, Ample * (tactil ? 0.8f : 0.74f)), Mathf.Max(320f, Alt * (tactil ? 0.88f : 0.82f)));
        Vector2 mid = new Vector2(0.5f, 0.5f);
        RectTransform sheet = MakeFixed(cgo.transform, "Lamina", mid, mid, Vector2.zero, size);
        Image fr = sheet.gameObject.AddComponent<Image>();
        fr.color = Frame;
        fr.raycastTarget = false;
        Box(sheet, "Fons", new Color(0.24f, 0.16f, 0.11f, 1f), Vector2.zero, Vector2.one, new Vector2(u * 1.5f, u * 1.5f), new Vector2(-u * 1.5f, -u * 1.5f));
        Box(sheet, "Vora", Gold, new Vector2(0f, 1f), Vector2.one, new Vector2(u * 4f, -u * 4f - u), new Vector2(-u * 4f, -u * 4f));

        float titleH = Mathf.Max(28f, Alt * 0.05f);
        RectTransform title = MakeFixed(sheet, "Titol", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -u * 6f), new Vector2(size.x, titleH));
        collectionTitle = Label(title, "ELS TEUS PLATS", titleH * 0.75f, TextAlignmentOptions.Center, Gold, true, false);

        float hintH = Mathf.Max(18f, Alt * 0.025f);
        RectTransform hint = MakeFixed(sheet, "Ajuda", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, u * 4f), new Vector2(size.x, hintH));
        Label(hint, "Deixa anar per tornar al joc", hintH * 0.8f, TextAlignmentOptions.Center, new Color(1f, 0.92f, 0.8f, 0.7f), false, false);

        float top = u * 6f + titleH + u * 6f;
        takenStrip = MakeFixed(sheet, "Graella", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(u * 10f, -top),
            new Vector2(size.x - u * 20f, size.y - top - hintH - u * 8f));

        cgo.SetActive(false);
        RefreshCounter();
    }

    private RectTransform xpFill;
    private TextMeshProUGUI xpLabel;

    void BuildXpBar(Canvas canvas, Transform zona)
    {
        float h = Mathf.Max(12f, Alt * 0.016f);
        Image bg = Box(canvas.transform, "BarraExperiencia", new Color(0.08f, 0.05f, 0.04f, 0.85f), Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, h));
        Image fill = Box(bg.rectTransform, "Ple", Gold, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 2f), new Vector2(0f, -2f));
        xpFill = fill.rectTransform;
        RectTransform lr = MakeFixed(zona, "NivellXef", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(tactil ? 100f : 12f, h + 2f), // al mòbil, lluny de la cantonada rodona
            new Vector2(200f, h * 1.8f));
        xpLabel = Label(lr, "", h * 1.3f, TextAlignmentOptions.BottomLeft, Gold, true, false);
        xpLabel.textWrappingMode = TextWrappingModes.NoWrap;
        UIStyle.Outline(xpLabel);
        bg.gameObject.SetActive(xpMode);
        lr.gameObject.SetActive(xpMode);
    }

    void UpdateXpBar()
    {
        if (xpFill == null) return;
        float k = Mathf.Clamp01(Xp / XpToNext);
        xpFill.anchorMax = new Vector2(Mathf.MoveTowards(xpFill.anchorMax.x, k, Time.unscaledDeltaTime * 2f), 1f);
        if (xpLabel != null && shownLevel != ChefLevel) { shownLevel = ChefLevel; xpLabel.text = "NIVELL " + (ChefLevel + 1); } // només quan canvia
    }
    private int shownLevel = -1;

    void RefreshCounter()
    {
        if (collectionCounter == null) return;
        int dishes = 0;
        foreach (KeyValuePair<Boon, int> kv in taken) dishes += kv.Value;
        int sets = 0;
        foreach (SetBonus set in SetBonuses.All) if (SetBonuses.Has(set.id, OwnerIndex)) sets++;
        // amb el dit hi ha el botó PLATS just a sota
        string key = GamepadInput.UsingGamepad ? GamepadInput.SelectButton() : AmbDit ? null : "Tab";
        collectionCounter.text = dishes == 0 ? "" :
            "Esp. " + SpecialtiesUsed + "/" + maxSpecialties + " · Compl. " + SidesUsed + "/" + maxSides + (sets > 0 ? "  ·  " + sets + (sets == 1 ? " conjunt" : " conjunts") : "")
            + (key != null ? "   <color=#FFFFFFAA><size=80%>[" + key + "]</size></color>" : "");
    }

    void OnDisable()
    {
        if (collectionRoot != null) collectionRoot.SetActive(false);
        GamepadInput.OnModeChanged -= RefreshPadTexts; // treure'l dues vegades no fa res
    }

    // una icona petita per cada plat que has agafat, amb el número si en tens més d'un
    void RefreshTakenStrip()
    {
        if (takenStrip == null) return;

        for (int i = takenStrip.childCount - 1; i >= 0; i--)
            Destroy(takenStrip.GetChild(i).gameObject);

        float u = PixelUnit();
        float sh = Mathf.Max(240f, Alt);
        float s = Mathf.Round(tactil ? Mathf.Clamp(sh * 0.08f, 36f, 80f) : Mathf.Clamp(sh * 0.06f, 36f, 68f));
        float gap = u;
        int perRow = Mathf.Max(1, Mathf.FloorToInt(takenStrip.sizeDelta.x / (s + gap)));
        Vector2 tl = new Vector2(0f, 1f);

        int n = 0;
        foreach (KeyValuePair<Boon, int> kv in taken)
        {
            int col = n % perRow;
            int row = n / perRow;

            RectTransform chip = MakeFixed(takenStrip, "Plat" + n, tl, tl,
                new Vector2(col * (s + gap), -row * (s + gap)), new Vector2(s, s));
            Image fr = chip.gameObject.AddComponent<Image>();
            fr.color = Frame;
            fr.raycastTarget = false;

            Box(chip, "Fons", Color.Lerp(kv.Key.color, Paper, 0.45f), Vector2.zero, Vector2.one,
                new Vector2(u * 0.5f, u * 0.5f), new Vector2(-u * 0.5f, -u * 0.5f));

            Sprite sp = GetIcon(kv.Key);
            Image ic = Box(chip, "Icona", sp != null ? Color.white : kv.Key.color, Vector2.zero, Vector2.one,
                new Vector2(u * 0.5f, u * 0.5f), new Vector2(-u * 0.5f, -u * 0.5f));
            ic.sprite = sp != null ? sp : SpriteFactory.Circle();
            ic.preserveAspect = true;

            if (kv.Value > 1 || !IsConsumable(kv.Key)) // el nivell (o les vegades, si és de curar o de punts)
            {
                Vector2 br = new Vector2(1f, 0f);
                RectTransform badge = MakeFixed(chip, "Quantitat", br, br, new Vector2(u * 0.5f, -u * 0.5f),
                    new Vector2(s * 0.46f, s * 0.38f));
                Image bf = badge.gameObject.AddComponent<Image>();
                bf.color = Frame;
                bf.raycastTarget = false;
                Label(badge, IsConsumable(kv.Key) ? "x" + kv.Value : (kv.Value >= MaxLevel(kv.Key) ? "MÀX" : "Nv" + kv.Value),
                    s * 0.26f, TextAlignmentOptions.Center, Gold, true, true);
            }

            n++;
        }

        if (collectionTitle != null) collectionTitle.text = "ELS TEUS PLATS  ·  " + TablesText().ToUpperInvariant();

        // sota les icones, els conjunts activats (a dues columnes, amb el nom i què fan)
        int rows = (n + perRow - 1) / perRow;
        float y = -rows * (s + gap) - u * 4f;
        float lh = Mathf.Round(s * 0.62f);
        float colW = (takenStrip.sizeDelta.x - u * 2f) / 2f;
        int k = 0;
        foreach (SetBonus set in SetBonuses.All)
        {
            if (!SetBonuses.Has(set.id, OwnerIndex)) continue;
            int col = k % 2;
            float yy = y - (k / 2) * (lh + u);
            RectTransform chip = MakeFixed(takenStrip, "Conjunt_" + set.id, tl, tl, new Vector2(col * (colW + u * 2f), yy), new Vector2(colW, lh));
            Image fr = chip.gameObject.AddComponent<Image>();
            fr.color = Frame;
            fr.raycastTarget = false;
            Image face = Box(chip, "Fons", new Color(0.30f, 0.20f, 0.12f, 1f), Vector2.zero, Vector2.one,
                new Vector2(u * 0.5f, u * 0.5f), new Vector2(-u * 0.5f, -u * 0.5f));
            TextMeshProUGUI t = Label(face.rectTransform, "<color=#FFCC4D><b>" + set.name + "</b></color>  " + set.effect,
                lh * 0.42f, TextAlignmentOptions.Left, new Color(1f, 0.94f, 0.84f), false, true);
            t.margin = new Vector4(u * 3f, 0f, u * 2f, 0f);
            k++;
        }
        RefreshCounter();
    }
}
