using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.Collections;
using UnityEngine.UI;

public class PlayerHealth : MonoBehaviour
{
    public const int MaxLivesCap = 5;
    [HideInInspector] public float dodgeChance = 0f; // Carquinyolis        // topall de cors (boons i botiga el comparteixen)
    public int maxLives = 3;                 // total de cors (vida) del jugador
    public bool invulnerableWhileDashing = true; // el dash esquiva els cops (es pot desactivar a l'Inspector)
    public float invulnerabilityTime = 1.2f; // temps invulnerable després de rebre un cop

    public static bool GodMode;              // només el posa el mode de prova (DebugMode)
    public static bool IsDying { get; private set; } // la seqüència de mort està en marxa

    // sense recàrrega de domini, el mode de prova no ha de sobreviure a sortir del Play
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { GodMode = false; }

    [Header("Mort")]
    public float deathSlowMotion = 0.25f;    // el temps del joc va a aquesta velocitat mentre caus
    public float deathHoldTime = 1.0f;       // segons (reals) de càmera lenta abans del fos
    public float deathFadeTime = 0.8f;       // segons (reals) que tarda a tancar-se el cercle negre

    private int lives;
    private float nextDamageTime;
    private float safeUntil; // invulnerable sense parpelleig (després de guanyar l'última onada)
    private SpriteRenderer spriteRenderer;
    private PlayerMovement movement;
    private Color baseColor = Color.white;

    public int CurrentLives => lives;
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
        if (spriteRenderer != null) baseColor = spriteRenderer.color;
    }

    // cada cop que rep mal, perdi un cor (la quantitat de dany ja no compta)
    public void TakeDamage()
    {
        if (lives <= 0) return;
        if (GodMode) return;
        if (Time.time < nextDamageTime || Time.time < safeUntil) return; // encara és invulnerable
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
        Progression.OnPlayerHit(); // per als reptes "sense cops"
        WaveEvents.OnPlayerHit();  // la Ressenya en directe
        Achievements.LastPlayerHit = Time.time;
        if (lives > 0) AudioManager.Play("hurt"); // si és l'últim cor, ja sona la mort
        GamepadInput.Rumble(0.6f, 0.5f, 0.22f);
        nextDamageTime = Time.time + invulnerabilityTime;
        OnLivesChanged?.Invoke(lives);
        CameraFX.Shake(0.18f, 0.16f);
        if (lives > 0) HitStop.Do(0.07f, true); // una mica de pausa quan et toquen (encara que just hi hagi hagut un crític)
        if (lives > 0) Squash.Hit(gameObject, 0.32f); // dibuix animat: el xef s'aixafa i rebota

        if (lives <= 0)
        {
            // guardem el resultat per a la pantalla de Game Over
            WaveSpawner spawner = WaveSpawner.Instance != null ? WaveSpawner.Instance : FindAnyObjectByType<WaveSpawner>();
            int wave = spawner != null ? spawner.currentWave : 0;
            int points = ScoreManager.Instance != null ? ScoreManager.Instance.totalScore : 0;
            int combo = ScoreManager.Instance != null ? ScoreManager.Instance.MaxCombo : 0;
            RunStats.Save(wave, points, combo);
            if (BossRush.Active) BossRush.Finish(false);
            if (DailyChallenge.Active) DailyChallenge.Finish(false, points);
            StartCoroutine(DeathSequence(spawner));
        }
    }

    // en lloc de saltar de cop a Game Over: càmera lenta, el xef cau i el cercle negre es tanca al seu voltant
    IEnumerator DeathSequence(WaveSpawner spawner)
    {
        IsDying = true;
        AudioManager.Play("death");
        GamepadInput.Rumble(0.9f, 0.7f, 0.6f);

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

        bool irisStarted = false;
        Vector3 startScale = transform.localScale;
        Color deathColor = new Color(1f, 0.35f, 0.35f, baseColor.a);

        float total = deathHoldTime + deathFadeTime;
        float t = 0f;
        while (t < total)
        {
            t += Time.unscaledDeltaTime;

            // el xef es torna vermell, gira i s'encongeix
            float k = Mathf.Clamp01(t / total);
            if (spriteRenderer != null) spriteRenderer.color = Color.Lerp(baseColor, deathColor, Mathf.Clamp01(t * 4f));
            transform.localScale = startScale * Mathf.Lerp(1f, 0.6f, k);
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, 90f, Mathf.SmoothStep(0f, 1f, k)));

            // al final, el cercle negre es tanca al voltant del xef, com als dibuixos antics
            if (!irisStarted && t >= deathHoldTime)
            {
                irisStarted = true;
                Iris.CloseOn(transform.position, Mathf.Max(0.2f, deathFadeTime));
            }

            yield return null;
        }

        Time.timeScale = 1f;
        IsDying = false;
        Iris.LoadScene(SceneNames.GameOver);
    }

    // canvia els cors màxims i omple la vida (el xef triat ho fa en començar)
    public void SetMaxLives(int n)
    {
        maxLives = Mathf.Clamp(n, 1, MaxLivesCap);
        lives = maxLives;
        OnLivesChanged?.Invoke(lives);
    }

    // uns segons sense poder rebre mal (p. ex. en guanyar l'última onada)
    public void GrantInvulnerability(float s)
    {
        safeUntil = Mathf.Max(safeUntil, Time.time + s); // no parpelleja: no t'han tocat
    }

    // quan torna a començar la lluita (el cap secret, les hores extres), s'acaba la protecció
    public void ClearInvulnerability() { safeUntil = 0f; }

    // cura un cor (la botiga en dona un per cop)
    public void Heal(int amount)
    {
        if (IsDying) return; // un plat o un conjunt no et pot reviure enmig de la caiguda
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
        if (IsDying) { IsDying = false; Time.timeScale = 1f; } // per si se surt de l'escena enmig de la mort
    }

    void Update()
    {
        // parpelleja mentre és invulnerable, així es veu que el cop ja ha comptat
        if (spriteRenderer == null) return;
        if (IsDying) return; // el color el porta la seqüència de mort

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
