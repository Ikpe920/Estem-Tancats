using UnityEngine;
using TMPro;
using Mirror;

// =====================================================================
//  UN JUGADOR EN LÍNIA (cooperatiu en xarxa, fase 2)
// =====================================================================
// És a tots els xefs de la partida en línia: al jugador de l'escena de cada ordinador (el que es mou amb el
// teclat o el comandament) i als "fantasmes", les còpies que mostren els xefs dels altres ordinadors.
// Els fantasmes només es veuen: no tenen vida, ni dispars, ni física (els enemics no en saben res).
// Ordre dels components (ha de ser igual a tots els ordinadors): NetworkTransform, NetPlayer, NetworkIdentity.
public class NetPlayer : NetworkBehaviour
{
    const float LabelHeight = 1.4f;
    const float MinStep = 0.004f; // moviments més petits que això (unitats per fotograma) no giren el fantasma

    // el número de jugador a la sala (0 = l'amfitrió); el posa el servidor
    [SyncVar(hook = nameof(OnSlotChanged))] int slot;
    // el xef i el vestit que ha triat aquest jugador al seu ordinador (-1 = encara no se sap)
    [SyncVar(hook = nameof(OnChefChanged))] int chef = -1;
    [SyncVar(hook = nameof(OnChefChanged))] int outfit;

    public int Slot => slot;
    // és la còpia d'un jugador d'un altre ordinador (no el jugador de l'escena)
    public bool IsGhost => isGhost;

