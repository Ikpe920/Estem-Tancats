using System.Collections.Generic;
using UnityEngine;
using Mirror;

// =====================================================================
//  EL DIBUIX D'UN OBJECTE EN LÍNIA (paquet A)
// =====================================================================
// L'amfitrió llegeix tots els SpriteRenderer d'un objecte (el dibuix, la safata, la corona, l'avís...)
// i en envia l'estat; el client en fa una còpia amb SpriteRenderers sense cap script ("marioneta").
// Cada fill s'envia relatiu a l'arrel (la jerarquia queda plana a la marioneta). Només s'envia el
// que canvia (màscara per dibuix). La posició i el gir de l'arrel van pel WorldSnapshotMsg de NetWorld.
public class NetRig
{
    const byte Version = 1;
    const int MaxRenderers = 40;
    public const float PollInterval = 0.05f;

    // què ha canviat d'un dibuix
    const byte MSprite = 1, MColor = 2, MFlags = 4, MPos = 8, MRot = 16, MScale = 32;
    // flags
    const byte FEnabled = 1, FFlipX = 2, FFlipY = 4, FRoot = 8;

    struct R
    {
        public ushort sprite;
        public Color32 color;
        public byte flags;
        public short order;
        public Vector2 pos;
        public float rot;
        public Vector2 scale;
    }

    readonly Transform root;

    // ---------- AMFITRIÓ ----------
    readonly List<SpriteRenderer> srs = new List<SpriteRenderer>();
    readonly List<SpriteRenderer> tmp = new List<SpriteRenderer>();
    R[] cur = new R[0], last = new R[0];
    byte[] mask = new byte[0];
    bool fullPending = true;
    float nextPoll, nextStructCheck;
    Vector3 curRootScale, lastRootScale;
    WalkAnimator rootWalk;

    // ---------- CLIENT ----------
    readonly List<SpriteRenderer> puppets = new List<SpriteRenderer>();
    readonly List<GameObject> created = new List<GameObject>();
    ushort[] pending = new ushort[0];   // dibuixos que encara no coneixem (es torna a provar)
    bool anyPending;

    public NetRig(Transform root) { this.root = root; }

    // ================= AMFITRIÓ =================

    void Capture()
    {
        srs.Clear();
        root.GetComponentsInChildren(true, tmp);
        for (int i = 0; i < tmp.Count && srs.Count < MaxRenderers; i++)
            if (tmp[i] != null) srs.Add(tmp[i]);
        tmp.Clear();
        rootWalk = root.GetComponent<WalkAnimator>();
        cur = new R[srs.Count];
        last = new R[srs.Count];
        mask = new byte[srs.Count];
        fullPending = true;
    }

    // cridar-ho des de l'Update de l'amfitrió (abans de l'aixafada del LateUpdate). Torna true si cal enviar
    public bool Poll()
    {
        if (root == null) return false;
        float now = Time.unscaledTime;
        if (now < nextPoll && !fullPending) return false;
        nextPoll = now + PollInterval;

        if (srs.Count == 0 && cur.Length == 0) Capture();
        if (now >= nextStructCheck)
        {
            nextStructCheck = now + 0.25f;
            bool changed = false;
            for (int i = 0; i < srs.Count; i++) if (srs[i] == null) { changed = true; break; }
            if (!changed)
            {
                root.GetComponentsInChildren(true, tmp);
                changed = Mathf.Min(tmp.Count, MaxRenderers) != srs.Count;
                tmp.Clear();
            }
            if (changed) Capture();
        }

        curRootScale = root.localScale;
        bool dirty = fullPending || (curRootScale - lastRootScale).sqrMagnitude > 0.0001f;
        for (int i = 0; i < srs.Count; i++)
        {
            cur[i] = Read(srs[i]);
            byte m = Diff(cur[i], last[i]);
            mask[i] = m;
            if (m != 0) dirty = true;
        }
        return dirty;
    }

