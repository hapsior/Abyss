using System;
using System.Collections.Generic;
using Godot;
using Otchlan.Core;
using Otchlan.Input;
using Otchlan.Sim;

namespace Otchlan.View;

/// <summary>
/// Źródło wejścia jednego gracza. Każde źródło czyta tylko swoje urządzenie (klawiatura+mysz, prawa strona
/// klawiatury albo konkretny pad), więc w co-op naciśnięcia się nie mieszają. Przypisania pochodzą z InputMap.
/// </summary>
public abstract class InputSource
{
    protected readonly Dictionary<string, bool> Prev = new();

    public abstract InputDevice Device { get; }
    public abstract SimInput Read(RunScene scene, PlayerSim p);
    /// <summary>Auto-celowanie jest włączone, ale gracz właśnie celuje sam (HUD pokazuje to przy napisie AUTO-CEL).</summary>
    public bool ManualOverride { get; protected set; }
    /// <summary>Jak długo po ostatnim ruchu myszy / gałki celowanie zostaje ręczne, zanim wróci auto-celowanie.</summary>
    public const ulong ManualHoldMs = 1500;

    /// <summary>Czy zdarzenie pochodzi z urządzenia tego gracza (w co-opie menu awansu/sklepu słucha tylko właściciela).</summary>
    public virtual bool Owns(InputEvent e) => true;

    protected bool JustPressed(string action, bool now)
    {
        Prev.TryGetValue(action, out var was);
        Prev[action] = now;
        return now && !was;
    }

    /// <summary>Automatyczne celowanie w najbliższego wroga (zwraca false, gdy nie ma wrogów).</summary>
    protected static bool AutoAim(RunSim g, PlayerSim p, SimInput inp)
    {
        var e = g.NearestEnemy(p.X, p.Y, 900);
        if (e == null) return false;
        inp.Aim = MathF.Atan2(e.Y - p.Y, e.X - p.X);
        inp.Target = new Vector2(e.X, e.Y);
        return true;
    }
}

/// <summary>Klawiatura + mysz (gracz 1). Strzałki strzelają w kierunku jak w Isaacu.</summary>
public sealed class KeyboardMouseSource : InputSource
{
    public override InputDevice Device => InputDevice.KeyboardMouse;
    public bool AutoAimOn;
    private Vector2 _lastMouse = new(float.NaN, float.NaN);
    private ulong _manualUntil;
    private float _mouseAccum;
    /// <summary>Wyraźny ruch myszy w tej klatce / przytrzymany strzał lub strzałki.</summary>
    public bool MouseActive, ManualHeld;

    public override bool Owns(InputEvent e) => e is InputEventKey or InputEventMouse;

    public static bool KbPressed(string action)
    {
        if (!InputMap.HasAction(action)) return false;
        foreach (var e in InputMap.ActionGetEvents(action))
        {
            if (e is InputEventKey k && Godot.Input.IsPhysicalKeyPressed(k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode))
                return true;
            if (e is InputEventMouseButton mb && Godot.Input.IsMouseButtonPressed(mb.ButtonIndex))
                return true;
        }
        return false;
    }

    public override SimInput Read(RunScene scene, PlayerSim p)
    {
        var g = scene.Sim;
        var inp = new SimInput();
        var mv = new Vector2((KbPressed(Act.MoveRight) ? 1 : 0) - (KbPressed(Act.MoveLeft) ? 1 : 0),
            (KbPressed(Act.MoveDown) ? 1 : 0) - (KbPressed(Act.MoveUp) ? 1 : 0));
        inp.Move = mv.LengthSquared() > 1 ? mv.Normalized() : mv;
        var mouse = scene.MouseWorld();
        inp.Target = mouse;
        inp.Aim = MathF.Atan2(mouse.Y - p.Y, mouse.X - p.X);
        bool held = KbPressed(Act.Fire);
        inp.Fire = held;
        // ruch myszy = gracz chce celować sam: auto-celowanie ustępuje na ManualHoldMs od ostatniego ruchu
        ulong now = Time.GetTicksMsec();
        var ms = scene.GetViewport().GetMousePosition();
        // drgnięcie myszy to nie celowanie: liczy się dopiero wyraźny ruch (>30 px w krótkim czasie)
        if (!float.IsNaN(_lastMouse.X)) _mouseAccum = _mouseAccum * 0.85f + (ms - _lastMouse).Length();
        _lastMouse = ms;
        MouseActive = _mouseAccum > 30;
        if (MouseActive) _manualUntil = now + ManualHoldMs;
        bool manualWindow = now < _manualUntil;
        var shoot = new Vector2((KbPressed(Act.ShootRight) ? 1 : 0) - (KbPressed(Act.ShootLeft) ? 1 : 0),
            (KbPressed(Act.ShootDown) ? 1 : 0) - (KbPressed(Act.ShootUp) ? 1 : 0));
        ManualOverride = false;
        ManualHeld = held || shoot.LengthSquared() > 0;
        if (shoot.LengthSquared() > 0)
        {
            inp.Aim = shoot.Angle();
            inp.Target = new Vector2(p.X + MathF.Cos(inp.Aim) * 220, p.Y + MathF.Sin(inp.Aim) * 220);
            inp.Fire = true;
            inp.Manual = true;
        }
        else if (AutoAimOn && (held || manualWindow))
        {
            // celowanie ręczne przy włączonym auto-celu: strzał tam, gdzie mysz (bez przycisku – tylko gdy są wrogowie)
            inp.Manual = true;
            ManualOverride = true;
            if (!held && g.Enemies.Count > 0) inp.Fire = true;
        }
        else if (AutoAimOn && AutoAim(g, p, inp))
            inp.Fire = true;
        else
            inp.Manual = !AutoAimOn;
        inp.Dash = JustPressed(Act.Dash, KbPressed(Act.Dash));
        inp.Ability = JustPressed(Act.Ability, KbPressed(Act.Ability));
        inp.Interact = JustPressed(Act.Interact, KbPressed(Act.Interact));
        return inp;
    }
}

