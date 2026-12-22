using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using Mirror;

// =====================================================================
//  L'HABILITAT DE CADA XEF (tecla Q o clic dret; al comandament, el botó superior esquerre)
// =====================================================================
//   EL XEF        ONA DE CALOR     esclat de foc al teu voltant: fa mal, empeny i esborra els trets dels clients
//   EL CARNISSER  GANIVETADA       un cop de ganivet a terra davant teu: mal crític enorme i deixa els clients glaçats
//   EL PASTISSER  GLASSA           glaça tots els clients del voltant i deixa el terra gelat
//   EL SUSHIMAN   TALL DE KATANA   travessa la sala d'una estrebada i talla tot el que troba
//   EL PIZZER     FORN DE LLENYA   un anell de flames et segueix: la vora crema i empeny cap enfora, i acaba en fogonada
// Fa més mal com més nivell tens (experiència). El rellotge de recàrrega surt a baix a l'esquerra.
public class ChefAbility : MonoBehaviour
{
    public class Def
    {
        public string name, desc;
        public float cooldown;
        public Color color;
        public Def(string n, string d, float cd, Color c) { name = n; desc = d; cooldown = cd; color = c; }
    }

    // en el mateix ordre que ChefRoster.All
    public static readonly Def[] Defs =
    {
        new Def("ONA DE CALOR", "Esclat de foc al teu voltant: fa mal, empeny i esborra els trets", 10f, new Color(1f, 0.55f, 0.2f)),
        new Def("GANIVETADA", "Cop de ganivet a terra: mal crític enorme i glaça", 9f, new Color(0.9f, 0.3f, 0.3f)),
        new Def("GLASSA", "Glaça els clients del voltant i el terra", 13f, new Color(0.6f, 0.88f, 1f)),
        new Def("TALL DE KATANA", "Travessa la sala d'una estrebada tallant-ho tot", 8f, new Color(0.5f, 0.6f, 1f)),
        new Def("FORN DE LLENYA", "Un anell de foc et segueix: la vora crema i empeny els clients, i acaba en fogonada", 14f, new Color(1f, 0.4f, 0.15f)),
    };

    public static Def For(int chef) { return Defs[Mathf.Clamp(chef, 0, Defs.Length - 1)]; }

    public static string KeyName()
    {
        return GamepadInput.UsingGamepad ? GamepadInput.LeftShoulder() : "Q";
    }

    private int chef;
    private Def def;
    private float readyAt;
    private bool wasReady = true;
    private PlayerMovement movement;
    private Rigidbody2D rb;
    private PlayerControls controls; // els controls d'aquest jugador (en cooperatiu local, cadascú els seus)

    public int Chef => chef;
    // la recàrrega: 0 = acabada de fer servir, 1 = a punt (per al HUD dels companys)
    public float CooldownFraction => def == null || def.cooldown <= 0f ? 1f : 1f - Mathf.Clamp01((readyAt - Time.time) / def.cooldown);
    bool IsMain => controls == null || controls.IsMain;
    public Color AbilityColor => def != null ? def.color : Color.white;

    // HUD
    private Image fill, ring;
    private TextMeshProUGUI keyText, nameText;
    private int shownSecs = -1; // els segons que mostra ara el comptador (-1: la tecla)
    private RectTransform hudRoot;
    private float pop;

    public static void Attach(GameObject player, int chefIndex)
    {
        if (player == null) return;
        ChefAbility a = player.GetComponent<ChefAbility>();
        if (a == null) a = player.AddComponent<ChefAbility>();
        a.chef = chefIndex;
        a.def = For(chefIndex);
    }

    void Start()
    {
        movement = GetComponent<PlayerMovement>();
        rb = GetComponent<Rigidbody2D>();
        controls = GetComponent<PlayerControls>();
        if (def == null) def = For(chef);
        readyAt = Time.time + 3f; // no ja de bon principi
        wasReady = false;
        if (IsMain) BuildHud(); // el rellotge de baix a l'esquerra és del jugador 1 (el dels companys, CoopPlayerUI)
    }

    static int Level => BoonManager.Instance != null ? BoonManager.Instance.ChefLevel : 0;

    // ---------- L'HABILITAT MILLORA AMB EL NIVELL DE XEF (cada 5 nivells, fins al IV) ----------
    //   ONA DE CALOR    II: una segona ona   III: deixa un anell de brases   IV: més gran
    //   GANIVETADA      II: dos ganivets     III: l'esquerda talla en línia   IV: tres ganivets
    //   GLASSA          II: més gran i dura més   III: la cúpula esclata en estelles   IV: glaça més els caps
    //   TALL DE KATANA  II: dos talls en X   III: tres talls en estrella   IV: més llarg i més mal
    //   FORN DE LLENYA  II: dura més   III: més gran   IV: la fogonada final és el doble
    public static int Tier => Mathf.Clamp(1 + Level / 5, 1, 4);
    static readonly string[] Roman = { "", "", " II", " III", " IV" };
    int shownTier = 1;