    R Read(SpriteRenderer sr)
    {
        R r = new R();
        if (sr == null) return r;
        Transform t = sr.transform;
        bool isRoot = t == root;
        Sprite s = sr.sprite;
        if (isRoot && rootWalk != null) s = WalkAnimator.StandingOf(s); // les passes les fa el client
        r.sprite = NetSprites.Id(s);
        r.color = sr.color;
        byte f = 0;
        if (sr.enabled && sr.gameObject.activeInHierarchy) f |= FEnabled;
        if (sr.flipX) f |= FFlipX;
        if (sr.flipY) f |= FFlipY;
        if (isRoot) f |= FRoot;
        r.flags = f;
        r.order = (short)Mathf.Clamp(sr.sortingOrder, short.MinValue, short.MaxValue);
        if (isRoot)
        {
            r.scale = Vector2.one;
        }
        else
        {
            r.pos = root.InverseTransformPoint(t.position);
            r.rot = Mathf.DeltaAngle(0f, t.eulerAngles.z - root.eulerAngles.z);
            Vector3 ls = t.lossyScale, rs = root.lossyScale;
            r.scale = new Vector2(rs.x != 0f ? ls.x / rs.x : ls.x, rs.y != 0f ? ls.y / rs.y : ls.y);
        }
        return r;
    }

    static byte Diff(R a, R b)
    {
        byte m = 0;
        if (a.sprite != b.sprite) m |= MSprite;
        if (Mathf.Abs(a.color.r - b.color.r) > 2 || Mathf.Abs(a.color.g - b.color.g) > 2 ||
            Mathf.Abs(a.color.b - b.color.b) > 2 || Mathf.Abs(a.color.a - b.color.a) > 2) m |= MColor;
        if (a.flags != b.flags || a.order != b.order) m |= MFlags;
        if ((a.pos - b.pos).sqrMagnitude > 0.0001f) m |= MPos;
        if (Mathf.Abs(Mathf.DeltaAngle(a.rot, b.rot)) > 1f) m |= MRot;
        if ((a.scale - b.scale).sqrMagnitude > 0.0001f) m |= MScale;
        return m;
    }

    // l'estat sencer (aparició, o quan canvia l'estructura)
    public void WriteFull(NetworkWriter w)
    {
        if (cur.Length == 0 && srs.Count == 0) { Capture(); Poll(); }
        w.WriteByte(Version);
        w.WriteByte(1);
        w.WriteVector3(curRootScale == Vector3.zero ? root.localScale : curRootScale);
        w.WriteByte((byte)cur.Length);
        for (int i = 0; i < cur.Length; i++) WriteR(w, cur[i], 0xFF);
    }

    // els canvis des de l'últim enviament (o tot, si l'estructura ha canviat)
    public void WriteDelta(NetworkWriter w)
    {
        if (fullPending)
        {
            WriteFull(w);
            fullPending = false;
        }
        else
        {
            w.WriteByte(Version);
            w.WriteByte(0);
            w.WriteVector3(curRootScale);
            w.WriteByte((byte)cur.Length);
            for (int i = 0; i < cur.Length; i++)
            {
                w.WriteByte(mask[i]);
                WriteR(w, cur[i], mask[i]);
            }
        }
        for (int i = 0; i < cur.Length; i++) { last[i] = cur[i]; mask[i] = 0; }
        lastRootScale = curRootScale;
    }

    static void WriteR(NetworkWriter w, R r, byte m)
    {
        if ((m & MSprite) != 0) w.WriteUShort(r.sprite);
        if ((m & MColor) != 0) w.WriteColor32(r.color);
        if ((m & MFlags) != 0) { w.WriteByte(r.flags); w.WriteShort(r.order); }
        if ((m & MPos) != 0) w.WriteVector2(r.pos);
        if ((m & MRot) != 0) w.WriteShort((short)Mathf.RoundToInt(r.rot * 100f));
        if ((m & MScale) != 0) w.WriteVector2(r.scale);
    }

    static R ReadR(NetworkReader rd, R r, byte m)
    {
        if ((m & MSprite) != 0) r.sprite = rd.ReadUShort();
        if ((m & MColor) != 0) r.color = rd.ReadColor32();
        if ((m & MFlags) != 0) { r.flags = rd.ReadByte(); r.order = rd.ReadShort(); }
        if ((m & MPos) != 0) r.pos = rd.ReadVector2();
        if ((m & MRot) != 0) r.rot = rd.ReadShort() / 100f;
        if ((m & MScale) != 0) r.scale = rd.ReadVector2();
        return r;
    }

    // ================= CLIENT =================