/// <summary>Prawa strona klawiatury (gracz 2 bez pada): strzałki – ruch, IJKL / numeryczne – strzał, inaczej auto-celowanie.</summary>
public sealed class KeyboardRightSource : InputSource
{
    public override InputDevice Device => InputDevice.KeyboardMouse;

    public override SimInput Read(RunScene scene, PlayerSim p)
    {
        var inp = new SimInput();
        var mv = new Vector2((KeyboardMouseSource.KbPressed(Act.P2Right) ? 1 : 0) - (KeyboardMouseSource.KbPressed(Act.P2Left) ? 1 : 0),
            (KeyboardMouseSource.KbPressed(Act.P2Down) ? 1 : 0) - (KeyboardMouseSource.KbPressed(Act.P2Up) ? 1 : 0));
        inp.Move = mv.LengthSquared() > 1 ? mv.Normalized() : mv;
        var shoot = new Vector2((KeyboardMouseSource.KbPressed(Act.P2ShootRight) ? 1 : 0) - (KeyboardMouseSource.KbPressed(Act.P2ShootLeft) ? 1 : 0),
            (KeyboardMouseSource.KbPressed(Act.P2ShootDown) ? 1 : 0) - (KeyboardMouseSource.KbPressed(Act.P2ShootUp) ? 1 : 0));
        inp.Aim = p.Aim;
        if (shoot.LengthSquared() > 0)
        {
            inp.Aim = shoot.Angle();
            inp.Target = new Vector2(p.X + MathF.Cos(inp.Aim) * 220, p.Y + MathF.Sin(inp.Aim) * 220);
            inp.Fire = true;
            inp.Manual = true;
        }
        else if (AutoAim(scene.Sim, p, inp))
            inp.Fire = true;
        inp.Dash = JustPressed(Act.P2Dash, KeyboardMouseSource.KbPressed(Act.P2Dash));
        inp.Ability = JustPressed(Act.P2Ability, KeyboardMouseSource.KbPressed(Act.P2Ability));
        inp.Interact = JustPressed(Act.P2Interact, KeyboardMouseSource.KbPressed(Act.P2Interact));
        return inp;
    }
}

/// <summary>Pad o danym numerze: lewa gałka – ruch, prawa – celowanie i strzał, RT – strzał, A/B/X – zryw/umiejętność/interakcja.</summary>
public sealed class GamepadSource : InputSource
{
    public int Joypad;
    public bool AutoAimOn;
    private float _lastAim;
    private ulong _manualUntil;

    public GamepadSource(int joypad) => Joypad = joypad;
    public override InputDevice Device => InputDevice.Gamepad;
    /// <summary>Prawa gałka wychylona (lub przed chwilą) albo wciśnięty spust – gracz celuje padem.</summary>
    public bool AimActive => Time.GetTicksMsec() < _manualUntil || TriggerHeld;
    public bool TriggerHeld;

    public override bool Owns(InputEvent e) => e switch
    {
        InputEventJoypadButton jb => jb.Device == Joypad,
        InputEventJoypadMotion jm => jm.Device == Joypad,
        _ => false,
    };

    private bool PadPressed(string action)
    {
        if (!InputMap.HasAction(action)) return false;
        foreach (var e in InputMap.ActionGetEvents(action))
        {
            if (e is InputEventJoypadButton jb && Godot.Input.IsJoyButtonPressed(Joypad, jb.ButtonIndex))
                return true;
            if (e is InputEventJoypadMotion jm && Godot.Input.GetJoyAxis(Joypad, jm.Axis) * MathF.Sign(jm.AxisValue) > 0.5f)
                return true;
        }
        return false;
    }

    private static Vector2 Stick(int dev, JoyAxis ax, JoyAxis ay, float dead)
    {
        var v = new Vector2(Godot.Input.GetJoyAxis(dev, ax), Godot.Input.GetJoyAxis(dev, ay));
        float l = v.Length();
        if (l < dead) return Vector2.Zero;
        return v / l * MathF.Min(1, (l - dead) / (1 - dead));
    }

