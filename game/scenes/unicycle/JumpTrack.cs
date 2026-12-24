using System;
using System.Collections.Generic;

namespace Uni3D;

/// <summary>
/// Jumps written one after the other. The wheel and frame squish when asked to, and stretch in the air.
/// Times are in seconds.
/// </summary>
/// <param name="squash">1 = as written, 0 = rigid, more = exaggerated.</param>
public sealed class JumpTrack(double squash)
{
    private const double _gravity = 38;        // m/s², about 4 g: snappy, as in the 2D animation

    private readonly record struct Arc(double Start, double End, double Height, Spot From, Spot To);

    private readonly List<Arc> _arcs = [];
    private readonly List<(double Time, double Stretch)> _stretch = [(0, 1)];

    /// <summary>Reach this stretch at this time.</summary>
    public void Squash(double time, double stretch) => _stretch.Add((time, stretch));

    /// <summary>Jump from the last spot to this one (default: where it all started). Returns the landing time.</summary>
    public double Jump(double start, double height, double takeoffStretch, Spot to = default)
    {
        double air = 2 * Math.Sqrt(2 * height / _gravity);
        double end = start + air;
        _arcs.Add(new Arc(start, end, height, _arcs.Count > 0 ? _arcs[^1].To : default, to));
        Squash(start + 0.18 * air, takeoffStretch);
        Squash(start + 0.50 * air, 1);
        Squash(start + 0.88 * air, 1.05);
        Squash(end, 1);
        return end;
    }

    public TrickPose At(double time, double pitch)
    {
        double lift = 0;
        Spot spot = default;
        foreach (Arc arc in _arcs)
        {
            if (time <= arc.Start)
            {
                break;
            }

            if (time >= arc.End)
            {
                spot = arc.To;
                continue;
            }

            double u = (time - arc.Start) / (arc.End - arc.Start);
            double v = 2 * u - 1;   // -1 = takeoff, 0 = top, 1 = landing
            lift = arc.Height * (1 - v * v);
            spot = new Spot(Mix(arc.From.Ahead, arc.To.Ahead, u), Mix(arc.From.Side, arc.To.Side, u), Mix(arc.From.Turn, arc.To.Turn, u));
        }
        return new TrickPose(pitch, 0, Lift: lift, Stretch: StretchAt(time), Spot: spot);
    }

    private double StretchAt(double time)
    {
        int next = _stretch.FindIndex(key => key.Time > time);
        if (next < 0)
        {
            return 1;
        }

        (double Time, double Stretch) from = _stretch[next - 1];
        (double Time, double Stretch) to = _stretch[next];
        double u = (time - from.Time) / (to.Time - from.Time);
        return Math.Max(0.4, 1 + squash * (Mix(from.Stretch, to.Stretch, u * u * (3 - 2 * u)) - 1));
    }

    private static double Mix(double a, double b, double t) => a + (b - a) * t;
}
