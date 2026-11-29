using Godot;
using Otchlan.Core;
using Otchlan.Input;

namespace Otchlan.UI;

/// <summary>
/// Tablica sterowania na podłodze pokoju startowego 1. piętra (jak w Isaacu): obie kolumny naraz –
/// klawiatura+mysz i pad Xbox – niezależnie od urządzenia, którym gra gracz. Znika po wyjściu z pokoju.
/// Leży w świecie (jednostki pokoju), więc skaluje się razem z planszą.
/// </summary>
public partial class ControlsBoard : Control
{
    private static readonly (string label, string action, bool kbOnly)[] Rows =
    {
        ("Ruch", Act.GlyphMove, false),
        ("Celowanie", Act.GlyphAim, false),
        ("Strzał", Act.Fire, false),
        ("Zryw", Act.Dash, false),
        ("Umiejętność", Act.Ability, false),
        ("Weź / kup / rozmawiaj", Act.Interact, false),
        ("Statystyki", Act.Stats, false),
        ("Pauza", Act.Pause, false),
        ("Auto-celowanie", Act.AutoAim, true),
    };

    private readonly InputDevice _device;
    private float _alpha;
    public bool Shown = true;

    public ControlsBoard(InputDevice device) => _device = device;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = -3;   // na podłodze, pod postaciami
        var panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        var box = UiTheme.Box(new Color(0.06f, 0.03f, 0.1f, 0.62f), 16, 3, 0, new Color(1, 1, 1, 0.16f));
        box.SetContentMarginAll(12);
        panel.AddThemeStyleboxOverride("panel", box);
        AddChild(panel);
        var v = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        v.AddThemeConstantOverride("separation", 4);
        panel.AddChild(v);
        v.AddChild(Lbl(_device == InputDevice.Gamepad ? "PAD" : "KLAWIATURA + MYSZ", 17, UiTheme.Accent));
        var grid = new GridContainer { Columns = 2, MouseFilter = MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 3);
        v.AddChild(grid);
        foreach (var r in Rows)
        {
            if (r.kbOnly && _device == InputDevice.Gamepad) continue;
            var cell = new CenterContainer { CustomMinimumSize = new Vector2(64, 0), MouseFilter = MouseFilterEnum.Ignore };
            cell.AddChild(new GlyphIcon(r.action, 24) { ForceDevice = _device });
            grid.AddChild(cell);
            grid.AddChild(Lbl(r.label, 15, UiTheme.Text));
        }
        if (_device == InputDevice.KeyboardMouse)
            v.AddChild(Lbl("Z auto-celem: ruch myszą = celujesz sam", 12, UiTheme.TextDim));
        else
            v.AddChild(Lbl("Z auto-celem: prawa gałka = celujesz sam", 12, UiTheme.TextDim));
        Modulate = new Color(1, 1, 1, 0);
    }

    private static Label Lbl(string t, int size, Color c)
    {
        var l = Ui.Lbl(t, size, c);
        l.MouseFilter = MouseFilterEnum.Ignore;
        l.VerticalAlignment = VerticalAlignment.Center;
        return l;
    }

    public override void _Process(double delta)
    {
        _alpha = Mathf.MoveToward(_alpha, Shown ? 1 : 0, (float)delta * 3);
        Modulate = new Color(1, 1, 1, _alpha);
        if (!Shown && _alpha <= 0) QueueFree();
    }
}
