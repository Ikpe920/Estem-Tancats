using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.Collections;
using UnityEngine.UI;
using Mirror;

public class PlayerHealth : MonoBehaviour
{
    public const int MaxLivesCap = 5;
    [HideInInspector] public float dodgeChance = 0f; // Carquinyolis        // topall de cors (boons i botiga el comparteixen)
    public int maxLives = 3;                 // total de cors (vida) del jugador
    public bool invulnerableWhileDashing = true; // el dash esquiva els cops (es pot desactivar a l'Inspector)
    public float invulnerabilityTime = 1.2f; // temps invulnerable després de rebre un cop

    public static bool GodMode;              // només el posa el mode de prova (DebugMode)
    public static bool IsDying { get; private set; } // la seqüència de mort està en marxa
    // el jugador que ha caigut l'últim (el de la seqüència de mort: la càmera i el cercle negre van cap a ell)
    public static PlayerHealth DyingPlayer { get; private set; }

    // sense recàrrega de domini, el mode de prova no ha de sobreviure a sortir del Play
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { GodMode = false; DyingPlayer = null; }

    [Header("Cooperatiu: caure i reviscolar")]
    public float reviveRadius = 1.6f;      // un company dret a aquesta distància et reviscola
    public float reviveTime = 2.5f;        // segons que ha d'estar al teu costat
    public float reviveDecay = 0.25f;      // el progrés que es perd per segon si el company s'allunya
    public float reviveInvulnerability = 2f; // segons sense rebre mal en tornar a estar dret

    [Header("Mort")]
    public float deathSlowMotion = 0.25f;    // el temps del joc va a aquesta velocitat mentre caus
    public float deathHoldTime = 1.0f;       // segons (reals) de càmera lenta abans del fos
    public float deathFadeTime = 0.8f;       // segons (reals) que tarda a tancar-se el cercle negre

    private int lives;
    private float nextDamageTime;
    private float safeUntil; // invulnerable sense parpelleig (després de guanyar l'última onada)
    private SpriteRenderer spriteRenderer;
    private PlayerMovement movement;
    private PlayerControls controls;
    private Rigidbody2D body;
    private Color baseColor = Color.white;
    private float reviveProgress;   // 0..1 mentre està caigut
    private float revivedUntil;     // invulnerable (i parpellejant) després de reviscolar
    private SpriteRenderer reviveRing, reviveFill; // l'anell de sobre el cap mentre està caigut

    public int CurrentLives => lives;
    public float ReviveProgress => reviveProgress;

    // ---------- EN LÍNIA ----------
    // amfitrió: el jugador remot de veritat ("intermediari"); el posa CoopLocal.MakeProxy
    public bool IsProxy { get; set; }
    bool Proxy => IsProxy && NetworkServer.active;
    // client: el jugador propi és un mirall; els cors, caure i reviscolar els decideix l'amfitrió
    bool Mirror => NetGame.IsPuppetWorld;
    private NetPlayerSync sync;
    NetPlayerSync Sync { get { if (sync == null) sync = GetComponent<NetPlayerSync>(); return sync; } }
    // cooperatiu: el xef ha caigut i espera que un company el reviscoli (ho gestiona PlayerHealth)
    public bool IsDown { get; private set; }
    // 0 = jugador 1 (el principal), 1..3 = els altres en cooperatiu
    public int PlayerIndex { get; set; }
    public event Action<int> OnLivesChanged; // s'avisa cada cop que els cors canvien

    void Awake()
    {
        lives = maxLives;
        IsDying = false;
        PlayerRef.Register(this);
        spriteRenderer = GetComponent<SpriteRenderer>();
        movement = GetComponent<PlayerMovement>();
        body = GetComponent<Rigidbody2D>();
        if (spriteRenderer != null) baseColor = spriteRenderer.color;
    }

    void Start()
    {
        // el jugador principal posa en marxa el cooperatiu local (si ve de la sala, fa sortir el J2)
        if (PlayerIndex == 0) CoopLocal.Ensure();
    }

