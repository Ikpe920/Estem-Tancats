using UnityEngine;
using UnityEngine.InputSystem;

// =====================================================================
//  D'ON SURTEN ELS CONTROLS (teclat i ratolí, comandament...)
// =====================================================================
// Cada font només llegeix el seu aparell. PlayerControls decideix quines té cada jugador i en quin ordre es miren.
// No guarden cap estat de la partida.
internal interface IFontControls
{
    // moviment, sense normalitzar (zero si no es toca)
    Vector2 Move();

    // apunta amb un joystick (amb ajuda a apuntar, i recordant l'última direcció) o amb un cursor?
    bool ByStick { get; }
    // cap a on s'apunta des de 'from', sense normalitzar; false si ara no apunta enlloc
    bool Aim(Vector2 from, Camera cam, float deadZone, out Vector2 aim);
    bool FireHeld(float deadZone);

    bool DashPressed();
    // false: aquesta font no tria la direcció del dash (va cap on es mou el jugador)
    bool DashDirection(Vector2 from, Camera cam, out Vector2 dir);

    bool AbilityPressed();
    // false: l'habilitat va cap a l'últim tret
    bool AbilityAim(Vector2 from, Camera cam, out Vector2 aim);

    bool InteractPressed();          // bolcar una taula
    bool DishListHeld();             // veure els teus plats
    bool PausePressed(bool menuOpen); // obrir la pausa o, si ja és oberta, tancar-la
}

// la pantalla tàctil (ControlsTactils); només és del jugador 1
internal sealed class FontTactil : IFontControls
{
    public Vector2 Move() { return ControlsTactils.Moviment; }

    public bool ByStick => true;

    public bool Aim(Vector2 from, Camera cam, float deadZone, out Vector2 aim)
    {
        aim = ControlsTactils.Punteria;
        return aim.magnitude > deadZone;
    }

    // movent el joystick d'apuntar
    public bool FireHeld(float deadZone) { return ControlsTactils.Punteria.magnitude > deadZone; }

    public bool DashPressed() { return ControlsTactils.Premut(ControlsTactils.Boto.Dash); }

    public bool DashDirection(Vector2 from, Camera cam, out Vector2 dir) { dir = Vector2.zero; return false; }

    public bool AbilityPressed() { return ControlsTactils.Premut(ControlsTactils.Boto.Habilitat); }

    // cap on s'apunta, si hi ha un dit apuntant
    public bool AbilityAim(Vector2 from, Camera cam, out Vector2 aim) { return Aim(from, cam, 0.3f, out aim); }

    public bool InteractPressed() { return ControlsTactils.Premut(ControlsTactils.Boto.Bolcar); }

    public bool DishListHeld() { return ControlsTactils.PlatsMantingut; }

    public bool PausePressed(bool menuOpen) { return ControlsTactils.Premut(ControlsTactils.Boto.Pausa); }
}

// teclat i ratolí
internal sealed class FontTeclat : IFontControls
{
    // amb la pantalla tàctil no hi ha ratolí: l'Android en pot tenir un de virtual, i en mode de prova fa de dit
    static Mouse Ratoli => Plataforma.Tactil ? null : Mouse.current;

