using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// =====================================================================
//  EINES DELS CAPS (els comportaments són a BossBrain.cs)
// =====================================================================

// frena un jugador una estona (sense acumular-se)
public static class PlayerSlow
{
    // el de sempre: frena el jugador 1
    public static void Apply(float fraction, float seconds, string text)
    {
        Apply(PlayerRef.Movement, fraction, seconds, text);
    }

    // cooperatiu: frena el jugador que ha rebut (cadascú té el seu temps d'espera, guardat al seu objecte)
    public static void Apply(PlayerMovement pm, float fraction, float seconds, string text)
    {
        if (pm == null) return;
        EnemyEffectTimers timers = EnemyEffectTimers.Of(pm.gameObject);
        if (Time.time < timers.slowUntil) return;
        timers.slowUntil = Time.time + seconds;
        PlayerBuffs buffs = pm.GetComponent<PlayerBuffs>();
        if (buffs == null) buffs = pm.gameObject.AddComponent<PlayerBuffs>();
        buffs.SpeedBoost(-pm.speed * fraction, seconds);
        if (!string.IsNullOrEmpty(text))
            HazardFx.Popup((Vector2)pm.transform.position + Vector2.up * 1.2f, text, new Color(0.7f, 0.85f, 1f), 0.9f);
    }
}

// els temps d'espera dels efectes dels enemics (frenat, bolso...) van a sobre de cada jugador,
// no en estàtics: en cooperatiu cadascú té els seus (i més endavant, cada jugador de la xarxa)
public class EnemyEffectTimers : MonoBehaviour
{
    [HideInInspector] public float slowUntil; // PlayerSlow
    [HideInInspector] public float bagUntil;  // el bolso de la iaia
    [HideInInspector] public float coldStill; // la Cambra: quanta estona fa que està quiet
    [HideInInspector] public Vector2 coldLast;
    [HideInInspector] public float crazySpeed; // l'Hora boja: la velocitat que se li ha sumat

    public static EnemyEffectTimers Of(GameObject player)
    {
        EnemyEffectTimers t = player.GetComponent<EnemyEffectTimers>();
        if (t == null) t = player.AddComponent<EnemyEffectTimers>();
        return t;
    }
}

// un tret de cap (el projectil dels clients)
static class BossShot
{
    public static void Fire(GameObject prefab, Vector2 from, Vector2 dir, float speed)
    {
        if (prefab == null) return;
        GameObject s = EnemyProjectile.Spawn(prefab, from + dir * 0.8f, Quaternion.identity); // de la reserva de trets
        if (s == null) return;
        Rigidbody2D rb = s.GetComponent<Rigidbody2D>();
        if (rb != null) rb.linearVelocity = dir.normalized * speed;
    }
}