    PlayerControls Controls
    {
        get { if (controls == null) controls = GetComponent<PlayerControls>(); return controls; }
    }

    // vibració al comandament d'aquest jugador (el jugador 1, com sempre)
    void Rumble(float low, float high, float seconds)
    {
        PlayerControls c = Controls;
        if (c != null) c.Rumble(low, high, seconds);
        else GamepadInput.Rumble(low, high, seconds);
    }

    // el color "normal" del xef (en cooperatiu, cada company té un tint)
    public void SetBaseColor(Color c)
    {
        baseColor = c;
        if (spriteRenderer != null && !IsDown && !IsDying) spriteRenderer.color = c;
    }

    // queda algun altre jugador dret? (si no, caure és perdre la partida)
    bool AnyOtherStanding()
    {
        foreach (PlayerHealth p in PlayerRef.All)
            if (p != null && p != this && !p.IsDown && p.CurrentLives > 0) return true;
        return false;
    }

    // queda algú dret (sigui qui sigui)?
    static bool AnyStanding()
    {
        foreach (PlayerHealth p in PlayerRef.All)
            if (p != null && !p.IsDown && p.CurrentLives > 0) return true;
        return false;
    }

    // cada cop que rep mal, perdi un cor (la quantitat de dany ja no compta)
    public void TakeDamage()
    {
        if (Mirror) return; // en línia ho decideix l'amfitrió (arriba per NetPlayerSync)
        if (lives <= 0 || IsDown) return; // a terra ja no el toquen
        if (Time.time < HazardManager.quietUntil) return; // QUIETS! (la Inspectora): només pot fer mal la multa
        if (GodMode) return;
        if (Time.time < nextDamageTime || Time.time < safeUntil) return; // encara és invulnerable
        if (Time.time < revivedUntil) return; // acaba de reviscolar
        if (invulnerableWhileDashing && movement != null && movement.DashInvulnerable) return;
        if (dodgeChance > 0f && UnityEngine.Random.value < dodgeChance) // Carquinyolis: esquiva el cop
        {
            nextDamageTime = Time.time + 0.4f;
            HazardFx.Popup((Vector2)transform.position + Vector2.up * 1.4f, "ESQUIVAT!", new Color(0.9f, 0.8f, 0.5f), 0.8f);
            Squash.Kick(gameObject, -0.2f, 0.25f);
            return;
        }

        lives--;
        if (ScoreManager.Instance != null) ScoreManager.Instance.NotifyPlayerHit(); // talla la ratxa
        if (!IsProxy)
        {
            Progression.OnPlayerHit(); // per als reptes "sense cops"
            Achievements.LastPlayerHit = Time.time;
        }
        WaveEvents.OnPlayerHit();  // la Ressenya en directe
        // cooperatiu: si queda algun company dret, no es perd: cau a terra i l'han de reviscolar
        bool goDown = lives <= 0 && AnyOtherStanding();
        // el so, la vibració i la sacsejada són de qui rep (un intermediari: a l'ordinador del seu jugador)
        if (!IsProxy)
            using (NetFx.LocalOnly())
            {
                if (lives > 0 || goDown) AudioManager.Play("hurt"); // si és l'últim cor, ja sona la mort
                Rumble(0.6f, 0.5f, 0.22f);
                CameraFX.Shake(0.18f, 0.16f);
            }
        nextDamageTime = Time.time + invulnerabilityTime;
        OnLivesChanged?.Invoke(lives);
        if (lives > 0) HitStop.Do(0.07f, true); // una mica de pausa quan et toquen (encara que just hi hagi hagut un crític)
        if (lives > 0) Squash.Hit(gameObject, 0.32f); // dibuix animat: el xef s'aixafa i rebota

        if (goDown)
        {
            GoDown();
            return;
        }

        if (lives <= 0) LoseRun();
    }