    // WASD i fletxes
    public Vector2 Move()
    {
        Vector2 v = Vector2.zero;
        Keyboard kb = Keyboard.current;
        if (kb == null) return v;
        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)  v.x -= 1f;
        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x += 1f;
        if (kb.sKey.isPressed || kb.downArrowKey.isPressed)  v.y -= 1f;
        if (kb.wKey.isPressed || kb.upArrowKey.isPressed)    v.y += 1f;
        return v;
    }

    public bool ByStick => false;

    // cap al cursor
    public bool Aim(Vector2 from, Camera cam, float deadZone, out Vector2 aim)
    {
        aim = Vector2.zero;
        Mouse ms = Ratoli;
        if (ms == null || cam == null) return false;
        aim = (Vector2)cam.ScreenToWorldPoint(ms.position.ReadValue()) - from;
        return true;
    }

    public bool FireHeld(float deadZone)
    {
        Mouse ms = Ratoli;
        return ms != null && ms.leftButton.isPressed;
    }

    public bool DashPressed()
    {
        Keyboard kb = Keyboard.current;
        return kb != null && kb.spaceKey.wasPressedThisFrame;
    }

    public bool DashDirection(Vector2 from, Camera cam, out Vector2 dir)
    {
        if (!Aim(from, cam, 0f, out dir)) return false;
        dir = dir.normalized;
        return dir != Vector2.zero;
    }

    // Q o clic dret
    public bool AbilityPressed()
    {
        Keyboard kb = Keyboard.current;
        Mouse ms = Ratoli;
        return (kb != null && kb.qKey.wasPressedThisFrame)
            || (ms != null && ms.rightButton.wasPressedThisFrame);
    }

    // cap al cursor, si no s'està jugant amb comandament
    public bool AbilityAim(Vector2 from, Camera cam, out Vector2 aim)
    {
        aim = Vector2.zero;
        if (GamepadInput.UsingGamepad) return false;
        return Aim(from, cam, 0f, out aim) && aim.sqrMagnitude > 0.01f;
    }

    public bool InteractPressed()
    {
        Keyboard kb = Keyboard.current;
        return kb != null && kb.eKey.wasPressedThisFrame;
    }

    public bool DishListHeld()
    {
        Keyboard kb = Keyboard.current;
        return kb != null && kb.tabKey.isPressed;
    }

    public bool PausePressed(bool menuOpen)
    {
        Keyboard kb = Keyboard.current;
        return kb != null && kb.escapeKey.wasPressedThisFrame;
    }
}

// un comandament; 'getPad' diu quin és ara mateix (pot canviar, o ser null)
internal sealed class FontComandament : IFontControls
{
    private readonly System.Func<Gamepad> getPad;

    public FontComandament(System.Func<Gamepad> getPad) { this.getPad = getPad; }

    // joystick esquerre
    public Vector2 Move()
    {
        Gamepad p = getPad();
        if (p == null) return Vector2.zero;
        Vector2 stick = p.leftStick.ReadValue();
        return stick.magnitude > PlayerControls.MoveDeadZone ? stick : Vector2.zero; // zona morta
    }

    public bool ByStick => true;

    // joystick dret
    public bool Aim(Vector2 from, Camera cam, float deadZone, out Vector2 aim)
    {
        Gamepad p = getPad();
        aim = p != null ? p.rightStick.ReadValue() : Vector2.zero;
        return p != null && aim.magnitude > deadZone;
    }

    // movent el joystick dret o amb el gallet dret
    public bool FireHeld(float deadZone)
    {
        Gamepad p = getPad();
        return p != null && (p.rightStick.ReadValue().magnitude > deadZone || p.rightTrigger.isPressed);
    }

    public bool DashPressed()
    {
        Gamepad p = getPad();
        return p != null && p.rightShoulder.wasPressedThisFrame;
    }

    public bool DashDirection(Vector2 from, Camera cam, out Vector2 dir) { dir = Vector2.zero; return false; }

    public bool AbilityPressed()
    {
        Gamepad p = getPad();
        return p != null && p.leftShoulder.wasPressedThisFrame;
    }

    public bool AbilityAim(Vector2 from, Camera cam, out Vector2 aim) { aim = Vector2.zero; return false; }

    public bool InteractPressed()
    {
        Gamepad p = getPad();
        return p != null && p.buttonWest.wasPressedThisFrame;
    }

    public bool DishListHeld()
    {
        Gamepad p = getPad();
        return p != null && p.selectButton.isPressed;
    }

    public bool PausePressed(bool menuOpen)
    {
        Gamepad p = getPad();
        if (p == null) return false;
        if (p.startButton.wasPressedThisFrame && CoopLocal.JoinFrame != Time.frameCount) return true; // si no és un jugador que s'uneix
        return menuOpen && p.buttonEast.wasPressedThisFrame; // B / cercle tanca el menú
    }
}
