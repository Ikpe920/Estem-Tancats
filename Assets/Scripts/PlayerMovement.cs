using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerMovement : MonoBehaviour
{
    public float speed = 5f;

    [HideInInspector] public Vector2 externalPush; // el vent
    [HideInInspector] public float slipUntil;      // terra relliscós fins aquest moment
    public float slipAcceleration = 7f;            // com més baix, més llisca

    private Rigidbody2D rb;
    private PlayerControls controls; // d'on llegeix el teclat / comandament d'aquest jugador
    private PlayerHealth health;
    private SpriteRenderer spriteRenderer;
    private Camera cam;
    private Vector2 input;
    private Vector2 knockbackVelocity;
    private float knockbackUntil;

    // estat del dash
    private bool isDashing;
    private float dashEndTime;
    private float nextDashTime;
    private Vector2 dashDirection;
    private Vector2 facing = Vector2.down; // ultima direccio on ha mirat el jugador
    private float afterImageTimer;
    private float dashBufferedUntil;       // un dash premut una mica abans d'hora es fa igualment
    const float DashBuffer = 0.12f;

    public float dashSpeed = 16f;          // velocitat del dash
    public float dashDuration = 0.18f;     // durada del dash en segons
    public float dashCooldown = 1f;        // temps minim entre dos dashes
    public bool dashTowardsMouse = false;  // el dash va cap al ratoli en lloc de cap on es mou
    public bool showAfterImages = true;    // mostra les esteles del dash
    public Color afterImageColor = new Color(1f, 0.85f, 0.35f, 0.6f);
    public float afterImageInterval = 0.02f; // temps entre estela i estela
    public float afterImageLifetime = 0.25f; // durada de cada estela
    public Sprite spriteUp;    // sprite del xef mirant amunt
    public Sprite spriteDown;  // sprite del xef mirant avall
    public Sprite spriteLeft;  // sprite del xef mirant a l'esquerra
    public Sprite spriteRight; // sprite del xef mirant a la dreta

    // Dash picant (conjunt): recupera una mica de recàrrega del dash
    public void ReduceDashCooldown(float seconds)
    {
        nextDashTime = Mathf.Max(Time.time, nextDashTime - seconds);
    }

    public bool IsDashing => isDashing;
    // invulnerable mentre fa el dash i 0,3 s després d'arribar (si no, el cop just a l'arribada et tocava)
    public bool DashInvulnerable => isDashing || Time.time < dashEndTime + 0.3f || Time.time < remoteDashUntil;

    // en línia, a l'amfitrió: el jugador remot ha fet un dash al seu ordinador (NetPlayerSync.CmdDash)
    private float remoteDashUntil;
    public void RemoteDash(float seconds) { remoteDashUntil = Time.time + seconds + 0.3f; }
    public bool CanDash => Time.time >= nextDashTime;
    public float DashCooldownRemaining => Mathf.Max(0f, nextDashTime - Time.time);

    void Awake()
    {
        if (GetComponent<WalkAnimator>() == null) gameObject.AddComponent<WalkAnimator>(); // animació de caminar
        controls = GetComponent<PlayerControls>();
        if (controls == null) controls = gameObject.AddComponent<PlayerControls>();
        health = GetComponent<PlayerHealth>();
        rb = GetComponent<Rigidbody2D>();
        // la física va a 50 Hz i la pantalla a més: sense interpolació el jugador va a tirones
        if (rb != null) rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        spriteRenderer = GetComponent<SpriteRenderer>();
        cam = Camera.main;
        UpdateFacingSprite();
    }

    // cooperatiu: caigut a terra, esperant que el reviscolin
    bool Down => health != null && health.IsDown;

    void Update()
    {
        if (Down)
        {
            // no es mou ni fa dash (i no es guarda cap dash per quan el reviscolin)
            input = Vector2.zero;
            isDashing = false;
            dashBufferedUntil = 0f;
            return;
        }

        input = ReadMoveInput().normalized; // perquè en diagonal no vagi més ràpid
        // en línia el joc no s'atura: amb la pausa o una pantalla pròpia oberta, el xef es queda quiet
        if (NetGame.Active && (PauseMenu.IsOpen || GamepadInput.CustomScreens > 0)) input = Vector2.zero;

        if (input != Vector2.zero && input != facing)
        {
            facing = input;
            UpdateFacingSprite();
        }

        UpdateDash();
    }
    // moviment amb el nou Input System: WASD, fletxes i joystick esquerre
    // (els jugadors 2-4 només amb el seu comandament: ho decideix PlayerControls)
    Vector2 ReadMoveInput()
    {
        return controls != null ? controls.Move() : Vector2.zero;
    }

    public void Knockback(Vector2 direction, float force, float duration)
    {
        // en línia, a l'amfitrió: l'empenta d'un jugador remot la fa el seu ordinador
        if (health != null && health.IsProxy && NetGame.IsHost)
        {
            NetPlayerSync s = GetComponent<NetPlayerSync>();
            if (s != null) s.SendKnockback(direction, force, duration);
            return;
        }
        knockbackVelocity = direction.normalized * force;
        knockbackUntil = Time.time + duration;
    }

    void FixedUpdate()
    {
        if (Down)
        {
            rb.linearVelocity = Vector2.zero; // a terra no el mou res
            return;
        }

        if (isDashing)
        {
            rb.linearVelocity = dashDirection * dashSpeed;
            return;
        }

        if (Time.time < knockbackUntil)
        {
            rb.linearVelocity = knockbackVelocity;
            return;
        }
        Vector2 target = input * speed + externalPush;

        if (Time.time < slipUntil)
        {
            // terra relliscós: la velocitat canvia a poc a poc (inèrcia)
            rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, target, slipAcceleration * Time.fixedDeltaTime);
        }
        else
        {
            rb.linearVelocity = target;
        }
        }

    // ---------- DASH ----------

    void UpdateDash()
    {
        // amb el joc pausat no es guarda cap dash (ni se'n queda cap de guardat)
        if (Time.timeScale == 0f || (NetGame.Active && (PauseMenu.IsOpen || GamepadInput.CustomScreens > 0))) dashBufferedUntil = 0f;
        else if (DashPressed()) dashBufferedUntil = Time.time + DashBuffer;

        if (isDashing)
        {
            if (Time.time >= dashEndTime) isDashing = false;
            SpawnAfterImages();
            return;
        }

        if (Time.timeScale == 0f) return;     // no fer dash amb la botiga oberta
        if (Time.time < nextDashTime) return; // encara en cooldown
        if (Time.time >= dashBufferedUntil) return; // no s'ha premut (o fa massa estona)
        dashBufferedUntil = 0f;

        dashDirection = GetDashDirection();
        // dibuix animat: s'estira en la direcció del dash
        if (Mathf.Abs(dashDirection.x) >= Mathf.Abs(dashDirection.y)) Squash.Kick(gameObject, 0.38f, -0.26f);
        else Squash.Kick(gameObject, -0.26f, 0.38f);
        AudioManager.Play("dash");
        Fx.Dust(transform.position);
        if (controls != null) controls.Rumble(0.0f, 0.25f, 0.07f); // el comandament d'aquest jugador
        isDashing = true;
        dashEndTime = Time.time + dashDuration;
        nextDashTime = Time.time + dashCooldown;
        knockbackUntil = 0f;                  // el dash cancel·la el knockback
        // en línia: l'amfitrió ha de saber que ara esquivo (els cops els decideix ell)
        if (NetGame.IsClientOnly && NetPlayerSync.Local != null) NetPlayerSync.Local.CmdDash(dashDuration);
        afterImageTimer = 0f;
        SpawnAfterImage();
    }

    bool DashPressed()
    {
        return controls != null && controls.DashPressed();
    }

    Vector2 GetDashDirection()
    {
        Mouse mouse = controls != null ? controls.MouseDevice : null; // el ratolí només és del jugador 1
        if (dashTowardsMouse && cam != null && mouse != null)
        {
            Vector2 mouseWorld = cam.ScreenToWorldPoint(mouse.position.ReadValue());
            Vector2 toMouse = (mouseWorld - (Vector2)transform.position).normalized;
            if (toMouse != Vector2.zero) return toMouse;
        }

        if (input != Vector2.zero) return input; // cap on es mou el jugador
        return facing;                            // si esta parat, cap on mira
    }

    // ---------- SPRITE SEGONS LA DIRECCIO ----------

    void UpdateFacingSprite()
    {
        if (spriteRenderer == null) return;

        // l'eix dominant decideix si mira amunt/avall o a l'esquerra/dreta
        Sprite target = null;
        if (Mathf.Abs(facing.x) > Mathf.Abs(facing.y))
        {
            target = facing.x > 0f ? spriteRight : spriteLeft;
        }
        else
        {
            target = facing.y > 0f ? spriteUp : spriteDown;
        }

        if (target != null) spriteRenderer.sprite = target; // si no hi ha sprite assignat, deixa el que hi ha
    }

    void SpawnAfterImages()
    {
        afterImageTimer -= Time.deltaTime;
        if (afterImageTimer > 0f) return;

        afterImageTimer = afterImageInterval;
        SpawnAfterImage();
    }

    void SpawnAfterImage()
    {
        if (!showAfterImages || spriteRenderer == null || spriteRenderer.sprite == null) return;

        DashAfterImage.Spawn(spriteRenderer, afterImageColor, afterImageLifetime);
    }
}