    // l'últim jugador dret ha caigut: es perd la partida (resultat, avís en línia i la caiguda)
    void LoseRun()
    {
        if (IsDying) return;
        // guardem el resultat per a la pantalla de Game Over
        WaveSpawner spawner = WaveSpawner.Instance != null ? WaveSpawner.Instance : FindAnyObjectByType<WaveSpawner>();
        int wave = spawner != null ? spawner.currentWave : 0;
        int points = ScoreManager.Instance != null ? ScoreManager.Instance.totalScore : 0;
        int combo = ScoreManager.Instance != null ? ScoreManager.Instance.MaxCombo : 0;
        RunStats.Save(wave, points, combo);
        if (BossRush.Active) BossRush.Finish(false);
        if (DailyChallenge.Active) DailyChallenge.Finish(false, points);
        if (NetGame.Active) NetCombat.SendRunEnd(false, NetPlayers.SlotOf(gameObject), wave, points, combo);
        StartCoroutine(DeathSequence(spawner));
    }

    // en lloc de saltar de cop a Game Over: càmera lenta, el xef cau i el cercle negre es tanca al seu voltant
    IEnumerator DeathSequence(WaveSpawner spawner)
    {
        IsDying = true;
        DyingPlayer = this;
        HideReviveRing();
        AudioManager.Play("death");
        Rumble(0.9f, 0.7f, 0.6f);

        // ja no hi ha més onades, ni plats, ni victòria
        if (spawner != null) spawner.StopAllCoroutines();

        // el xef deixa de moure's i de disparar, i ja no xoca amb res
        if (movement != null) movement.enabled = false;
        PlayerShooting shooting = GetComponent<PlayerShooting>();
        if (shooting != null) shooting.enabled = false;
        Rigidbody2D rb = GetComponent<Rigidbody2D>();
        if (rb != null) { rb.linearVelocity = Vector2.zero; rb.simulated = false; }

        CameraFX.Shake(0.4f, 0.3f);
        Time.timeScale = deathSlowMotion;

        yield return DeathAnim(transform, spriteRenderer, baseColor);

        Time.timeScale = 1f;
        IsDying = false;
        DyingPlayer = null;
        Iris.LoadScene(SceneNames.GameOver);
    }

    // el xef es torna vermell, gira i s'encongeix; al final, el cercle negre es tanca al seu voltant
    // (en línia pot ser un fantasma: si desapareix, l'animació acaba igualment)
    IEnumerator DeathAnim(Transform target, SpriteRenderer sr, Color from)
    {
        bool irisStarted = false;
        Vector3 startScale = target != null ? target.localScale : Vector3.one;
        Vector3 lastPos = target != null ? target.position : transform.position;
        Color deathColor = new Color(1f, 0.35f, 0.35f, from.a);

        float total = deathHoldTime + deathFadeTime;
        float t = 0f;
        while (t < total)
        {
            t += Time.unscaledDeltaTime;

            float k = Mathf.Clamp01(t / total);
            if (target != null)
            {
                lastPos = target.position;
                if (sr != null) sr.color = Color.Lerp(from, deathColor, Mathf.Clamp01(t * 4f));
                target.localScale = startScale * Mathf.Lerp(1f, 0.6f, k);
                target.rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, 90f, Mathf.SmoothStep(0f, 1f, k)));
            }

            // al final, el cercle negre es tanca al voltant del xef, com als dibuixos antics
            if (!irisStarted && t >= deathHoldTime)
            {
                irisStarted = true;
                Iris.CloseOn(lastPos, Mathf.Max(0.2f, deathFadeTime));
            }

