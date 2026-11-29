using System.Linq;
using System.Threading.Tasks;
using Godot;
using Otchlan.Core;

namespace Otchlan.UI;

/// <summary>Narzędzie QA: otwiera nakładkę awansu i wysyła zdarzenia pada, wypisując, który element ma fokus.</summary>
public partial class UiProbe : Node
{
    public override void _Ready() => _ = Run();

    private async Task Frames(int n)
    {
        for (int i = 0; i < n; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private void Send(InputEvent e)
    {
        Godot.Input.ParseInputEvent(e);
    }

    private string Focused()
    {
        var f = GetViewport().GuiGetFocusOwner();
        return f == null ? "(brak)" : $"{f.GetType().Name} '{(f as Button)?.Text}' @ {f.GlobalPosition.X:0},{f.GlobalPosition.Y:0}";
    }

    private async Task Probe(string title, bool coop)
    {
        var scene = View.RunScene.Start(new View.RunSetup { Chars = coop ? new() { "rycerz", "mag" } : new() { "rycerz" }, Seed = 5, Slot = 0 });
        await Frames(3);
        if (coop)
        {
            scene.Sources.Clear();
            scene.Sources.Add(new View.GamepadSource(0));
            scene.Sources.Add(new View.GamepadSource(1));
        }
        var p = scene.Sim.Players[0];
        p.PendingLevelUps = 1;
        scene.OpenOverlay(View.RunScene.LevelUpFactory(scene, p));
        await Frames(30);
        GD.Print($"== {title}; start: ", Focused());
        foreach (var (name, ev) in new (string, InputEvent)[]
        {
            ("pad1 dpad prawo", new InputEventJoypadButton { ButtonIndex = JoyButton.DpadRight, Pressed = true, Device = 0 }),
            ("pad1 dpad prawo puść", new InputEventJoypadButton { ButtonIndex = JoyButton.DpadRight, Pressed = false, Device = 0 }),
            ("pad1 dpad prawo", new InputEventJoypadButton { ButtonIndex = JoyButton.DpadRight, Pressed = true, Device = 0 }),
            ("pad1 dpad prawo puść", new InputEventJoypadButton { ButtonIndex = JoyButton.DpadRight, Pressed = false, Device = 0 }),
            ("pad1 dpad dół", new InputEventJoypadButton { ButtonIndex = JoyButton.DpadDown, Pressed = true, Device = 0 }),
            ("pad1 dpad dół puść", new InputEventJoypadButton { ButtonIndex = JoyButton.DpadDown, Pressed = false, Device = 0 }),
            ("pad1 dpad góra", new InputEventJoypadButton { ButtonIndex = JoyButton.DpadUp, Pressed = true, Device = 0 }),
            ("pad1 dpad góra puść", new InputEventJoypadButton { ButtonIndex = JoyButton.DpadUp, Pressed = false, Device = 0 }),
            ("pad2 dpad lewo", new InputEventJoypadButton { ButtonIndex = JoyButton.DpadLeft, Pressed = true, Device = 1 }),
            ("pad2 dpad lewo puść", new InputEventJoypadButton { ButtonIndex = JoyButton.DpadLeft, Pressed = false, Device = 1 }),
            ("pad1 gałka lewo", new InputEventJoypadMotion { Axis = JoyAxis.LeftX, AxisValue = -1f, Device = 0 }),
            ("pad1 gałka puść", new InputEventJoypadMotion { Axis = JoyAxis.LeftX, AxisValue = 0f, Device = 0 }),
        })
        {
            Send(ev);
            await Frames(4);
            if (!name.EndsWith("puść")) GD.Print($"{name}: {Focused()}");
        }
        scene.CloseOverlay();
    }

    private async Task Nav(string title, Control screen, params string[] moves)
    {
        Game.I.ShowScreen(screen);
        await Frames(20);
        GD.Print($"== {title}; start: ", Focused());
        foreach (var m in moves)
        {
            var b = m switch { "P" => JoyButton.DpadRight, "L" => JoyButton.DpadLeft, "D" => JoyButton.DpadDown, _ => JoyButton.DpadUp };
            Send(new InputEventJoypadButton { ButtonIndex = b, Pressed = true, Device = 0 });
            await Frames(3);
            Send(new InputEventJoypadButton { ButtonIndex = b, Pressed = false, Device = 0 });
            await Frames(3);
            GD.Print($"  {m}: {Focused()}");
        }
    }

    private async Task StartShot(string path)
    {
        var scene = View.RunScene.Start(new View.RunSetup { Chars = new() { "rycerz" }, Seed = 5, Slot = 0 });
        await Frames(90);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        Game.I.Screenshot(path);
        GD.Print("zrzut: ", path);
    }

    private async Task Run()
    {
        if (Game.I.ArgValue("--start-shot") is { } shot)
        {
            await StartShot(shot);
            Game.I.Quit(0);
            return;
        }
        await Nav("sloty", new SlotSelect(), "P", "P", "D", "L", "U");
        await Nav("tryb", new ModeSelect(new NewRunFlow()), "P", "L", "D");
        await Nav("postać", new CharSelect(new NewRunFlow(), 0), "P", "P", "P", "P", "D", "D", "D", "L", "U", "U");
        await Nav("trudność", new DiffSelect(new NewRunFlow { Chars = new() { "rycerz" } }), "P", "P", "P", "D", "D", "U");
        await Probe("solo", false);
        await Probe("co-op (awans gracza 1)", true);
        Game.I.Quit(0);
    }
}