    void WatchTier()
    {
        if (Tier == shownTier) return;
        shownTier = Tier;
        if (shownTier >= 4) Achievements.Unlock("tier4");
        if (nameText != null) nameText.text = def.name + Roman[shownTier];
        HazardFx.Popup((Vector2)transform.position + Vector2.up * 2.2f, def.name + Roman[shownTier] + "!", def.color, 1.6f);
        AudioManager.Play("set", 0.8f, 1.1f);
        pop = 1f;
    }
    bool Ready => Time.time >= readyAt;

    bool Pressed()
    {
        if (controls != null) return controls.AbilityPressed();
        Keyboard kb = Keyboard.current;
        Mouse ms = Mouse.current;
        Gamepad pad = GamepadInput.ActivePad;
        return (kb != null && kb.qKey.wasPressedThisFrame)
            || (ms != null && ms.rightButton.wasPressedThisFrame)
            || (pad != null && pad.leftShoulder.wasPressedThisFrame);
    }

    void Update()
    {
        UpdateHud();
        WatchTier();
        if (PlayerHealth.IsDying || Time.timeScale < 0.5f || PauseMenu.IsOpen || GamepadInput.CustomScreens > 0) return;

        if (!wasReady && Ready)
        {
            wasReady = true;
            pop = 1f;
            if (IsMain) AudioManager.Play("boon", 0.4f, 1.5f);
        }
        if (!Pressed()) return;
        PlayerHealth hp = GetComponent<PlayerHealth>();
        if (hp != null && hp.IsDown) return; // caigut: no pot fer servir l'habilitat fins que el revisquin
        if (!Ready)
        {
            AudioManager.Play("ui_back", 0.4f);
            return;
        }

        readyAt = Time.time + def.cooldown;
        wasReady = false;
        Stats.Add("abilities");
        if (Stats.Get("abilities") >= 100) Achievements.Unlock("abil100");
        // en línia, els altres ja fan el rètol amb el missatge de l'habilitat
        using (NetFx.LocalOnly()) HazardFx.Popup((Vector2)transform.position + Vector2.up * 1.6f, def.name + "!", def.color, 0.9f);
        if (controls != null) controls.Rumble(0.5f, 0.5f, 0.2f);
        else GamepadInput.Rumble(0.5f, 0.5f, 0.2f);

        Cast c = new Cast
        {
            host = this, owner = this, follow = transform, pos = transform.position,
            aim = Aim(), tier = Tier, area = DishArea.Of(this), body = GetComponent<SpriteRenderer>()
        };
        if (chef != 1) Announce(c, c.pos, c.aim, true); // la ganivetada avisa ganivet a ganivet
        StartCoroutine(Run(chef, c));
    }

    // cap a on apunta el jugador (el ratolí o l'últim tret amb el comandament)
    Vector2 Aim()
    {
        Vector2 aim = Vector2.right;
        PlayerShooting s = GetComponent<PlayerShooting>();
        if (s == null) s = PlayerRef.Shooting;
        if (s != null && s.LastAim.sqrMagnitude > 0.01f) aim = s.LastAim;
        Mouse ms = Mouse.current;
        Camera cam = Camera.main;
        if (IsMain && !GamepadInput.UsingGamepad && ms != null && cam != null)
        {
            Vector2 w = cam.ScreenToWorldPoint(ms.position.ReadValue());
            Vector2 d = w - (Vector2)transform.position;
            if (d.sqrMagnitude > 0.01f) aim = d;
        }
        return aim.normalized;
    }

    // ---------- EN LÍNIA: TOTHOM VEU LES HABILITATS DE TOTHOM ----------
    // Qui fa l'habilitat envia un sol missatge (NetFxKind.Ability) i els altres ordinadors en reprodueixen
    // només la part visual (sense mal, ni empentes, ni sacsejos, ni estadístiques). Per això tots els
    // efectes de les habilitats van dins de NetFx.LocalOnly(): no s'han d'enviar un per un.
    // Missatge: pos = on comença, vec = direcció, a = mida (DishArea), color.r = xef, .g = nivell (I-IV),
    // .b = 1 si s'ha de mostrar el rètol amb el nom, netId = el jugador (per seguir-lo si es mou).

    // una habilitat en marxa (la de veritat o la còpia visual d'un altre jugador)
    sealed class Cast
    {
        public MonoBehaviour host;   // on corren les corrutines
        public ChefAbility owner;    // null: només la part visual (és d'un altre ordinador)
        public Transform follow;     // el xef que la fa (si es mou, l'efecte el segueix); pot ser null
        public Vector2 pos;          // on és (l'última posició coneguda)
        public Vector2 aim;
        public int tier;
        public float area;
        public SpriteRenderer body;  // per a les ombres de la katana
        public bool Vis => owner == null;
        public Vector2 Pos()
        {
            if (follow != null) pos = follow.position;
            return pos;
        }
    }

