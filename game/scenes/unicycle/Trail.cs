using System;
using Godot;

namespace Uni3D;

/// <summary>
/// What the unicycle follows on the ground: a <see cref="FigureEight"/>, which it can leave by skidding straight
/// ahead. It then rides back to the eight along a <see cref="Detour"/>.
/// </summary>
public sealed class Trail
{
    // How it chooses where to join the eight, in meters
    private const double _nearest = 0.6;       // from where it would be if it hadn't skidded
    private const double _farthest = 9;
    private const double _step = 0.3;
    private const double _maxCurvature = 1.3;  // 1/m. A bit more than at the tips of the default eight
    private static readonly double[] _swings = [0.5, 0.8, 1.2, 1.7, 2.4, 3.4];   // how wide the way back may turn, at both ends

    private FigureEight _eight = new();
    private Detour? _detour;   // null on the eight. Otherwise, the eight waits where they join

    /// <summary>Distance from the crossing to the tip of each loop, in meters.</summary>
    public double Size
    {
        get => _eight.Size;
        set => _eight.Size = value;
    }

    public Vector3 Position => _detour?.Position ?? _eight.Position;

    /// <summary>Direction of travel: radians around Y, 0 = towards -Z.</summary>
    public double Heading => _detour?.Heading ?? _eight.Heading;

    /// <summary>1 / radius of the turn, in 1/m: > 0 turning left, &lt; 0 turning right.</summary>
    public double Curvature => _detour?.Curvature ?? _eight.Curvature;

    /// <summary>False on the way back to the eight.</summary>
    public bool OnEight => _detour == null;

    /// <summary>Move forward, in meters.</summary>
    public void Advance(double distance)
    {
        if (_detour != null)
        {
            distance = _detour.Advance(distance);
            if (!_detour.Over)
            {
                return;
            }
            _detour = null;
        }
        _eight.Advance(distance);
    }

    /// <summary>From here, go straight ahead for this many meters, then back to the eight.</summary>
    public void Skid(double distance)
    {
        Vector3 position = Position;
        double heading = Heading;

        // Try to join the eight at many places, more or less directly, and keep the best way.
        FigureEight join = _eight.Copy();
        join.Advance(distance + _nearest - (_detour?.Remaining ?? 0));
        FigureEight bestJoin = join;
        double bestCost = double.PositiveInfinity;
        for (double ahead = _nearest; ahead <= _farthest; ahead += _step)
        {
            foreach (double leave in _swings)
            {
                foreach (double arrive in _swings)
                {
                Detour detour = new(position, heading, distance, join, leave, arrive);
                double cost = detour.Cost(_maxCurvature, Size);
                if (cost < bestCost)
                {
                    (bestCost, _detour, bestJoin) = (cost, detour, join.Copy());
                }
                }
            }
            join.Advance(_step);
        }
        _eight = bestJoin;
    }
}
