using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// =====================================================================
//  ELS CONTROLS DE CADA JUGADOR (cooperatiu local)
// =====================================================================
// Jugador 1: teclat i ratolí, i el comandament de sempre (GamepadInput.ActivePad; mai el d'un company).
// Jugadors 2-4: només el comandament que han agafat en unir-se (a la sala del cooperatiu), sense teclat ni ratolí.
// Viu a l'objecte del jugador (no és estàtic): més endavant cada jugador podrà ser un objecte de xarxa.
// PlayerMovement i PlayerShooting l'afegeixen sols si no hi és.
[DisallowMultipleComponent]
public class PlayerControls : MonoBehaviour
{
    public const float MoveDeadZone = 0.2f; // zona morta del joystick esquerre (la de sempre)

    private PlayerHealth health;
    private Gamepad pad;                                          // jugadors 2-4: el seu comandament
    private readonly List<Gamepad> claimed = new List<Gamepad>(); // el seu i les còpies virtuals (Steam/DS4Windows)

    void Awake()
    {
        health = GetComponent<PlayerHealth>();
    }

    PlayerHealth Health
    {
        get { if (health == null) health = GetComponent<PlayerHealth>(); return health; }
    }

    // 0 = jugador 1
    public int Index { get { PlayerHealth h = Health; return h != null ? h.PlayerIndex : 0; } }
    public bool IsMain => Index == 0;
    public bool IsDown { get { PlayerHealth h = Health; return h != null && h.IsDown; } }

    // el comandament d'aquest jugador (pot ser null)
    public Gamepad Pad
    {
        get
        {
            if (IsMain) return GamepadInput.ActivePad;
            return pad != null && pad.added ? pad : null;
        }
    }

    // el teclat i el ratolí només són del jugador 1
    public Keyboard KeyboardDevice => IsMain ? Keyboard.current : null;
    public Mouse MouseDevice => IsMain ? Mouse.current : null;

    // juga amb comandament? (el jugador 1 segons el que hagi tocat l'últim; els altres, sempre)
    public bool UsingGamepad => IsMain ? GamepadInput.UsingGamepad : pad != null;

    // ---------- COMANDAMENT ASSIGNAT (jugadors 2-4) ----------

    // 'twins': altres comandaments que han premut alhora (la còpia virtual del mateix comandament): també queden agafats
    public void AssignPad(Gamepad main, IList<Gamepad> twins)
    {
        ReleasePads();
        pad = main;
        if (main != null) { GamepadInput.Claim(main); claimed.Add(main); }
        if (twins != null)
            foreach (Gamepad g in twins)
                if (g != null && g != main && !claimed.Contains(g)) { GamepadInput.Claim(g); claimed.Add(g); }
    }

    void ReleasePads()
    {
        foreach (Gamepad g in claimed) GamepadInput.Release(g);
        claimed.Clear();
        pad = null;
    }

    void OnDestroy() { ReleasePads(); }

    // ---------- LECTURES ----------

    // moviment (sense normalitzar): WASD i fletxes (jugador 1) i, si no, el joystick esquerre
    public Vector2 Move()
    {
        Vector2 v = Vector2.zero;

        Keyboard kb = KeyboardDevice;
        if (kb != null)
        {
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)  v.x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed)  v.y -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed)    v.y += 1f;
        }

        Gamepad p = Pad; // el jugador 1: el mateix comandament que la resta del joc (no salta amb Steam/DS4Windows)
        if (v == Vector2.zero && p != null)
        {
            Vector2 stick = p.leftStick.ReadValue();
            if (stick.magnitude > MoveDeadZone) v = stick; // zona morta
        }

        return v;
    }

    // dash: espai (jugador 1) o el botó superior dret
    public bool DashPressed()
    {
        Keyboard kb = KeyboardDevice;
        if (kb != null && kb.spaceKey.wasPressedThisFrame) return true;
        Gamepad p = Pad;
        if (p != null && p.rightShoulder.wasPressedThisFrame) return true;
        return false;
    }

    // joystick dret (apuntar)
    public Vector2 AimStick()
    {
        Gamepad p = Pad;
        return p != null ? p.rightStick.ReadValue() : Vector2.zero;
    }

    // gallet dret (disparar cap on s'apunta)
    public bool FireTriggerHeld()
    {
        Gamepad p = Pad;
        return p != null && p.rightTrigger.isPressed;
    }

    // l'habilitat del xef: Q o clic dret (jugador 1) o el botó superior esquerre
    public bool AbilityPressed()
    {
        Keyboard kb = KeyboardDevice;
        Mouse ms = MouseDevice;
        Gamepad p = Pad;
        return (kb != null && kb.qKey.wasPressedThisFrame)
            || (ms != null && ms.rightButton.wasPressedThisFrame)
            || (p != null && p.leftShoulder.wasPressedThisFrame);
    }

    // vibració: el jugador 1 com sempre; els companys, el seu comandament
    public void Rumble(float low, float high, float seconds)
    {
        if (IsMain) GamepadInput.Rumble(low, high, seconds);
        else GamepadInput.Rumble(Pad, low, high, seconds);
    }

    // ---------- COLORS I NOMS DELS JUGADORS ----------

    // un tint suau per a cada jugador (el xef s'ha de seguir reconeixent): J1 sense tint, J2 blau, J3 verd, J4 lila
    public static Color TintFor(int index)
    {
        switch (index)
        {
            case 1: return new Color(0.72f, 0.86f, 1f);
            case 2: return new Color(0.75f, 1f, 0.75f);
            case 3: return new Color(0.88f, 0.76f, 1f);
        }
        return Color.white;
    }

    // el color de l'etiqueta i dels detalls (més viu que el tint)
    public static Color LabelColorFor(int index)
    {
        switch (index)
        {
            case 1: return new Color(0.45f, 0.75f, 1f);
            case 2: return new Color(0.45f, 1f, 0.5f);
            case 3: return new Color(0.8f, 0.55f, 1f);
        }
        return new Color(1f, 0.9f, 0.5f);
    }

    public static string LabelFor(int index) { return "J" + (index + 1); }
}
