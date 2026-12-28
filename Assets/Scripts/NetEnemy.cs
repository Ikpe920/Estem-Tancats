using UnityEngine;
using Mirror;

// =====================================================================
//  UN ENEMIC EN LÍNIA (paquet A)
// =====================================================================
// A l'amfitrió va sobre l'enemic de veritat; al client, sobre una "marioneta": un objecte amb el
// mateix dibuix (NetRig), el mateix col·lisionador i un Enemy amb IsPuppet (els trets del client el
// toquen i el mal s'envia a l'amfitrió). La marioneta no pensa: només es mou i canvia de dibuix.
public class NetEnemy : NetworkBehaviour
{
    const byte Version = 1;

    Enemy enemy;
    NetRig rig;
    int lastHealth = int.MinValue, lastMax;
    bool lastDead;

    // client: quan ha aparegut (per a la medalla de vèncer un cap sense que et toquin)
    public float Born { get; private set; }

    // client: el cos d'un cap. Quan s'amaga no hi és (ni s'hi topa ni rep trets), i mentre carrega no empeny:
    // el cop i l'empenta els decideix l'amfitrió
    const float ChargeSpeed = 9f, ChargeGrace = 0.4f; // els caps caminen a 2-4; la càrrega va a 17
    Collider2D body;
    SpriteRenderer look;
    Vector2 lastPos;
    float passUntil;
    bool passing;

    void Awake()
    {
        enemy = GetComponent<Enemy>();
        rig = new NetRig(transform);
        syncInterval = 0f; // el ritme el posa NetRig.Poll
        Born = Time.time;
    }

    void Update()
    {
        if (isServer)
        {
            if (enemy == null) return;
            bool dirty = rig.Poll();
            if (enemy.CurrentHealth != lastHealth || enemy.MaxHealth != lastMax || enemy.IsDead != lastDead) dirty = true;
            if (dirty) SetDirty();
        }
        else
        {
            rig.RetryPending();
            if (enemy != null && enemy.isBoss) BossBody();
        }
    }

    void BossBody()
    {
        if (body == null) { body = GetComponent<Collider2D>(); lastPos = transform.position; }
        if (look == null) look = GetComponent<SpriteRenderer>();
        if (body == null) return;
        if (look != null && body.enabled != look.enabled) body.enabled = look.enabled;

        Vector2 pos = transform.position;
        if (Time.deltaTime > 0f && (pos - lastPos).magnitude > ChargeSpeed * Time.deltaTime) passUntil = Time.time + ChargeGrace;
        lastPos = pos;
        bool pass = Time.time < passUntil;
        if (pass == passing) return;
        PlayerHealth me = PlayerRef.Health;
        if (me == null || !me.TryGetComponent(out Collider2D c)) return;
        passing = pass;
        Physics2D.IgnoreCollision(body, c, pass);
    }

    public override void OnSerialize(NetworkWriter w, bool initialState)
    {
        w.WriteByte(Version);
        if (initialState)
        {
            w.WriteString(enemy.name);
            w.WriteString(enemy.NetKey);
            w.WriteBool(enemy.isBoss);
            NetRig.WritePose(w, transform);
            WriteCollider(w);
            w.WriteInt(enemy.CurrentHealth);
            w.WriteInt(enemy.MaxHealth);
            w.WriteBool(enemy.IsDead);
            rig.WriteFull(w);
            return;
        }
        lastHealth = enemy.CurrentHealth;
        lastMax = enemy.MaxHealth;
        lastDead = enemy.IsDead;
        w.WriteInt(lastHealth);
        w.WriteInt(lastMax);
        w.WriteBool(lastDead);
        rig.WriteDelta(w);
    }