    private bool isGhost;
    private bool keepPose;          // el jugador local: Mirror el col·loca on és el seu fantasma a l'amfitrió
    private Vector3 keepScale;      // ...però la mida és la seva
    private Sprite spriteUp, spriteDown, spriteLeft, spriteRight;
    private Vector2 facing = Vector2.down;
    private Sprite shown;           // el sprite dret que es mostra ara (sense les passes)
    private Vector2 lastPos;
    private Vector2 velocity;
    private SpriteRenderer sr;
    private Rigidbody2D rb;
    private WalkAnimator walk;
    private TextMeshPro label;

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        walk = GetComponent<WalkAnimator>();
        lastPos = transform.position;
    }

    // ---------- PREPARAR ELS OBJECTES ----------

    // els components de xarxa, sempre en el mateix ordre (l'últim, la NetworkIdentity: el seu Awake recull els altres)
    static void AddNetComponents(GameObject go, bool ghost)
    {
        NetworkTransformReliable nt = go.AddComponent<NetworkTransformReliable>();
        nt.syncDirection = SyncDirection.ClientToServer; // cada ordinador mou el seu xef
        nt.syncPosition = true;
        nt.syncRotation = true;
        nt.syncScale = false;
        NetPlayer np = go.AddComponent<NetPlayer>();
        np.isGhost = ghost;
        go.AddComponent<NetworkIdentity>();
    }

    // el jugador de l'escena d'aquest ordinador es converteix en objecte de xarxa (sense apagar-lo)
    public static GameObject PrepareLocal(GameObject player)
    {
        if (player == null) return null;
        if (player.GetComponent<NetworkIdentity>() != null) return player; // ja està preparat
        AddNetComponents(player, false);
        return player;
    }

    // el jugador local que arriba del servidor: Mirror li posarà la posició i la mida del missatge;
    // la posició és bona (al costat de l'amfitrió), però la mida la conserva
    public static GameObject PrepareLocalFromServer(GameObject player)
    {
        Vector3 scale = player.transform.localScale;
        PrepareLocal(player);
        NetPlayer np = player.GetComponent<NetPlayer>();
        if (np != null) { np.keepPose = true; np.keepScale = scale; }
        return player;
    }

    // un fantasma: una còpia del xef de l'escena que només es veu (sense vida, dispars, física ni controls)
    public static GameObject CreateGhost(GameObject source, Vector2 pos, int slot)
    {
        if (source == null) return null;
        PlayerMovement srcMove = source.GetComponent<PlayerMovement>();

        GameObject clone = CoopLocal.BeginClone(source, pos, "Fantasma" + PlayerControls.LabelFor(slot));
        // només es queda l'animació de caminar (els sprites de cada direcció els guarda el NetPlayer)
        foreach (MonoBehaviour b in clone.GetComponents<MonoBehaviour>())
            if (b != null && !(b is WalkAnimator)) DestroyImmediate(b);
        if (clone.GetComponent<WalkAnimator>() == null) clone.AddComponent<WalkAnimator>();
        foreach (MonoBehaviour b in clone.GetComponents<MonoBehaviour>()) if (b != null) b.enabled = true;
        foreach (Collider2D c in clone.GetComponents<Collider2D>()) if (c != null) DestroyImmediate(c);
        Rigidbody2D body = clone.GetComponent<Rigidbody2D>();
        if (body != null)
        {
            body.simulated = false; // no xoca amb res ni el mou la física: el mou la xarxa
            body.interpolation = RigidbodyInterpolation2D.None;
            body.linearVelocity = Vector2.zero;
            body.rotation = 0f;
        }
        clone.tag = "Untagged"; // el "Player" és només el jugador de l'escena
        SpriteRenderer csr = clone.GetComponent<SpriteRenderer>();
        if (csr != null) csr.color = PlayerControls.TintFor(slot);

        AddNetComponents(clone, true);
        NetPlayer np = clone.GetComponent<NetPlayer>();
        if (srcMove != null)
        {
            np.spriteUp = srcMove.spriteUp;
            np.spriteDown = srcMove.spriteDown;
            np.spriteLeft = srcMove.spriteLeft;
            np.spriteRight = srcMove.spriteRight;
        }
        if (csr != null && np.spriteDown != null) csr.sprite = np.spriteDown;

        CoopLocal.FinishClone(clone); // ara es desperta
        return clone;
    }

    // ---------- XARXA ----------

    public override void OnStartClient()
    {
        Refresh();
        ApplyChef();
        if (!isGhost) return;
        lastPos = transform.position;
        // en començar la partida tothom apareix alhora: l'avís només quan algú entra a mitja partida
        if (Time.timeSinceLevelLoad > 3f)
        {
            Squash.Pop(gameObject);
            HazardFx.Popup((Vector2)transform.position + Vector2.up * 1.8f, PlayerControls.LabelFor(slot) + " s'ha connectat!",
                PlayerControls.LabelColorFor(slot), 1.6f);
        }
    }

    // l'avís de quan algú marxa el fa l'EstemNetworkManager (només quan es desconnecta de debò, no en canviar d'escena)
    public static void LeftPopup(int slot, Vector2 pos)
    {
        HazardFx.Popup(pos + Vector2.up * 1.8f, PlayerControls.LabelFor(slot) + " ha marxat", PlayerControls.LabelColorFor(slot), 1.6f);
    }

    public override void OnStartLocalPlayer()
    {
        if (keepPose)
        {
            keepPose = false;
            transform.localScale = keepScale;
            if (rb != null) { rb.position = transform.position; rb.linearVelocity = Vector2.zero; }
        }
        // el xef que s'ha triat en aquest ordinador (un de bloquejat no es pot fer servir: el Xef)
        int c = Progression.IsChefUnlocked(ChefRoster.Selected) ? ChefRoster.Selected : 0;
        CmdSetChef(c, ChefRoster.OutfitOf(c));
    }

    // només el servidor, abans d'afegir-lo a la partida
    public void SetSlot(int s) { slot = s; }

    [Command]
    void CmdSetChef(int c, int o)
    {
        if (c < 0 || c >= ChefRoster.All.Length) c = 0;
        if (o < 0 || o >= ChefRoster.Outfits.Length) o = 0;
        outfit = o;
        chef = c;
    }

    void OnSlotChanged(int oldValue, int newValue) { Refresh(); }
    void OnChefChanged(int oldValue, int newValue) { ApplyChef(); }

    // ---------- ASPECTE DELS FANTASMES ----------

    // el tint i l'etiqueta "J2"... (el jugador de l'escena es queda com sempre)
    void Refresh()
    {
        if (!isGhost) return;
        name = "Fantasma" + PlayerControls.LabelFor(slot);
        if (sr != null) sr.color = PlayerControls.TintFor(slot);
        if (label == null)
        {
            GameObject go = new GameObject("EtiquetaXarxa");
            label = go.AddComponent<TextMeshPro>();
            if (TMP_Settings.defaultFontAsset != null) label.font = TMP_Settings.defaultFontAsset;
            label.fontSize = 3.2f * Accessibility.TextMul;
            label.alignment = TextAlignmentOptions.Center;
            label.sortingOrder = 36;
            label.rectTransform.sizeDelta = new Vector2(2f, 0.6f);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.outlineWidth = 0.2f;
            label.outlineColor = new Color32(20, 12, 10, 255);
            label.transform.position = (Vector2)transform.position + Vector2.up * LabelHeight;
        }
        label.text = "<b>" + PlayerControls.LabelFor(slot) + "</b>";
        label.color = PlayerControls.LabelColorFor(slot);
    }

    // els 4 sprites del xef que porta aquest jugador
    void ApplyChef()
    {
        if (!isGhost || chef < 0 || chef >= ChefRoster.All.Length) return;
        ChefRoster.Chef c = ChefRoster.All[chef];
        int o = Mathf.Clamp(outfit, 0, ChefRoster.Outfits.Length - 1);
        Sprite down = ChefRoster.LoadSprite(c, "Down", o);
        if (down == null) return;
        spriteDown = down;
        spriteUp = ChefRoster.LoadSprite(c, "Up", o) ?? down;
        spriteLeft = ChefRoster.LoadSprite(c, "Left", o) ?? down;
        spriteRight = ChefRoster.LoadSprite(c, "Right", o) ?? down;
        UpdateFacingSprite();
    }

    void LateUpdate()
    {
        if (!isGhost) return;

        // cap on mira: segons cap on s'ha mogut (com el PlayerMovement)
        Vector2 pos = transform.position;
        Vector2 delta = pos - lastPos;
        lastPos = pos;
        if (delta.magnitude > MinStep)
        {
            facing = delta;
            // només quan canvia de direcció (si no, trepitjaria els fotogrames de passa del WalkAnimator)
            if (FacingSprite() != shown) UpdateFacingSprite();
        }

        // la velocitat aproximada, perquè el WalkAnimator mogui les cames (el fantasma no té física)
        float dt = Time.unscaledDeltaTime;
        if (dt > 0f)
        {
            Vector2 v = delta / dt;
            if (v.magnitude > 30f) v = Vector2.zero; // un salt (teletransport), no una passa
            velocity = Vector2.Lerp(velocity, v, 1f - Mathf.Exp(-12f * dt));
            if (walk != null) walk.externalSpeed = velocity.magnitude;
        }

        if (label != null)
        {
            label.transform.position = pos + Vector2.up * LabelHeight;
            label.enabled = !PlayerHealth.IsDying;
        }
    }

    Sprite FacingSprite()
    {
        if (Mathf.Abs(facing.x) > Mathf.Abs(facing.y)) return facing.x > 0f ? spriteRight : spriteLeft;
        return facing.y > 0f ? spriteUp : spriteDown;
    }

    void UpdateFacingSprite()
    {
        Sprite target = FacingSprite();
        shown = target;
        if (sr != null && target != null) sr.sprite = target;
    }

    void OnDestroy()
    {
        if (label != null) Destroy(label.gameObject);
    }
}