    void Announce(Cast c, Vector2 pos, Vector2 dir, bool showName)
    {
        NetFx.Send(NetFxKind.Ability, pos, dir, c.area, 0f,
            new Color32((byte)chef, (byte)c.tier, (byte)(showName ? 1 : 0), 255), null, NetFx.IdOf(gameObject));
    }

    static AbilityFxRunner runner;

    // reprodueix la part visual de l'habilitat d'un altre jugador (des de NetFx.Apply)
    public static void PlayRemote(Vector2 pos, Vector2 dir, float area, Color32 info, uint netId)
    {
        int chef = Mathf.Clamp(info.r, 0, Defs.Length - 1);
        Transform follow = null;
        SpriteRenderer body = null;
        NetworkIdentity ni = null;
        if (netId != 0)
        {
            if (NetworkServer.active) NetworkServer.spawned.TryGetValue(netId, out ni);
            else NetworkClient.spawned.TryGetValue(netId, out ni);
        }
        if (ni != null)
        {
            follow = ni.transform;
            body = ni.GetComponent<SpriteRenderer>();
        }
        if (runner == null) runner = new GameObject("HabilitatsEnLinia").AddComponent<AbilityFxRunner>();
        Cast c = new Cast
        {
            host = runner, owner = null, pos = pos,
            follow = chef == 3 ? null : follow, // la katana va de punt a punt (el fantasma ja s'hi mourà)
            aim = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right,
            tier = Mathf.Clamp(info.g, 1, 4),
            area = Mathf.Clamp(area, 0.3f, 3f),
            body = body
        };
        Def d = Defs[chef];
        using (NetFx.LocalOnly())
            if (info.b == 1) HazardFx.Popup(pos + Vector2.up * 1.6f, d.name + "!", d.color, 0.9f);
        if (chef == 1) runner.StartCoroutine(Cleaver(c, pos, c.aim));
        else runner.StartCoroutine(Run(chef, c));
    }

    static IEnumerator Run(int chef, Cast c)
    {
        switch (chef)
        {
            case 1: return Ganivetada(c);
            case 2: return Glassa(c);
            case 3: return Katana(c);
            case 4: return Forn(c);
            default: return OnaDeCalor(c);
        }
    }

    // ---------- LES HABILITATS ----------
    // c.Vis: és la còpia visual de l'habilitat d'un altre jugador (en línia): res de mal ni de jugabilitat.

    // ONA DE CALOR: una ona de flames que s'expandeix des del xef; esborra els trets que toca
    static IEnumerator OnaDeCalor(Cast c)
    {
        int waves = c.tier >= 2 ? 2 : 1;
        float r = 3.5f * c.area * (c.tier >= 4 ? 1.3f : 1f);
        int dmg = c.Vis ? 0 : 6 + 2 * Level + DishUtil.BonusOf(c.owner);
        if (!c.Vis) using (NetFx.LocalOnly()) CameraFX.Shake(0.2f, 0.18f);
        for (int w = 0; w < waves; w++)
        {
            Vector2 p = c.Pos();
            using (NetFx.LocalOnly())
            {
                AudioManager.Play("explosion", 0.5f, 1.3f - w * 0.15f);
                Fx.Shockwave(p, r, new Color(1f, 0.6f, 0.25f));
            }
            if (!c.Vis) DishUtil.HitCircle(p, r, w == 0 ? dmg : dmg / 2 + 1, 10f, DmgKind.Fire);
            const int N = 18;
            for (float t = 0f; t < 0.35f; t += Time.deltaTime)
            {
                float rr = r * (t / 0.35f);
                for (int i = 0; i < N; i++)
                {
                    float a = (i * 360f / N + w * 10f) * Mathf.Deg2Rad;
                    if (Random.value < 0.55f) Fx.FlameAt(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr, Mathf.Lerp(0.5f, 0.85f, t / 0.35f), 0.4f);
                }
                // els trets dels clients que l'ona toca es fonen (les espurnes sí que s'envien: la còpia no ho fa)
                if (!c.Vis || NetworkServer.active) // la còpia a l'amfitrió fon els trets de debò (els del client només es veuen)
                    foreach (EnemyProjectile ep in EnemyProjectile.ActiveCopy())
                        if (ep != null && Vector2.Distance(ep.transform.position, p) <= rr + 0.4f)
                        {
                            Fx.Sparkles(ep.transform.position, new Color(1f, 0.8f, 0.4f), 3, 0.3f);
                            EnemyProjectile.Kill(ep);
                        }
                yield return null;
            }
            if (w + 1 < waves) yield return new WaitForSeconds(0.25f);
        }
        // III: deixa un anell de brases que crema uns segons
        if (c.tier >= 3)
        {
            Vector2 p = c.Pos();
            for (float t = 0f; t < 3f; t += 0.3f)
            {
                for (int i = 0; i < 10; i++)
                {
                    float a = (i * 36f + t * 40f) * Mathf.Deg2Rad;
                    Fx.Flames(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 0.9f, 0.3f, 0.6f);
                }
                if (!c.Vis) DishUtil.HitCircle(p, r, 1 + Level / 4, 0f, DmgKind.Fire);
                yield return new WaitForSeconds(0.3f);
            }
        }
    }

