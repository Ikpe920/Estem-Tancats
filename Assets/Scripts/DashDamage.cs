using System.Collections.Generic;
using UnityEngine;

public class DashDamage : MonoBehaviour
{
    public int damage = 0;
    public float radius = 1f;

    private PlayerMovement movement;
    private readonly HashSet<Enemy> hitThisDash = new HashSet<Enemy>();
    private bool wasDashing;

    void Awake()
    {
        movement = GetComponent<PlayerMovement>();
    }

    void Update()
    {
        if (movement == null || damage <= 0) return;

        if (!movement.IsDashing)
        {
            wasDashing = false;
            return;
        }

        if (!wasDashing)
        {
            hitThisDash.Clear();
            wasDashing = true;
        }

        List<Collider2D> hits = Phys.Circle(transform.position, radius); // sense crear llistes noves a cada fotograma
        for (int i = 0; i < hits.Count; i++)
        {
            Collider2D h = hits[i];
            if (h == null) continue;
            Enemy e = h.GetComponentInParent<Enemy>(); // també si el col·lisionador és en un fill
            if (e == null || e.IsDead || hitThisDash.Contains(e)) continue;
            hitThisDash.Add(e);
            DamageKind.Hit(e, damage, DmgKind.None); // com els altres cops (experiència del xef inclosa)
            if (SetBonuses.Has(SetId.DashRefund, this)) movement.ReduceDashCooldown(0.4f); // Dash picant
        }
        Phys.Release(hits);
    }
}