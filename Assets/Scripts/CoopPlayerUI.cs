using System.Collections.Generic;
using UnityEngine;
using TMPro;

// =====================================================================
//  ELS CORS I L'ETIQUETA DELS COMPANYS (cooperatiu local)
// =====================================================================
// El jugador 1 té els cors al HUD de sempre; els jugadors 2-4 els porten a sobre del cap:
// una filera de cors petits i, a sobre, "J2" / "J3" / "J4" del seu color. Entre els cors i l'etiqueta, una barreta
// amb la recàrrega de la seva habilitat de xef (plena i brillant: a punt).
// No són fills del jugador (quan cau, el xef gira i s'aixafa): es col·loquen cada fotograma.
public class CoopPlayerUI : MonoBehaviour
{
    const float HeartSize = 0.3f;     // unitats del món
    const float HeartSpacing = 0.32f;
    const float HeartsHeight = 0.95f; // per sobre del centre del xef
    const float LabelHeight = 1.4f;
    const float BarHeight = 1.18f;    // la barreta de l'habilitat, entre els cors i l'etiqueta
    const float BarWidth = 0.9f;
    const float BarThick = 0.09f;

    private PlayerHealth health;
    private TextMeshPro label;
    private readonly List<SpriteRenderer> hearts = new List<SpriteRenderer>();
    private Sprite heartSprite, emptySprite;
    private int shownLives = -1, shownMax = -1;
    private ChefAbility ability;
    private SpriteRenderer barBg, barFill;

    void Start()
    {
        health = GetComponent<PlayerHealth>();
        if (health == null || health.PlayerIndex == 0) { Destroy(this); return; } // el jugador 1 ja té el HUD

        // el mateix cor que el HUD (si no, el dels drops)
        LifeHearts lh = FindAnyObjectByType<LifeHearts>();
        heartSprite = lh != null && lh.heartSprite != null ? lh.heartSprite : PropArt.Heart();
        emptySprite = lh != null ? lh.emptyHeartSprite : null;

        GameObject go = new GameObject("Etiqueta" + PlayerControls.LabelFor(health.PlayerIndex));
        label = go.AddComponent<TextMeshPro>();
        if (TMP_Settings.defaultFontAsset != null) label.font = TMP_Settings.defaultFontAsset;
        label.text = "<b>" + PlayerControls.LabelFor(health.PlayerIndex) + "</b>";
        label.fontSize = 3.2f * Accessibility.TextMul;
        label.alignment = TextAlignmentOptions.Center;
        label.color = PlayerControls.LabelColorFor(health.PlayerIndex);
        label.sortingOrder = 36;
        label.rectTransform.sizeDelta = new Vector2(2f, 0.6f);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.outlineWidth = 0.2f;
        label.outlineColor = new Color32(20, 12, 10, 255);

        // la recàrrega de l'habilitat
        barBg = new GameObject("HabilitatCompany").AddComponent<SpriteRenderer>();
        barBg.sprite = SpriteFactory.Square();
        barBg.color = new Color(0.08f, 0.05f, 0.05f, 0.8f);
        barBg.sortingOrder = 35;
        barBg.transform.localScale = new Vector3(BarWidth + 0.06f, BarThick + 0.06f, 1f);
        barFill = new GameObject("HabilitatCompanyPle").AddComponent<SpriteRenderer>();
        barFill.sprite = SpriteFactory.Square();
        barFill.sortingOrder = 36;
    }

    void LateUpdate()
    {
        if (health == null || label == null) return;
        Vector2 at = transform.position;
        label.transform.position = at + Vector2.up * LabelHeight;
        label.enabled = !PlayerHealth.IsDying;

        // a terra s'amaguen els cors: hi ha l'anell de reviure
        bool showHearts = !health.IsDown && !PlayerHealth.IsDying;
        int max = health.maxLives, lives = health.CurrentLives;
        if (max != shownMax || lives != shownLives) Refresh(lives, max);

        float x0 = -(max - 1) * HeartSpacing * 0.5f;
        for (int i = 0; i < hearts.Count; i++)
        {
            SpriteRenderer h = hearts[i];
            bool used = i < max;
            h.enabled = showHearts && used;
            if (!h.enabled) continue;
            h.transform.position = at + new Vector2(x0 + i * HeartSpacing, HeartsHeight);
        }
        UpdateAbilityBar(at, showHearts);
    }

    void UpdateAbilityBar(Vector2 at, bool show)
    {
        if (barBg == null || barFill == null) return;
        if (ability == null) ability = GetComponent<ChefAbility>();
        show = show && ability != null;
        barBg.enabled = barFill.enabled = show;
        if (!show) return;
        float k = ability.CooldownFraction;
        bool ready = k >= 1f;
        Vector2 c = at + Vector2.up * BarHeight;
        barBg.transform.position = c;
        barFill.transform.localScale = new Vector3(BarWidth * k, BarThick, 1f);
        barFill.transform.position = c + Vector2.right * (-BarWidth * 0.5f + BarWidth * k * 0.5f);
        Color col = ability.AbilityColor;
        barFill.color = ready ? Color.Lerp(col, Color.white, 0.25f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f))
                              : new Color(col.r * 0.55f, col.g * 0.55f, col.b * 0.55f, 0.95f);
    }

    void Refresh(int lives, int max)
    {
        // un cor perdut fa un petit bot (com al HUD)
        if (shownLives > lives && lives >= 0 && lives < hearts.Count) Squash.Hit(hearts[lives].gameObject, 0.4f);
        shownLives = lives;
        shownMax = max;

        while (hearts.Count < max)
        {
            SpriteRenderer sr = new GameObject("CorCompany").AddComponent<SpriteRenderer>();
            sr.sprite = heartSprite;
            sr.sortingOrder = 35;
            float h = heartSprite != null ? Mathf.Max(0.01f, heartSprite.bounds.size.y) : 1f;
            sr.transform.localScale = Vector3.one * (HeartSize / h);
            hearts.Add(sr);
        }

        for (int i = 0; i < hearts.Count; i++)
        {
            bool full = i < lives;
            SpriteRenderer sr = hearts[i];
            if (full) { sr.sprite = heartSprite; sr.color = Color.white; }
            else if (emptySprite != null) { sr.sprite = emptySprite; sr.color = Color.white; }
            else { sr.sprite = heartSprite; sr.color = new Color(0.15f, 0.1f, 0.1f, 0.55f); } // sense sprite de cor buit: fosc
        }
    }

    void OnDestroy()
    {
        if (label != null) Destroy(label.gameObject);
        if (barBg != null) Destroy(barBg.gameObject);
        if (barFill != null) Destroy(barFill.gameObject);
        foreach (SpriteRenderer sr in hearts) if (sr != null) Destroy(sr.gameObject);
        hearts.Clear();
    }
}