    // GANIVETADA: un ganivet gegant cau del cel i es clava a terra davant teu
    // (només la fa el jugador de veritat: tria els objectius i avisa els altres ganivet a ganivet)
    static IEnumerator Ganivetada(Cast c)
    {
        int knives = c.tier >= 4 ? 3 : c.tier >= 2 ? 2 : 1;
        // els objectius: primer el cap (si n'hi ha), després els clients més propers
        Vector2 me = c.Pos();
        var targets = new List<Enemy>();
        foreach (Enemy e in Enemy.All)
            if (e != null && !e.IsDead && e.isBoss && Vector2.Distance(e.transform.position, me) < 14f) targets.Add(e);
        var near = new List<Enemy>();
        foreach (Enemy e in Enemy.All)
            if (e != null && !e.IsDead && !e.isBoss && Vector2.Distance(e.transform.position, me) < 10f) near.Add(e);
        near.Sort((a, b) => Vector2.Distance(a.transform.position, me).CompareTo(Vector2.Distance(b.transform.position, me)));
        targets.AddRange(near);
        Vector2 aim = c.aim;
        for (int k = 0; k < knives; k++)
        {
            Vector2 p;
            if (targets.Count > 0)
            {
                Enemy t = targets[Mathf.Min(k, targets.Count - 1)];
                p = t != null ? (Vector2)t.transform.position : me + aim * 2.4f;
                if (k >= targets.Count) p += Random.insideUnitCircle.normalized * 1.6f; // si hi ha menys objectius que ganivets
            }
            else p = me + (Vector2)(Quaternion.Euler(0f, 0f, knives == 1 ? 0f : (k - (knives - 1) / 2f) * 50f) * aim) * 2.4f;
            Vector2 dir = p - me;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : aim;
            if (c.owner != null) c.owner.Announce(c, p, dir, k == 0);
            c.host.StartCoroutine(Cleaver(c, p, dir));
            yield return new WaitForSeconds(0.12f);
        }
    }

    static Sprite knife;

    static IEnumerator Cleaver(Cast c, Vector2 p, Vector2 dir)
    {
        float r = 2.2f * c.area;
        if (knife == null) knife = Resources.Load<Sprite>("Projectiles/Ganivet");
        // l'ombra a terra i el ganivet que cau (la punta cap avall)
        SpriteRenderer shadow = HazardFx.MakeCircle(p, 0.8f, new Color(0f, 0f, 0f, 0.15f), -2);
        GameObject go = new GameObject("Ganivetada");
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = knife != null ? knife : HazardFx.Square();
        sr.sortingOrder = 25;
        go.transform.localScale = Vector3.one * 3f;
        go.transform.rotation = Quaternion.Euler(0f, 0f, -90f + Random.Range(-8f, 8f));
        for (float t = 0f; t < 0.22f; t += Time.deltaTime)
        {
            float k = t / 0.22f;
            go.transform.position = p + Vector2.up * (7f * (1f - k * k) + 1.2f);
            if (shadow != null) shadow.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 2.2f, k);
            yield return null;
        }
        go.transform.position = p + Vector2.up * 1.2f;
        if (shadow != null) Destroy(shadow.gameObject);