    public override void OnDeserialize(NetworkReader r, bool initialState)
    {
        if (r.ReadByte() != Version) { Debug.LogWarning("NetEnemy: versió desconeguda"); return; }
        if (initialState)
        {
            name = r.ReadString();
            string key = r.ReadString();
            bool boss = r.ReadBool();
            NetRig.ReadPose(r, transform);
            ReadCollider(r);
            int h = r.ReadInt(), m = r.ReadInt();
            bool dead = r.ReadBool();
            rig.Read(r);
            if (enemy != null && !isServer) // mode amfitrió: Mirror també hi passa l'aparició, però l'enemic és el de debò
            {
                enemy.NetKey = key;
                enemy.isBoss = boss;
                enemy.NetApply(h, m, dead);
                enemy.ResetRenderCache();
            }
            return;
        }
        int hp = r.ReadInt(), max = r.ReadInt();
        bool d = r.ReadBool();
        rig.Read(r);
        if (enemy != null && !isServer) { enemy.NetApply(hp, max, d); enemy.ResetRenderCache(); }
    }

    // ---------- EL COL·LISIONADOR (cercle, caixa o càpsula) ----------

    void WriteCollider(NetworkWriter w)
    {
        Collider2D best = null;
        foreach (Collider2D c in GetComponents<Collider2D>())
        {
            if (c == null || !c.enabled) continue;
            if (best == null || (best.isTrigger && !c.isTrigger)) best = c;
        }
        if (best is CircleCollider2D cc)
        {
            w.WriteByte(1); w.WriteBool(cc.isTrigger); w.WriteVector2(cc.offset); w.WriteVector2(new Vector2(cc.radius, 0f));
        }
        else if (best is BoxCollider2D bc)
        {
            w.WriteByte(2); w.WriteBool(bc.isTrigger); w.WriteVector2(bc.offset); w.WriteVector2(bc.size);
        }
        else if (best is CapsuleCollider2D cap)
        {
            w.WriteByte(3); w.WriteBool(cap.isTrigger); w.WriteVector2(cap.offset); w.WriteVector2(cap.size);
            w.WriteByte((byte)cap.direction);
        }
        else w.WriteByte(0);
    }

    void ReadCollider(NetworkReader r)
    {
        byte type = r.ReadByte();
        if (type == 0) return;
        bool trigger = r.ReadBool();
        Vector2 off = r.ReadVector2(), size = r.ReadVector2();
        byte dir = type != 1 && type != 2 ? r.ReadByte() : (byte)0;
        if (isServer) return; // mode amfitrió: l'enemic de debò ja té el seu col·lisionador (no se n'hi afegeix un altre)
        Collider2D col;
        if (type == 1)
        {
            CircleCollider2D c = gameObject.AddComponent<CircleCollider2D>();
            c.radius = size.x;
            col = c;
        }
        else if (type == 2)
        {
            BoxCollider2D b = gameObject.AddComponent<BoxCollider2D>();
            b.size = size;
            col = b;
        }
        else
        {
            CapsuleCollider2D cap = gameObject.AddComponent<CapsuleCollider2D>();
            cap.size = size;
            cap.direction = (CapsuleDirection2D)dir;
            col = cap;
        }
        col.offset = off;
        col.isTrigger = trigger || NetWorld.PuppetTriggers;
    }

    // ---------- LA MARIONETA (client) ----------

    // el client construeix l'objecte buit; la resta arriba a OnDeserialize(initialState)
    public static GameObject CreatePuppet(Vector3 pos)
    {
        GameObject go = new GameObject("Marioneta");
        go.transform.position = pos;
        go.AddComponent<SpriteRenderer>(); // abans de l'Enemy: el WalkAnimator el busca a l'Awake
        Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        Enemy e = go.AddComponent<Enemy>();
        e.IsPuppet = true;
        rb.interpolation = RigidbodyInterpolation2D.None; // la posició la posa NetWorld cada fotograma
        go.AddComponent<NetEnemy>();
        go.AddComponent<NetworkIdentity>();
        return go;
    }

    public void HidePuppet() { rig.SetAllVisible(false); }
}