    public void Read(NetworkReader rd)
    {
        byte v = rd.ReadByte();
        if (v != Version) { Debug.LogWarning("NetRig: versió desconeguda " + v); return; }
        bool full = rd.ReadByte() == 1;
        Vector3 scale = rd.ReadVector3();
        int count = rd.ReadByte();
        // a l'amfitrió, Mirror també passa l'aparició per aquí (mode amfitrió): l'objecte ja és el de debò.
        // Es llegeix però no es toca res (si no, li feia una còpia del dibuix a sobre: la taula bolcada i una de dreta)
        bool host = NetworkServer.active;
        if (root != null && !host) root.localScale = scale;

        if (full)
        {
            R[] rs = new R[count];
            for (int i = 0; i < count; i++) rs[i] = ReadR(rd, new R(), 0xFF);
            if (!host) Rebuild(rs);
            return;
        }

        for (int i = 0; i < count; i++)
        {
            byte m = rd.ReadByte();
            R r = ReadR(rd, new R(), m);
            if (!host && i < puppets.Count) Apply(i, r, m);
        }
    }

    void Rebuild(R[] rs)
    {
        for (int i = 0; i < created.Count; i++) if (created[i] != null) Object.Destroy(created[i]);
        created.Clear();
        puppets.Clear();
        pending = new ushort[rs.Length];
        anyPending = false;

        SpriteRenderer rootSr = root.GetComponent<SpriteRenderer>();
        bool rootUsed = false;
        for (int i = 0; i < rs.Length; i++)
        {
            SpriteRenderer sr;
            if ((rs[i].flags & FRoot) != 0 && rootSr != null && !rootUsed)
            {
                sr = rootSr;
                rootUsed = true;
            }
            else
            {
                GameObject g = new GameObject("p" + i);
                g.transform.SetParent(root, false);
                sr = g.AddComponent<SpriteRenderer>();
                created.Add(g);
            }
            puppets.Add(sr);
            Apply(i, rs[i], 0xFF);
        }
        if (rootSr != null && !rootUsed) rootSr.enabled = false;
    }

    void Apply(int i, R r, byte m)
    {
        SpriteRenderer sr = puppets[i];
        if (sr == null) return;
        if ((m & MSprite) != 0)
        {
            Sprite s = NetSprites.Get(r.sprite);
            if (s == null && r.sprite != 0) { pending[i] = r.sprite; anyPending = true; }
            else { pending[i] = 0; sr.sprite = s; }
        }
        if ((m & MColor) != 0) sr.color = r.color;
        if ((m & MFlags) != 0)
        {
            sr.enabled = (r.flags & FEnabled) != 0;
            sr.flipX = (r.flags & FFlipX) != 0;
            sr.flipY = (r.flags & FFlipY) != 0;
            sr.sortingOrder = r.order;
        }
        if (sr.transform == root) return;
        Transform t = sr.transform;
        if ((m & MPos) != 0) t.localPosition = new Vector3(r.pos.x, r.pos.y, 0f);
        if ((m & MRot) != 0) t.localRotation = Quaternion.Euler(0f, 0f, r.rot);
        if ((m & MScale) != 0) t.localScale = new Vector3(r.scale.x, r.scale.y, 1f);
    }

    // client: els dibuixos que encara no coneixíem (cridar-ho a cada Update)
    public void RetryPending()
    {
        if (!anyPending) return;
        anyPending = false;
        for (int i = 0; i < pending.Length && i < puppets.Count; i++)
        {
            if (pending[i] == 0) continue;
            Sprite s = NetSprites.Get(pending[i]);
            if (s == null) { anyPending = true; continue; }
            if (puppets[i] != null) puppets[i].sprite = s;
            pending[i] = 0;
        }
    }

    public void SetAllVisible(bool on)
    {
        for (int i = 0; i < puppets.Count; i++) if (puppets[i] != null) puppets[i].enabled = on;
    }

    // ================= COMÚ =================

    // la posició i el gir de l'arrel, per a l'aparició (la resta de vegades van pel WorldSnapshotMsg)
    public static void WritePose(NetworkWriter w, Transform t)
    {
        w.WriteVector2(t.position);
        w.WriteFloat(t.eulerAngles.z);
    }

    public static void ReadPose(NetworkReader rd, Transform t)
    {
        Vector2 p = rd.ReadVector2();
        float z = rd.ReadFloat();
        if (NetworkServer.active) return; // l'amfitrió ja té l'objecte on toca
        t.SetPositionAndRotation(new Vector3(p.x, p.y, t.position.z), Quaternion.Euler(0f, 0f, z));
    }
}
