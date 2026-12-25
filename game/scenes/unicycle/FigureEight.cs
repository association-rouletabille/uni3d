using System;
using Godot;

namespace Uni3D;

/// <summary>
/// A point that travels along a figure eight on the ground, centered on the origin.
///
/// The path is a lemniscate of Bernoulli, with t going from 0 to 2π:
///   x = a·cos t / (1 + sin² t),  y = a·sin t·cos t / (1 + sin² t)
/// Its curvature grows smoothly from 0 at the crossing to 3/a at the tips.
/// </summary>
public sealed class FigureEight
{
    private double _t = Math.PI / 2;  // start at the crossing

    /// <summary>Distance from the crossing to the tip of each loop, in meters (a).</summary>
    public double Size { get; set; } = 3;

    /// <summary>Path y points away from the camera, which is Godot's -Z.</summary>
    public Vector3 Position
    {
        get
        {
            double sin = Math.Sin(_t), cos = Math.Cos(_t);
            double d = 1 + sin * sin;
            return new Vector3((float)(Size * cos / d), 0, (float)(-Size * sin * cos / d));
        }
    }

    /// <summary>Direction of travel: radians around Y, 0 = towards -Z.</summary>
    public double Heading
    {
        get
        {
            // The derivative of the path (its length doesn't matter here).
            double sin = Math.Sin(_t);
            double dx = -sin * (3 - sin * sin);
            double dy = 1 - 3 * sin * sin;
            return Math.Atan2(-dx, dy);
        }
    }

    /// <summary>1 / radius of the turn, in 1/m: > 0 turning left, &lt; 0 turning right.</summary>
    public double Curvature
    {
        get
        {
            double sin = Math.Sin(_t);
            return 3 * Math.Cos(_t) / (Size * Math.Sqrt(1 + sin * sin));
        }
    }

    /// <summary>Move forward along the path, in meters.</summary>
    public void Advance(double distance)
    {
        // The path covers a / sqrt(1 + sin² t) meters per unit of t: divide by that to move at a constant speed.
        double sin = Math.Sin(_t);
        _t = (_t + distance * Math.Sqrt(1 + sin * sin) / Size) % Math.Tau;
    }

    /// <summary>Another one, at the same place.</summary>
    public FigureEight Copy() => new() { Size = Size, _t = _t };
}