    public override SimInput Read(RunScene scene, PlayerSim p)
    {
        var inp = new SimInput();
        var ls = Stick(Joypad, JoyAxis.LeftX, JoyAxis.LeftY, 0.2f);
        var dpad = new Vector2((Godot.Input.IsJoyButtonPressed(Joypad, JoyButton.DpadRight) ? 1 : 0) - (Godot.Input.IsJoyButtonPressed(Joypad, JoyButton.DpadLeft) ? 1 : 0),
            (Godot.Input.IsJoyButtonPressed(Joypad, JoyButton.DpadDown) ? 1 : 0) - (Godot.Input.IsJoyButtonPressed(Joypad, JoyButton.DpadUp) ? 1 : 0));
        inp.Move = ls.LengthSquared() > 0 ? ls : dpad.Normalized();
        var rs = Stick(Joypad, JoyAxis.RightX, JoyAxis.RightY, 0.3f);
        ulong now = Time.GetTicksMsec();
        if (rs.LengthSquared() > 0)
        {
            _lastAim = rs.Angle();
            inp.Fire = true;
            _manualUntil = now + 400;   // krótka pamięć kierunku po puszczeniu gałki, żeby celownik nie skakał
        }
        else if (inp.Move.LengthSquared() > 0.04f && !PadPressed(Act.Fire))
            _lastAim = Mathf.LerpAngle(_lastAim, inp.Move.Angle(), 0.15f);
        inp.Aim = _lastAim;
        TriggerHeld = PadPressed(Act.Fire);
        if (TriggerHeld) inp.Fire = true;
        bool manual = now < _manualUntil;
        ManualOverride = AutoAimOn && manual;
        if (AutoAimOn && !manual && AutoAim(scene.Sim, p, inp))
        {
            _lastAim = inp.Aim;
            inp.Fire = true;
        }
        else
            inp.Manual = true;
        inp.Target = new Vector2(p.X + MathF.Cos(inp.Aim) * 220, p.Y + MathF.Sin(inp.Aim) * 220);
        inp.Dash = JustPressed(Act.Dash, PadPressed(Act.Dash));
        inp.Ability = JustPressed(Act.Ability, PadPressed(Act.Ability));
        inp.Interact = JustPressed(Act.Interact, PadPressed(Act.Interact));
        return inp;
    }

    public bool PausePressed() => JustPressed(Act.Pause, PadPressed(Act.Pause));
}

/// <summary>
/// Gracz 1 w trybie solo: klawiatura+mysz i dowolny pad naraz. Ruch bierze z tego, co jest wciśnięte (gałka/krzyżak
/// albo WASD), a celowanie z urządzenia, którym gracz celował ostatnio – drgnięcie myszy albo klawisz Esc nie
/// „wyłącza” pada w trakcie gry.
/// </summary>
public sealed class SoloSource : InputSource
{
    private readonly KeyboardMouseSource _kb = new();
    private readonly GamepadSource _pad = new(0);
    private ulong _padT, _kbT;

    public override InputDevice Device => Game.I.InputMgr.LastDevice;

    public override SimInput Read(RunScene scene, PlayerSim p)
    {
        var im = Game.I.InputMgr;
        bool auto = Game.I.Settings.AutoAimP1 || scene.AutoAimToggled;
        _kb.AutoAimOn = auto;
        _pad.AutoAimOn = auto;
        if (im.LastJoypad >= 0) _pad.Joypad = im.LastJoypad;
        var k = _kb.Read(scene, p);
        var g = _pad.Read(scene, p);
        ulong now = Time.GetTicksMsec();
        if (g.Move.LengthSquared() > 0.01f || _pad.AimActive) _padT = now;
        if (k.Move.LengthSquared() > 0 || _kb.ManualHeld || _kb.MouseActive) _kbT = now;
        bool padAim = _padT > _kbT || _padT == _kbT && im.LastDevice == InputDevice.Gamepad;
        var inp = padAim ? g : k;
        inp.Move = g.Move.LengthSquared() > 0.01f ? g.Move : k.Move;
        inp.Dash = k.Dash | g.Dash;
        inp.Ability = k.Ability | g.Ability;
        inp.Interact = k.Interact | g.Interact;
        ManualOverride = padAim ? _pad.ManualOverride : _kb.ManualOverride;
        return inp;
    }
}

/// <summary>Sterowanie przez bota (autotest, zrzuty ekranu, symulacje).</summary>
public sealed class BotSource : InputSource
{
    private Tests.Bot _bot;
    public override InputDevice Device => InputDevice.Gamepad;

    public override SimInput Read(RunScene scene, PlayerSim p)
    {
        _bot ??= new Tests.Bot(scene.Sim, p, (ulong)(p.Idx + 11));
        return _bot.Input();
    }
}
