using UnityEngine;
using Mirror;

// =====================================================================
//  LA VIDA I ELS EFECTES D'UN JUGADOR EN LÍNIA (paquet B)
// =====================================================================
// És a tots els xefs en línia (després del NetPlayer). L'amfitrió decideix els cors, caure i reviscolar
// de tothom (al seu jugador i als "intermediaris" dels jugadors remots) i els envia aquí.
// Al client, el jugador propi és un mirall (PlayerHealth.ApplyNetState) i els fantasmes ho pinten (NetPlayer).
// El que l'amfitrió fa a un intermediari i que mou el jugador (empentes, vent, relliscar, bonificacions,
// enlluernar) s'envia a l'ordinador del seu jugador.
public class NetPlayerSync : NetworkBehaviour
{
    const float PushInterval = 0.1f;

    // el del jugador d'aquest ordinador
    public static NetPlayerSync Local { get; private set; }

    [SyncVar(hook = nameof(OnLivesChanged))] byte lives = 3;
    [SyncVar] byte maxLives = 3;
    [SyncVar(hook = nameof(OnDownChanged))] bool isDown;
    [SyncVar] byte reviveProgress;

    public int Lives => lives;
    public int MaxLives => maxLives;
    public bool IsDown => isDown;
    public float ReviveProgress => reviveProgress / 255f;

    private PlayerHealth health;
    private PlayerMovement move;
    // amfitrió: el que ja s'ha enviat de l'intermediari
    private Vector2 sentPush;
    private bool pushPending;
    private float nextPushAt, nextSlipAt;
    // client: el que ja s'ha enviat del jugador propi
    private int sentMax = -1;
    private float localSince;   // en entrar, els cors s'ajusten al xef d'aquí: no és cap cop
    private float sentDodge = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Local = null; }

    void Awake()
    {
        health = GetComponent<PlayerHealth>();
        move = GetComponent<PlayerMovement>();
    }

    public override void OnStartLocalPlayer()
    {
        Local = this;
        localSince = Time.unscaledTime;
        if (isServer || health == null) return;
        // el que ha triat aquest ordinador (xef, plats, botiga...) passa a l'intermediari de l'amfitrió
        sentMax = health.maxLives;
        sentDodge = health.dodgeChance;
        CmdSetMaxLives(sentMax, true);
        CmdSetDodge(sentDodge);
    }

    void OnDestroy()
    {
        if (Local == this) Local = null;
    }

    void LateUpdate()
    {
        if (isServer && health != null)
        {
            // l'estat de veritat, cap a tothom (Mirror només envia el que canvia)
            lives = (byte)Mathf.Clamp(health.CurrentLives, 0, 255);
            maxLives = (byte)Mathf.Clamp(health.maxLives, 0, 255);
            isDown = health.IsDown;
            reviveProgress = (byte)Mathf.RoundToInt(Mathf.Clamp01(health.ReviveProgress) * 255f);
            if (health.IsProxy) PollMovement();
        }
        if (isLocalPlayer)
        {
            if (!isServer) SyncOwnerNow();
            NetCombat.FlushShots();
            if (isServer) NetGameState.ServerTick();
        }
    }

    // ---------- AMFITRIÓ: el que mou l'intermediari, cap al seu jugador ----------

    void PollMovement()
    {
        if (move == null || connectionToClient == null) return;
        if (move.externalPush != sentPush) pushPending = true;
        if (pushPending && Time.unscaledTime >= nextPushAt)
        {
            pushPending = false;
            sentPush = move.externalPush;
            nextPushAt = Time.unscaledTime + PushInterval;
            TargetPush(sentPush);
        }
        float slip = move.slipUntil - Time.time;
        if (slip > 0f && Time.unscaledTime >= nextSlipAt)
        {
            nextSlipAt = Time.unscaledTime + PushInterval;
            TargetSlip(slip + PushInterval);
        }
    }

    public void SendKnockback(Vector2 dir, float force, float duration)
    {
        if (isServer && connectionToClient != null) TargetKnockback(dir, force, duration);
    }

    // 0 = velocitat, 1 = mal
    public void SendBuff(byte type, float amount, float seconds)
    {
        if (isServer && connectionToClient != null) TargetBuff(type, amount, seconds);
    }

    public void SendBlind(float seconds)
    {
        if (isServer && connectionToClient != null) TargetBlind(seconds);
    }

    [TargetRpc] void TargetKnockback(Vector2 dir, float force, float duration) { if (move != null) move.Knockback(dir, force, duration); }
    [TargetRpc] void TargetPush(Vector2 push) { if (move != null) move.externalPush = push; }
    [TargetRpc] void TargetSlip(float seconds) { if (move != null) move.slipUntil = Mathf.Max(move.slipUntil, Time.time + seconds); }
    [TargetRpc] void TargetBlind(float seconds) { ScreenFlash.Blind(seconds); }

    [TargetRpc]
    void TargetBuff(byte type, float amount, float seconds)
    {
        PlayerBuffs b = GetComponent<PlayerBuffs>();
        if (b == null) return;
        if (type == 0) b.SpeedBoost(amount, seconds);
        else b.DamageBoost(Mathf.RoundToInt(amount), seconds);
    }

    // ---------- CLIENT: el que canvia el jugador propi, cap a l'amfitrió ----------

    // els cors màxims i l'esquiva que han canviat aquí (també abans d'una cura: primer el topall)
    public void SyncOwnerNow()
    {
        if (health == null || !isLocalPlayer || isServer) return;
        if (health.maxLives != sentMax) { sentMax = health.maxLives; CmdSetMaxLives(sentMax, false); }
        if (!Mathf.Approximately(health.dodgeChance, sentDodge)) { sentDodge = health.dodgeChance; CmdSetDodge(sentDodge); }
    }

    // SetMaxLives al jugador propi (omple la vida)
    public void SendMaxLives(int n)
    {
        if (!isLocalPlayer || isServer) return;
        sentMax = n;
        CmdSetMaxLives(n, true);
    }

    [Command] public void CmdDash(float seconds) { if (move != null && (health == null || !health.IsDown)) move.RemoteDash(Mathf.Clamp(seconds, 0f, 1f)); } // caigut: no esquiva
    [Command] public void CmdHeal(int amount) { if (health != null) health.Heal(Mathf.Clamp(amount, 0, PlayerHealth.MaxLivesCap)); }
    [Command] public void CmdSetDodge(float chance) { if (health != null) health.dodgeChance = Mathf.Clamp(chance, 0f, 0.9f); }
    [Command] public void CmdGrantInvulnerability(float seconds) { if (health != null) health.GrantInvulnerability(Mathf.Clamp(seconds, 0f, 30f)); }

    [Command]
    void CmdSetMaxLives(int n, bool refill)
    {
        if (health == null) return;
        if (refill) health.SetMaxLives(n);
        else health.SetMaxLivesKeep(n);
    }

    // ---------- CLIENT: l'estat que arriba de l'amfitrió ----------

    void OnLivesChanged(byte oldValue, byte newValue) { ApplyToOwner(); }
    void OnDownChanged(bool oldValue, bool newValue) { ApplyToOwner(); }

    void ApplyToOwner()
    {
        if (isServer || !isLocalPlayer || health == null) return;
        health.ApplyNetState(lives, isDown, Time.unscaledTime < localSince + 2f);
    }
}
