using UnityEngine;
using Mirror;

// =====================================================================
//  CAIXES I TAULES EN LÍNIA (paquet A)
// =====================================================================
// Al client són sòlides (el jugador hi topa), els seus trets les trenquen (Breakable en mode
// marioneta: el mal s'envia a l'amfitrió) i les taules es poden bolcar (Table en mode marioneta).
// El dibuix (tint de la caixa tocada, la taula que cau) arriba pel NetRig.
public class NetProp : NetworkBehaviour
{
    const byte Version = 1;
    public const byte KindBox = 0, KindTable = 1;

    NetRig rig;
    BoxCollider2D box;
    bool isTable;
    Vector2 lastSize;
    bool lastBlocks;

    void Awake()
    {
        rig = new NetRig(transform);
        syncInterval = 0f;
        box = GetComponent<BoxCollider2D>();
        isTable = GetComponent<Table>() != null;
    }

    bool Blocks => GetComponent<BlocksShots>() != null;

    void Update()
    {
        if (isServer)
        {
            bool dirty = rig.Poll();
            if (box != null && box.size != lastSize) dirty = true;
            if (Blocks != lastBlocks) dirty = true;
            if (dirty) SetDirty();
        }
        else rig.RetryPending();
    }

    public override void OnSerialize(NetworkWriter w, bool initialState)
    {
        w.WriteByte(Version);
        Vector2 size = box != null ? box.size : Vector2.one;
        bool blocks = Blocks;
        if (initialState)
        {
            w.WriteByte(isTable ? KindTable : KindBox);
            NetRig.WritePose(w, transform);
            w.WriteVector2(box != null ? box.offset : Vector2.zero);
        }
        else
        {
            lastSize = size;
            lastBlocks = blocks;
        }
        w.WriteVector2(size);
        w.WriteBool(blocks);
        if (initialState) rig.WriteFull(w); else rig.WriteDelta(w);
    }

    public override void OnDeserialize(NetworkReader r, bool initialState)
    {
        if (r.ReadByte() != Version) { Debug.LogWarning("NetProp: versió desconeguda"); return; }
        if (initialState)
        {
            byte kind = r.ReadByte();
            NetRig.ReadPose(r, transform);
            Vector2 off = r.ReadVector2();
            if (box == null) box = gameObject.AddComponent<BoxCollider2D>();
            box.offset = off;
            if (kind == KindTable)
            {
                name = "Taula";
                if (GetComponent<Table>() == null) gameObject.AddComponent<Table>().IsPuppet = true;
            }
            else
            {
                name = "Caixa";
                if (GetComponent<Breakable>() == null) gameObject.AddComponent<Breakable>().IsPuppet = true;
            }
        }
        Vector2 size = r.ReadVector2();
        bool blocks = r.ReadBool();
        if (isServer) { rig.Read(r); return; } // mode amfitrió: Mirror també hi passa l'aparició, però l'objecte és el de debò
        if (box != null) box.size = size;
        BlocksShots b = GetComponent<BlocksShots>();
        if (blocks && b == null) gameObject.AddComponent<BlocksShots>(); // al client, indestructible: ho decideix l'amfitrió
        else if (!blocks && b != null) Destroy(b);
        if (blocks)
        {
            Table t = GetComponent<Table>();
            if (t != null) t.MarkFlipped();
        }
        rig.Read(r);
    }

    public static GameObject CreatePuppet(Vector3 pos)
    {
        GameObject go = new GameObject("Prop");
        go.transform.position = pos;
        go.AddComponent<SpriteRenderer>();
        go.AddComponent<BoxCollider2D>();
        go.AddComponent<NetProp>();
        go.AddComponent<NetworkIdentity>();
        return go;
    }
}
