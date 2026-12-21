using UnityEngine;
using Mirror;

// =====================================================================
//  UN VISUAL EN LÍNIA (paquet A): cercles d'avís, línies d'apuntar, tolls, bombes, premis...
// =====================================================================
// Només el dibuix (NetRig): al client no té col·lisionador ni cap script. Tot el que fa mal
// o es pot agafar ho decideix l'amfitrió.
public class NetVisual : NetworkBehaviour
{
    const byte Version = 1;

    NetRig rig;

    void Awake()
    {
        rig = new NetRig(transform);
        syncInterval = 0f;
    }

    void Update()
    {
        if (isServer) { if (rig.Poll()) SetDirty(); }
        else rig.RetryPending();
    }

    public override void OnSerialize(NetworkWriter w, bool initialState)
    {
        w.WriteByte(Version);
        if (initialState)
        {
            w.WriteString(name);
            NetRig.WritePose(w, transform);
            rig.WriteFull(w);
        }
        else rig.WriteDelta(w);
    }

    public override void OnDeserialize(NetworkReader r, bool initialState)
    {
        if (r.ReadByte() != Version) { Debug.LogWarning("NetVisual: versió desconeguda"); return; }
        if (initialState)
        {
            name = r.ReadString();
            NetRig.ReadPose(r, transform);
        }
        rig.Read(r);
    }

    // client: l'objecte buit (sense SpriteRenderer a l'arrel: el rig el crea si cal)
    public static GameObject CreatePuppet(Vector3 pos)
    {
        GameObject go = new GameObject("Visual");
        go.transform.position = pos;
        go.AddComponent<SpriteRenderer>();
        go.AddComponent<NetVisual>();
        go.AddComponent<NetworkIdentity>();
        return go;
    }
}