            yield return null;
        }
    }

    // client en línia: l'amfitrió ha perdut la partida; la mateixa caiguda sobre el xef que ha caigut
    public void PlayNetDeath(GameObject target)
    {
        if (IsDying) return;
        StartCoroutine(NetDeathRoutine(target != null ? target : gameObject));
    }

    IEnumerator NetDeathRoutine(GameObject target)
    {
        IsDying = true;
        DyingPlayer = target == gameObject ? this : null;
        HideReviveRing();
        if (target == gameObject)
        {
            Rumble(0.9f, 0.7f, 0.6f);
            if (movement != null) movement.enabled = false;
            PlayerShooting shooting = GetComponent<PlayerShooting>();
            if (shooting != null) shooting.enabled = false;
            if (body != null) { body.linearVelocity = Vector2.zero; body.simulated = false; }
        }
        Time.timeScale = deathSlowMotion;
        SpriteRenderer sr = target.GetComponent<SpriteRenderer>();
        yield return DeathAnim(target.transform, sr, sr != null ? sr.color : Color.white);
        Time.timeScale = 1f;
        IsDying = false;
        DyingPlayer = null;
        Iris.LoadScene(SceneNames.GameOver);
    }

    // client en línia: l'estat que diu l'amfitrió (NetPlayerSync); els efectes per a tothom ja arriben
    // de l'amfitrió, aquí només el que és d'aquest jugador
    public void ApplyNetState(int newLives, bool down, bool quiet = false)
    {
        if (IsDying) return;
        int old = lives;
        bool wasDown = IsDown;
        lives = newLives;
        if (!quiet && (newLives < old || (down && !wasDown))) WaveEvents.OnPlayerHit(); // la Ressenya: aquesta onada t'han tocat
        if (down && !wasDown)
        {
            IsDown = true;
            reviveProgress = 0f;
            if (body != null) { body.linearVelocity = Vector2.zero; body.simulated = false; }
            transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            if (spriteRenderer != null) spriteRenderer.color = DownColor();
            AudioManager.Play("hurt");
            Rumble(0.6f, 0.5f, 0.22f);
            CameraFX.Shake(0.18f, 0.16f);
        }
        else if (!down && wasDown)
        {
            IsDown = false;
            reviveProgress = 0f;
            transform.rotation = Quaternion.identity;
            if (body != null) { body.simulated = true; body.rotation = 0f; body.linearVelocity = Vector2.zero; }
            revivedUntil = Time.time + reviveInvulnerability;
            nextDamageTime = 0f;
            if (spriteRenderer != null) spriteRenderer.color = baseColor;
            HideReviveRing();
        }
        else if (!down && newLives < old && !quiet)
        {
            // un cop: el so, la vibració i el parpelleig són d'aquí
            if (newLives > 0) AudioManager.Play("hurt");
            Rumble(0.6f, 0.5f, 0.22f);
            CameraFX.Shake(0.18f, 0.16f);
            nextDamageTime = Time.time + invulnerabilityTime;
            Progression.OnPlayerHit();
            Achievements.LastPlayerHit = Time.time;
        }
        if (lives != old || down != wasDown) OnLivesChanged?.Invoke(lives);
    }

    // ---------- COOPERATIU: CAURE I REVISCOLAR ----------

    // s'ha quedat sense cors però algun company segueix dret: cau a terra i espera
    void GoDown()
    {
        IsDown = true;
        lives = 0;
        reviveProgress = 0f;
        revivedUntil = 0f;
        // ni es mou, ni xoca, ni el troben els atacs (PlayerRef ja no l'apunta)
        if (body != null) { body.linearVelocity = Vector2.zero; body.simulated = false; }
        transform.rotation = Quaternion.Euler(0f, 0f, 90f); // estirat a terra
        if (spriteRenderer != null) spriteRenderer.color = DownColor();
        Fx.Dust(transform.position);
        Squash.Hit(gameObject, 0.4f);
        HazardFx.Popup((Vector2)transform.position + Vector2.up * 1.4f, PlayerControls.LabelFor(PlayerIndex) + " HA CAIGUT!", new Color(1f, 0.5f, 0.4f), 1.2f);
    }

    Color DownColor()
    {
        return Color.Lerp(baseColor, new Color(0.5f, 0.5f, 0.55f, baseColor.a), 0.65f); // grisós
    }

    // torna a estar dret amb aquests cors (un company l'ha reviscolat o s'ha acabat l'onada)
    public void Revive(int hearts)
    {
        if (!IsDown || IsDying || Mirror) return;
        IsDown = false;
        reviveProgress = 0f;
        lives = Mathf.Clamp(hearts, 1, maxLives);
        transform.rotation = Quaternion.identity;
        if (body != null) { body.simulated = true; body.rotation = 0f; body.linearVelocity = Vector2.zero; }
        CoopLocal.IgnorePlayerCollisions(this); // per si en tornar a simular s'havia perdut
        revivedUntil = Time.time + reviveInvulnerability;
        nextDamageTime = 0f;
        if (spriteRenderer != null) spriteRenderer.color = baseColor;
        HideReviveRing();
        OnLivesChanged?.Invoke(lives);
        AudioManager.Play("heal");
        Fx.Sparkles((Vector2)transform.position + Vector2.up * 0.3f, new Color(1f, 0.95f, 0.5f), 12, 0.7f);
        HazardFx.Popup((Vector2)transform.position + Vector2.up * 1.4f, "REVISCUT!", new Color(0.55f, 1f, 0.6f), 1.2f);
        Squash.Pop(gameObject);
    }

    // en acabar una onada, tots els que són a terra s'aixequen amb un cor
    public static void ReviveAllDown()
    {
        if (IsDying) return;
        foreach (PlayerHealth p in PlayerRef.All)
            if (p != null && p.IsDown) p.Revive(1);
    }

    // a terra: si un company dret és a prop, l'anell s'omple; si s'allunya, es buida a poc a poc
    void UpdateDown()
    {
        if (spriteRenderer != null) spriteRenderer.color = DownColor();
        if (IsDying) { HideReviveRing(); return; }
        if (Mirror)
        {
            // el progrés el porta l'amfitrió
            float p = Sync != null ? Sync.ReviveProgress : 0f;
            bool rising = p > reviveProgress;
            reviveProgress = p;
            DrawReviveRing(rising);
            return;
        }

        // en línia: si el company que quedava dret s'ha desconnectat, ja no queda ningú per reviscolar (es perd)
        if (NetGame.IsHost && !NetGame.RunEnded && !AnyStanding())
        {
            LoseRun();
            return;
        }

        bool helped = false;
        Vector2 me = transform.position;
        foreach (PlayerHealth p in PlayerRef.All)
        {
            if (p == null || p == this || p.IsDown || p.CurrentLives <= 0) continue;
            if (((Vector2)p.transform.position - me).sqrMagnitude <= reviveRadius * reviveRadius) { helped = true; break; }
        }

        if (helped) reviveProgress += Time.deltaTime / Mathf.Max(0.1f, reviveTime);
        else reviveProgress = Mathf.Max(0f, reviveProgress - reviveDecay * Time.deltaTime);

        DrawReviveRing(helped);
        if (reviveProgress >= 1f) Revive(1);
    }

    void DrawReviveRing(bool helped)
    {
        if (reviveRing == null)
        {
            reviveRing = new GameObject("AnellReviure").AddComponent<SpriteRenderer>();
            reviveRing.sprite = Fx.RingBand();
            reviveRing.sortingOrder = 32;
            reviveFill = new GameObject("AnellReviurePle").AddComponent<SpriteRenderer>();
            reviveFill.sprite = HazardFx.Circle();
            reviveFill.sortingOrder = 33;
        }
        reviveRing.enabled = reviveFill.enabled = true;

        Vector2 at = (Vector2)transform.position + Vector2.up * 1.15f;
        // l'anell batega quan ningú l'ajuda, perquè es vegi que espera
        float pulse = helped ? 1f : 1f + 0.08f * Mathf.Sin(Time.time * 6f);
        const float Size = 0.85f;
        reviveRing.transform.position = at;
        reviveRing.transform.localScale = Vector3.one * Size * pulse;
        Color ringCol = PlayerControls.LabelColorFor(PlayerIndex);
        ringCol.a = helped ? 1f : 0.75f;
        reviveRing.color = ringCol;

        // el cercle de dins creix a mesura que s'omple
        reviveFill.transform.position = at;
        reviveFill.transform.localScale = Vector3.one * Size * 0.72f * Mathf.Clamp01(reviveProgress);
        reviveFill.color = new Color(0.55f, 1f, 0.6f, 0.9f);
    }

    void HideReviveRing()
    {
        if (reviveRing != null) reviveRing.enabled = false;
        if (reviveFill != null) reviveFill.enabled = false;
    }

    // canvia els cors màxims i omple la vida (el xef triat ho fa en començar)
    public void SetMaxLives(int n)
    {
        maxLives = Mathf.Clamp(n, 1, MaxLivesCap);
        lives = IsDown ? 0 : maxLives; // a terra no s'aixeca sol: l'han de reviscolar
        OnLivesChanged?.Invoke(lives);
        if (Mirror && Sync != null) Sync.SendMaxLives(maxLives); // l'amfitrió també l'omple
    }

    // amfitrió: un client ha canviat els seus cors màxims sense omplir-los (un plat que en suma)
    public void SetMaxLivesKeep(int n)
    {
        maxLives = Mathf.Clamp(n, 1, MaxLivesCap);
        lives = Mathf.Min(lives, maxLives);
        OnLivesChanged?.Invoke(lives);
    }

    // uns segons sense poder rebre mal (p. ex. en guanyar l'última onada)
    public void GrantInvulnerability(float s)
    {
        safeUntil = Mathf.Max(safeUntil, Time.time + s); // no parpelleja: no t'han tocat
        if (Mirror && Sync != null && Sync.isLocalPlayer) Sync.CmdGrantInvulnerability(s);
    }

    // quan torna a començar la lluita (el cap secret, les hores extres), s'acaba la protecció
    public void ClearInvulnerability() { safeUntil = 0f; }

    // cura un cor (la botiga en dona un per cop)
    public void Heal(int amount)
    {
        if (IsDying) return; // un plat o un conjunt no et pot reviure enmig de la caiguda
        if (IsDown) return;  // a terra només el reviscola un company (o el final de l'onada)
        if (Mirror)
        {
            // la cura la fa l'amfitrió (primer li arriba el topall nou, si n'hi ha)
            if (Sync != null && Sync.isLocalPlayer) { Sync.SyncOwnerNow(); Sync.CmdHeal(amount); }
            return;
        }
        int newLives = Mathf.Min(lives + amount, maxLives);
        if (newLives == lives) return;
        lives = newLives;
        OnLivesChanged?.Invoke(lives);
        AudioManager.Play("heal");
        Fx.Sparkles((Vector2)transform.position + Vector2.up * 0.3f, new Color(0.5f, 1f, 0.55f), 8, 0.5f);
    }

    void OnDestroy()
    {
        PlayerRef.Unregister(this);
        if (DyingPlayer == this) DyingPlayer = null;
        if (IsDying) { IsDying = false; Time.timeScale = 1f; } // per si se surt de l'escena enmig de la mort
        if (reviveRing != null) Destroy(reviveRing.gameObject);
        if (reviveFill != null) Destroy(reviveFill.gameObject);
    }

    void Update()
    {
        if (IsDown) { UpdateDown(); return; } // cooperatiu: a terra, esperant un company

        // parpelleja mentre és invulnerable, així es veu que el cop ja ha comptat
        if (spriteRenderer == null) return;
        if (IsDying) return; // el color el porta la seqüència de mort

        // acaba de reviscolar: parpelleja en blanc (no és un cop)
        if (Time.time < revivedUntil)
        {
            float b = Mathf.PingPong(Time.time * 10f, 1f);
            spriteRenderer.color = Color.Lerp(baseColor, new Color(1f, 1f, 1f, baseColor.a * 0.35f), b);
            return;
        }

        bool invulnerable = lives > 0 && Time.time < nextDamageTime;
        if (!invulnerable)
        {
            spriteRenderer.color = baseColor;
            return;
        }

        float blink = Mathf.PingPong(Time.time * 8f, 1f);
        spriteRenderer.color = Color.Lerp(baseColor, new Color(1f, 0.45f, 0.45f, baseColor.a), blink);
    }
}
