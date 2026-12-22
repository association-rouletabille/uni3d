using Godot;

namespace Uni3D;

/// <summary>Shows the frame rate, which Godot measures once per second.</summary>
public partial class FpsCounter : Label
{
    public override void _Process(double delta) => Text = $"{Engine.GetFramesPerSecond():0} FPS";
}
