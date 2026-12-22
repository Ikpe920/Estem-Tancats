using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// =====================================================================
//  ELS CONTROLS DE CADA JUGADOR (cooperatiu local)
// =====================================================================
// Jugador 1: teclat i ratolí, i el comandament de sempre (GamepadInput.ActivePad; mai el d'un company);
// al mòbil, primer de tot la pantalla tàctil.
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

    // ---------- LES FONTS DE CADA JUGADOR ----------
    // En l'ordre en què es miren. El teclat i el ratolí només són del jugador 1.

    static readonly FontTeclat teclat = new FontTeclat();
    static readonly IFontControls[] fontsJ1 = { teclat, new FontComandament(() => GamepadInput.ActivePad) };
    // la pausa: el teclat o qualsevol comandament (també el d'un company)
    static readonly IFontControls[] fontsPausa = { teclat, new FontComandament(() => Gamepad.current) };
    // al mòbil, primer la pantalla
    static readonly FontTactil tactil = new FontTactil();
    static readonly IFontControls[] fontsJ1Tactil = { tactil, fontsJ1[0], fontsJ1[1] };
    static readonly IFontControls[] fontsPausaTactil = { tactil, fontsPausa[0], fontsPausa[1] };
    static IFontControls[] FontsJ1 => Plataforma.Tactil ? fontsJ1Tactil : fontsJ1;
    static IFontControls[] FontsPausa => Plataforma.Tactil ? fontsPausaTactil : fontsPausa;
    private IFontControls[] fontsCompany; // jugadors 2-4

    IFontControls[] Fonts
    {
        get
        {
            if (IsMain) return FontsJ1;
            if (fontsCompany == null) fontsCompany = new IFontControls[] { new FontComandament(() => Pad) };
            return fontsCompany;
        }
    }

    // sense PlayerControls: els controls del jugador 1
    static IFontControls[] FontsOf(PlayerControls c) { return c != null ? c.Fonts : FontsJ1; }

    // juga amb comandament? (el jugador 1 segons el que hagi tocat l'últim; els altres, sempre)
    public bool UsingGamepad => IsMain ? GamepadInput.UsingGamepad : pad != null;
    // juga amb la pantalla tàctil? (només el jugador 1)
    public bool UsingTouch => IsMain && GamepadInput.Mode == GamepadInput.ControlMode.Tactil;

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
        foreach (IFontControls f in Fonts)
        {
            Vector2 v = f.Move();
            if (v != Vector2.zero) return v;
        }
        return Vector2.zero;
    }

    // dash: espai (jugador 1) o el botó superior dret
    public bool DashPressed()
    {
        foreach (IFontControls f in Fonts) if (f.DashPressed()) return true;
        return false;
    }

    // dash cap al ratolí (jugador 1); false si no es pot triar la direcció
    public bool DashDirection(Vector2 from, Camera cam, out Vector2 dir)
    {
        foreach (IFontControls f in Fonts) if (f.DashDirection(from, cam, out dir)) return true;
        dir = Vector2.zero;
        return false;
    }

    // Les estàtiques accepten 'c' null (un jugador sense PlayerControls): llegeixen els controls del jugador 1.

    // apuntar amb el joystick dret (direcció normalitzada); false si és a la zona morta
    public static bool AimStick(PlayerControls c, float deadZone, out Vector2 aim)
    {
        foreach (IFontControls f in FontsOf(c))
            if (f.ByStick && f.Aim(Vector2.zero, null, deadZone, out aim)) { aim = aim.normalized; return true; }
        aim = Vector2.zero;
        return false;
    }

    // disparar cap on apunta el joystick: movent-lo o amb el gallet dret
    public static bool FireStickHeld(PlayerControls c, float deadZone)
    {
        foreach (IFontControls f in FontsOf(c)) if (f.ByStick && f.FireHeld(deadZone)) return true;
        return false;
    }

    // apuntar amb el cursor (direcció normalitzada, zero si és just a sobre); false si no hi ha ratolí o càmera
    public static bool AimCursor(PlayerControls c, Vector2 from, Camera cam, out Vector2 aim)
    {
        foreach (IFontControls f in FontsOf(c))
            if (!f.ByStick && f.Aim(from, cam, 0f, out aim)) { aim = aim.normalized; return true; }
        aim = Vector2.zero;
        return false;
    }

    // disparar cap al cursor: clic esquerre
    public static bool FireCursorHeld(PlayerControls c)
    {
        foreach (IFontControls f in FontsOf(c)) if (!f.ByStick && f.FireHeld(0f)) return true;
        return false;
    }

    // l'habilitat del xef: Q o clic dret (jugador 1) o el botó superior esquerre
    public static bool AbilityPressed(PlayerControls c)
    {
        foreach (IFontControls f in FontsOf(c)) if (f.AbilityPressed()) return true;
        return false;
    }

    // cap a on va l'habilitat (sense normalitzar); false: cap a l'últim tret
    public static bool AbilityAim(PlayerControls c, Vector2 from, Camera cam, out Vector2 aim)
    {
        foreach (IFontControls f in FontsOf(c)) if (f.AbilityAim(from, cam, out aim)) return true;
        aim = Vector2.zero;
        return false;
    }

    // bolcar una taula: E (jugador 1) o el botó de l'esquerra
    public static bool InteractPressed(PlayerControls c)
    {
        foreach (IFontControls f in FontsOf(c)) if (f.InteractPressed()) return true;
        return false;
    }

    // veure els teus plats: Tab o Select (sempre els controls del jugador 1)
    public static bool DishListHeld()
    {
        foreach (IFontControls f in FontsJ1) if (f.DishListHeld()) return true;
        return false;
    }

    // pausa: Esc o Start de qualsevol comandament; amb el menú obert, també B / cercle
    public static bool PausePressed(bool menuOpen)
    {
        foreach (IFontControls f in FontsPausa) if (f.PausePressed(menuOpen)) return true;
        return false;
    }

    // vibració: el jugador 1 com sempre (al mòbil, el telèfon); els companys, el seu comandament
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
