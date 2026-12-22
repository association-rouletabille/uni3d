using System;
using Godot;

namespace Uni3D;

/// <summary>
/// Rides its child <see cref="Unicycle"/> around a figure eight centered on this node, at constant speed.
///
/// The path is a lemniscate of Bernoulli, with t going from 0 to 2π:
///   x = a·cos t / (1 + sin² t),  y = a·sin t·cos t / (1 + sin² t)
/// Its curvature grows smoothly from 0 at the crossing to 3/a at the tips, so the lean does too.
/// </summary>
public partial class FigureEight : Node3D
{
    /// <summary>Distance from the crossing to the tip of each loop, in meters (a).</summary>
    [Export(PropertyHint.Range, "1,10,0.1")]
    public float Size { get; set; } = 3f;

    /// <summary>Meters per second.</summary>
    [Export(PropertyHint.Range, "0,5,0.1")]
    public float Speed { get; set; } = 1.6f;

    /// <summary>1 = the lean a real rider needs at this speed. More is cartoonish, 0 stays upright.</summary>
    [Export(PropertyHint.Range, "0,3,0.1")]
    public float LeanAmount { get; set; } = 2f;

    /// <summary>How far the frame tips forward while rolling, in degrees per m/s.</summary>
    [Export(PropertyHint.Range, "0,15,0.5")]
    public float ForwardLean { get; set; } = 6f;

    private const double Gravity = 9.81;

    private Unicycle _unicycle = null!;
    private double _t = Math.PI / 2;  // start at the crossing, upright

    public override void _Ready()
    {
        _unicycle = GetNode<Unicycle>("Unicycle");
        Place();
    }

    public override void _Process(double delta)
    {
        double distance = Speed * delta;
        double sin = Math.Sin(_t);
        // The path covers a / sqrt(1 + sin² t) meters per unit of t: divide by that to keep the speed constant.
        _t = (_t + distance * Math.Sqrt(1 + sin * sin) / Size) % Math.Tau;

        Place();
        _unicycle.Roll(distance);
    }

    private void Place()
    {
        double sin = Math.Sin(_t), cos = Math.Cos(_t);
        double d = 1 + sin * sin;

        double x = Size * cos / d;
        double y = Size * sin * cos / d;

        // Direction of travel: the derivative of the path (its length doesn't matter here).
        double dx = -sin * (3 - sin * sin);
        double dy = 1 - 3 * sin * sin;

        // > 0 turning left, < 0 turning right.
        double curvature = 3 * cos / (Size * Math.Sqrt(d));

        // Balanced turn (LeanAmount = 1): gravity and centrifugal force line up with the frame.
        double lean = LeanAmount * Math.Atan(Speed * Speed * curvature / Gravity);

        // Path y points away from the camera, which is Godot's -Z. The unicycle's origin is where
        // the tire touches the ground, so leaning pivots around that point. The tire is round:
        // without raising it a little, its side would sink into the ground.
        double rise = Unicycle.TireR * (1 - Math.Cos(lean));
        _unicycle.Position = new Vector3((float)x, (float)rise, (float)-y);
        _unicycle.Rotation = new Vector3(0, (float)Math.Atan2(-dx, dy), (float)lean);
        _unicycle.Pitch(Mathf.DegToRad(ForwardLean * Speed));
    }
}