        // el cop: esquerdes a terra, ona, pols i espurnes
        using (NetFx.LocalOnly())
        {
            Fx.Shockwave(p, r, new Color(1f, 0.85f, 0.8f));
            Fx.Dust(p);
            Fx.Hit(p, Vector2.down, true);
            for (int i = 0; i < 5; i++)
            {
                Vector2 cd = Random.insideUnitCircle.normalized;
                SpriteRenderer crack = BossFx.Line(p, cd, Random.Range(1f, 2f), 0.12f, new Color(0.15f, 0.08f, 0.06f, 0.8f), "Esquerda");
                crack.sortingOrder = -1;
                Destroy(crack.gameObject, 1.2f);
            }
            if (!c.Vis)
            {
                CameraFX.Shake(0.3f, 0.3f);
                HitStop.Do(0.06f);
            }
            AudioManager.Play("crit", 0.9f, 0.7f);
            AudioManager.Play("table", 0.8f, 0.6f);
        }
        int dmg = c.Vis ? 0 : 14 + 4 * Level + 2 * DishUtil.BonusOf(c.owner);
        if (!c.Vis)
        {
            List<Collider2D> hits = Phys.Circle(p, r);
            for (int i = 0; i < hits.Count; i++)
            {
                Enemy e = hits[i] != null ? hits[i].GetComponentInParent<Enemy>() : null;
                if (e == null || e.IsDead) continue;
                DamageKind.Hit(e, dmg, DmgKind.Crit, true);
                if (!e.IsDead) e.Freeze(e.isBoss ? 0.4f : 1.2f);
            }
            Phys.Release(hits);
        }
        // III: l'esquerda continua endavant i talla en línia
        if (c.tier >= 3)
        {
            for (int s = 1; s <= 4; s++)
            {
                Vector2 q = p + dir * (s * 1.2f);
                using (NetFx.LocalOnly())
                {
                    Fx.Dust(q);
                    Fx.Hit(q, dir, false);
                }
                if (!c.Vis)
                {
                    List<Collider2D> h2 = Phys.Circle(q, 0.9f);
                    for (int i = 0; i < h2.Count; i++)
                    {
                        Enemy e = h2[i] != null ? h2[i].GetComponentInParent<Enemy>() : null;
                        if (e != null && !e.IsDead) DamageKind.Hit(e, dmg / 2, DmgKind.Crit, true);
                    }
                    Phys.Release(h2);
                }
                yield return new WaitForSeconds(0.05f);
            }
        }
        // el ganivet es queda clavat una estona i s'esvaeix
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            if (go == null) yield break;
            sr.color = new Color(1f, 1f, 1f, t < 0.4f ? 1f : 1f - (t - 0.4f) / 0.2f);
            yield return null;
        }
        Destroy(go);
    }

    // GLASSA: una cúpula de gel es forma al teu voltant i glaça els clients
    static IEnumerator Glassa(Cast c)
    {
        Vector2 p = c.Pos();
        float r = 4.5f * c.area * (c.tier >= 2 ? 1.2f : 1f);
        float freeze = c.tier >= 2 ? 3f : 2.2f;
        float bossFreeze = c.tier >= 4 ? 1.6f : 0.8f;
        using (NetFx.LocalOnly())
        {
            Fx.FrostBurst(p, r * 0.6f);
            FrostZone.Spawn(p, r * 0.8f, 0.5f, c.tier >= 2 ? 5f : 3.5f, c.Vis); // la còpia no frena ningú
            AudioManager.Play("crit", 0.7f, 1.5f);
            if (!c.Vis) CameraFX.Shake(0.15f, 0.12f);
        }

        // la cúpula: una corona de gel que creix
        SpriteRenderer dome = HazardFx.MakeCircle(p, r, new Color(0.75f, 0.92f, 1f, 0.9f), -1);
        dome.sprite = Fx.RingBand();
        SpriteRenderer fill = HazardFx.MakeCircle(p, r, new Color(0.7f, 0.9f, 1f, 0.12f), -2);
        Destroy(dome.gameObject, 3f); Destroy(fill.gameObject, 3f);
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            float k = t / 0.3f;
            if (dome == null || fill == null) yield break;
            dome.transform.localScale = fill.transform.localScale = Vector3.one * r * 2f * Mathf.Lerp(0.2f, 1f, 1f - (1f - k) * (1f - k));
            if (Random.value < 0.6f) Fx.Snowflake(p + Random.insideUnitCircle * r);
            yield return null;
        }
        int dmg = c.Vis ? 0 : 4 + Level + DishUtil.BonusOf(c.owner);
        if (!c.Vis)
        {
            List<Collider2D> hits = Phys.Circle(p, r);
            for (int i = 0; i < hits.Count; i++)
            {
                Enemy e = hits[i] != null ? hits[i].GetComponentInParent<Enemy>() : null;
                if (e == null || e.IsDead) continue;
                DamageKind.Hit(e, dmg, DmgKind.Ice);
                if (!e.IsDead) e.Freeze(e.isBoss ? bossFreeze : freeze);
            }
            Phys.Release(hits);
        }
        // la cúpula brilla i es va fonent
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            if (dome == null) yield break;
            dome.color = new Color(0.75f, 0.92f, 1f, 0.9f * (1f - t / 1.5f) + 0.1f * Mathf.Sin(t * 20f));
            if (Random.value < 0.3f) Fx.Sparkle(p + Random.insideUnitCircle.normalized * r, new Color(0.85f, 0.97f, 1f));
            yield return null;
        }
        // III: la cúpula esclata en estelles que tornen a fer mal
        if (c.tier >= 3)
        {
            using (NetFx.LocalOnly())
            {
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 30f * Mathf.Deg2Rad;
                    Fx.IceShatter(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, 3);
                }
                Fx.FrostBurst(p, r * 0.5f);
                AudioManager.Play("box_break", 0.7f, 1.6f);
            }
            if (!c.Vis) DishUtil.HitCircle(p, r, dmg, 0f, DmgKind.Ice);
        }
        if (dome != null) Destroy(dome.gameObject);
        if (fill != null) Destroy(fill.gameObject);
    }

    // TALL DE KATANA: una estrebada que travessa la sala; un instant després, els clients tallats cauen
    static IEnumerator Katana(Cast c)
    {
        int cuts = c.tier >= 3 ? 3 : c.tier >= 2 ? 2 : 1;
        float length = c.tier >= 4 ? 7.5f : 6f;
        int dmg = c.Vis ? 0 : 10 + 3 * Level + 2 * DishUtil.BonusOf(c.owner) + (c.tier >= 4 ? 6 : 0);
        Vector2 aim = c.aim;
        Vector2 ac = HazardManager.ArenaCenter;
        Vector2 half = HazardManager.ArenaSize * 0.5f - Vector2.one * 1.2f;
        SpriteRenderer body = c.body;
        var hitAll = new List<Enemy>();
        for (int k = 0; k < cuts; k++)
        {
            Vector2 dir = Quaternion.Euler(0f, 0f, k == 0 ? 0f : (k == 1 ? 135f : -135f)) * aim; // en X o en estrella
            Vector2 from = c.Pos();
            Vector2 to = from + dir * length;
            to.x = Mathf.Clamp(to.x, ac.x - half.x, ac.x + half.x);
            to.y = Mathf.Clamp(to.y, ac.y - half.y, ac.y + half.y);

            // ombres del xef al llarg del camí
            if (body != null)
                for (int i = 0; i < 6; i++)
                {
                    GameObject g = new GameObject("OmbraKatana");
                    g.transform.position = Vector2.Lerp(from, to, i / 5f);
                    g.transform.localScale = body.transform.localScale;
                    SpriteRenderer gs = g.AddComponent<SpriteRenderer>();
                    gs.sprite = body.sprite;
                    gs.flipX = body.flipX;
                    gs.color = new Color(0.6f, 0.7f, 1f, 0.5f - i * 0.06f);
                    gs.sortingOrder = body.sortingOrder - 1;
                    Destroy(g, 0.25f);
                }
            // el tall: una línia blanca amb vora daurada
            Vector2 seg = to - from;
            float len = seg.magnitude;
            SpriteRenderer glow = BossFx.Line(from, seg.normalized, len, 0.6f, new Color(1f, 0.85f, 0.4f, 0.6f), "TallVora");
            SpriteRenderer line = BossFx.Line(from, seg.normalized, len, 0.22f, Color.white, "Tall");
            glow.sortingOrder = 29; line.sortingOrder = 30;
            Destroy(glow.gameObject, 0.4f); Destroy(line.gameObject, 0.4f);
            using (NetFx.LocalOnly()) Fx.Dust(from);
            if (c.owner != null)
            {
                if (c.owner.rb != null) c.owner.rb.position = to; else c.owner.transform.position = to;
            }
            c.pos = to; // la còpia visual continua des d'aquí (la de veritat ho llegeix del xef)
            using (NetFx.LocalOnly())
            {
                Fx.Dust(to);
                AudioManager.Play("dash", 0.9f, 1.4f + k * 0.1f);
            }
            foreach (Enemy e in Enemy.All.ToArray())
            {
                if (e == null || e.IsDead || hitAll.Contains(e)) continue;
                Vector2 q = (Vector2)e.transform.position - from;
                float t = len > 0.01f ? Mathf.Clamp(Vector2.Dot(q, seg) / (len * len), 0f, 1f) : 0f;
                if (Vector2.Distance(e.transform.position, from + seg * t) > 1.3f) continue;
                hitAll.Add(e);
            }
            yield return new WaitForSeconds(0.08f);
        }
        using (NetFx.LocalOnly()) HazardFx.Popup(c.Pos() + Vector2.up * 1.6f, "ZAS!", Color.white, 0.6f);
        // un instant de silenci... i els clients tallats cauen
        yield return new WaitForSeconds(0.18f);
        foreach (Enemy e in hitAll)
        {
            if (e == null || e.IsDead) continue;
            Vector2 ep = e.transform.position;
            SpriteRenderer cut = BossFx.Line(ep - new Vector2(0.6f, -0.3f), new Vector2(1f, -0.5f).normalized, 1.4f, 0.1f, Color.white, "TallClient");
            cut.sortingOrder = 31;
            Destroy(cut.gameObject, 0.15f);
            using (NetFx.LocalOnly()) Fx.Hit(ep, Vector2.right, true);
            if (!c.Vis) DamageKind.Hit(e, dmg, DmgKind.None);
        }
        if (!c.Vis) using (NetFx.LocalOnly()) CameraFX.Shake(0.15f, 0.15f);
    }

    // EL FORN DE LLENYA: un anell de flames que s'encén al teu voltant i et segueix.
    // - La vora és un mur de foc: els clients que la travessen es cremen i surten empesos cap enfora.
    // - A dins, el caliu també crema (menys).
    // - En acabar, l'anell esclata cap enfora en una fogonada.
    static IEnumerator Forn(Cast c)
    {
        float Dur = c.tier >= 2 ? 5.5f : 4.5f;
        const int Points = 14;
        float r = 2.8f * c.area * (c.tier >= 3 ? 1.25f : 1f);
        int ringDmg = c.Vis ? 0 : 3 + Level / 2 + DishUtil.BonusOf(c.owner);     // la vora (el mur de foc)
        int coreDmg = c.Vis ? 0 : 1 + Level / 4 + DishUtil.BonusOf(c.owner) / 2; // el caliu de dins

        Vector2 start = c.Pos();
        using (NetFx.LocalOnly())
        {
            AudioManager.Play("explosion", 0.45f, 0.65f);
            AudioManager.Play("fuse", 0.8f, 0.8f);
            Fx.Shockwave(start, r, new Color(1f, 0.55f, 0.15f));
        }

        // el terra: el caliu a dins i una vora més encesa
        // una corona encesa a la vora (no un disc pla) i, a dins, només una mica d'escalfor
        SpriteRenderer edge = HazardFx.MakeCircle(start, r, new Color(1f, 0.5f, 0.1f, 0.85f), -2);
        edge.sprite = Fx.RingBand();
        SpriteRenderer core = HazardFx.MakeCircle(start, r * 0.9f, new Color(1f, 0.55f, 0.15f, 0.07f), -3);
        Destroy(edge.gameObject, Dur + 1f);
        Destroy(core.gameObject, Dur + 1f);

        var nextHit = new Dictionary<Enemy, float>();
        float spin = Random.Range(0f, 360f);
        float nextFx = 0f, nextDmg = 0f;
        for (float t = 0f; t < Dur; t += Time.deltaTime)
        {
            Vector2 p = c.Pos();
            // s'encén: l'anell creix de dins cap enfora durant 0,3 s
            float grow = Mathf.Clamp01(t / 0.3f);
            float rr = r * Mathf.Lerp(0.3f, 1f, 1f - (1f - grow) * (1f - grow));
            float pulse = 1f + 0.04f * Mathf.Sin(t * 12f);
            if (edge != null) { edge.transform.position = p; edge.transform.localScale = Vector3.one * rr * 2f * pulse; edge.color = new Color(1f, 0.5f + 0.1f * Mathf.Sin(t * 7f), 0.1f, 0.75f + 0.15f * Mathf.Sin(t * 9f)); }
            if (core != null) { core.transform.position = p; core.transform.localScale = Vector3.one * rr * 1.76f; }

            // les flames de la vora, que giren a poc a poc
            spin += 70f * Time.deltaTime;
            if (t >= nextFx)
            {
                nextFx = t + 0.12f;
                // flames grosses, una a cada punt de la vora (com un cercle d'espelmes enceses)
                for (int i = 0; i < Points; i++)
                {
                    float a = (spin + i * 360f / Points) * Mathf.Deg2Rad;
                    Fx.FlameAt(p + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr, Random.Range(0.75f, 1.05f));
                }
                if (Random.value < 0.3f) Fx.Flames(p + Random.insideUnitCircle.normalized * rr, 0.3f, 1f); // alguna espurna i fum
            }

            // el mal: cada client, com a molt cada 0,3 s
            if (!c.Vis && t >= nextDmg && grow >= 1f)
            {
                nextDmg = t + 0.1f;
                List<Collider2D> hits = Phys.Circle(p, rr + 0.5f);
                for (int i = 0; i < hits.Count; i++)
                {
                    Enemy e = hits[i] != null ? hits[i].GetComponentInParent<Enemy>() : null;
                    if (e == null || e.IsDead) continue;
                    float when;
                    if (nextHit.TryGetValue(e, out when) && t < when) continue;
                    nextHit[e] = t + 0.3f;
                    Vector2 out_ = (Vector2)e.transform.position - p;
                    float d = out_.magnitude;
                    bool onRing = d > rr - 0.7f; // a la vora: el mur de foc
                    DamageKind.Hit(e, onRing ? ringDmg : coreDmg, DmgKind.Fire);
                    if (onRing && !e.IsDead && !e.isBoss) e.Knockback(d > 0.01f ? out_ : Random.insideUnitCircle, 9f, 0.18f);
                }
                Phys.Release(hits);
            }
            yield return null;
        }

        // la fogonada final: l'anell esclata cap enfora
        Vector2 end = c.Pos();
        using (NetFx.LocalOnly())
        {
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                for (int k = 0; k < 3; k++) Fx.FlameJet(end + dir * r * 0.7f, dir, 2f, 12f, 1f);
            }
            Fx.Shockwave(end, r * 1.3f, new Color(1f, 0.5f, 0.12f));
            Fx.Scorch(end, r, 1f);
            if (!c.Vis) CameraFX.Shake(0.2f, 0.18f);
            AudioManager.Play("explosion", 0.6f, 0.9f);
        }
        if (!c.Vis) DishUtil.HitCircle(end, r + 1f, (ringDmg + 2) * (c.tier >= 4 ? 2 : 1), 8f, DmgKind.Fire);
        if (edge != null) Destroy(edge.gameObject);
        if (core != null) Destroy(core.gameObject);
    }


    // ---------- EL RELLOTGE (a baix a l'esquerra) ----------

    void BuildHud()
    {
        GameObject go = new GameObject("HabilitatXef", typeof(Canvas), typeof(CanvasScaler));
        Canvas cv = go.GetComponent<Canvas>();
        cv.renderMode = RenderMode.ScreenSpaceOverlay;
        cv.sortingOrder = 35;
        CanvasScaler cs = go.GetComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.matchWidthOrHeight = 0.5f;
        cs.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        GameObject r = new GameObject("Rellotge", typeof(RectTransform), typeof(Image));
        hudRoot = r.GetComponent<RectTransform>();
        hudRoot.SetParent(go.transform, false);
        hudRoot.anchorMin = hudRoot.anchorMax = new Vector2(0f, 0f);
        hudRoot.sizeDelta = new Vector2(96f, 96f);
        hudRoot.anchoredPosition = new Vector2(120f, 160f);
        ring = r.GetComponent<Image>();
        ring.sprite = HazardFx.Circle();
        ring.color = new Color(0.12f, 0.08f, 0.09f, 0.9f);
        ring.raycastTarget = false;

        GameObject f = new GameObject("Carrega", typeof(RectTransform), typeof(Image));
        RectTransform frt = f.GetComponent<RectTransform>();
        frt.SetParent(hudRoot, false);
        frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
        frt.offsetMin = new Vector2(7f, 7f); frt.offsetMax = new Vector2(-7f, -7f);
        fill = f.GetComponent<Image>();
        fill.sprite = HazardFx.Circle();
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Radial360;
        fill.fillOrigin = (int)Image.Origin360.Top;
        fill.raycastTarget = false;

        keyText = Text(hudRoot, 34f, Vector2.zero, new Vector2(96f, 96f));
        nameText = Text(hudRoot, 18f, new Vector2(0f, -64f), new Vector2(220f, 28f));
        nameText.text = def.name;
        nameText.color = UIStyle.Gold;
    }

    static TextMeshProUGUI Text(RectTransform parent, float size, Vector2 pos, Vector2 box)
    {
        GameObject g = new GameObject("Text", typeof(RectTransform));
        RectTransform rt = g.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = box;
        rt.anchoredPosition = pos;
        TextMeshProUGUI t = g.AddComponent<TextMeshProUGUI>();
        if (TMP_Settings.defaultFontAsset != null) t.font = TMP_Settings.defaultFontAsset;
        t.fontSize = size;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        UIStyle.Outline(t);
        return t;
    }

    void UpdateHud()
    {
        if (hudRoot == null || def == null) return;
        float left = Mathf.Max(0f, readyAt - Time.time);
        float k = 1f - Mathf.Clamp01(left / def.cooldown);
        fill.fillAmount = k;
        fill.color = Ready ? def.color : new Color(def.color.r * 0.5f, def.color.g * 0.5f, def.color.b * 0.5f, 0.9f);
        if (Ready) { keyText.text = KeyName(); shownSecs = -1; }
        else
        {
            // el número només es refà quan canvia (no un text nou a cada fotograma)
            int secs = Mathf.CeilToInt(left);
            if (secs != shownSecs) { shownSecs = secs; keyText.text = secs.ToString(); }
        }
        pop = Mathf.MoveTowards(pop, 0f, Time.unscaledDeltaTime * 2f);
        float pulse = Ready ? 1f + 0.04f * Mathf.Sin(Time.unscaledTime * 5f) : 1f;
        hudRoot.localScale = Vector3.one * (pulse + 0.35f * pop);
        bool show = !PlayerHealth.IsDying;
        if (hudRoot.gameObject.activeSelf != show) hudRoot.gameObject.SetActive(show);
    }

    void OnDestroy()
    {
        if (hudRoot != null) Destroy(hudRoot.parent.gameObject);
    }
}

// on corren les còpies visuals de les habilitats dels altres jugadors (en línia)
public class AbilityFxRunner : MonoBehaviour { }
