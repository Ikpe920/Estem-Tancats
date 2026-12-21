using System.Collections;
using UnityEngine;

// bonificacions temporals que donen els drops
public class PlayerBuffs : MonoBehaviour
{
    // el que hi ha sumat ara mateix (en cooperatiu, un company que s'uneix copia el jugador 1 sense les bonificacions temporals)
    public float ActiveSpeedBonus { get; private set; }
    public int ActiveDamageBonus { get; private set; }

    // en línia, a l'amfitrió: la bonificació d'un jugador remot va al seu ordinador
    bool Forward(byte type, float amount, float seconds)
    {
        PlayerHealth h = GetComponent<PlayerHealth>();
        if (h == null || !h.IsProxy || !NetGame.IsHost) return false;
        NetPlayerSync s = GetComponent<NetPlayerSync>();
        if (s != null) s.SendBuff(type, amount, seconds);
        return true;
    }

    public void SpeedBoost(float amount, float seconds)
    {
        if (Forward(0, amount, seconds)) return;
        StartCoroutine(SpeedRoutine(amount, seconds));
    }

    public void DamageBoost(int amount, float seconds)
    {
        if (Forward(1, amount, seconds)) return;
        StartCoroutine(DamageRoutine(amount, seconds));
    }

    IEnumerator SpeedRoutine(float amount, float seconds)
    {
        PlayerMovement pm = GetComponent<PlayerMovement>();
        if (pm == null) yield break;

        pm.speed += amount;
        ActiveSpeedBonus += amount;
        yield return new WaitForSeconds(seconds);
        pm.speed -= amount;
        ActiveSpeedBonus -= amount;
    }

    IEnumerator DamageRoutine(int amount, float seconds)
    {
        PlayerShooting ps = GetComponent<PlayerShooting>();
        if (ps == null) yield break;

        ps.damage += amount;
        ActiveDamageBonus += amount;
        yield return new WaitForSeconds(seconds);
        ps.damage -= amount;
        ActiveDamageBonus -= amount;
    }
}
