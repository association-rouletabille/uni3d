using System;
using Godot;

namespace Uni3D;

/// <summary>
/// A way on the ground: straight ahead at first, then a curve that joins a figure eight.
///
/// The curve is a quintic Hermite, with u going from 0 to 1. Nothing jumps at its ends: neither the direction,
/// nor the curvature, so nor does the lean of the unicycle.
/// </summary>
public sealed class Detour
{
    private const int _samples = 30;
    // How much each defect costs, compared to a meter more
    private const double _smooth = 0.2, _sharp = 15, _stray = 4;

    private readonly Vector3 _start, _forward;     // of the curve
    private readonly Vector3 _c1, _c3, _c4, _c5;   // its coefficients (c2 = 0: it starts without turning)
    private double _straight;                      // meters left before the curve
    private double _u;

    /// <param name="position">Where it starts.</param>
    /// <param name="heading">In which direction, see <see cref="Heading"/>.</param>
    /// <param name="straight">Meters before the curve.</param>
    /// <param name="join">Where it ends.</param>
    /// <param name="leave">How long it keeps its first direction, compared to the distance to the join: 1 = turns at once.</param>
    /// <param name="arrive">The same at the other end.</param>
    public Detour(Vector3 position, double heading, double straight, FigureEight join, double leave, double arrive)
    {
        _forward = Forward(heading);
        _start = position + _forward * (float)straight;
        _straight = straight;

        // Speeds and accelerations at both ends, for u in seconds
        Vector3 way = join.Position - _start;
        float distance = Math.Max(way.Length(), 1);
        _c1 = _forward * (float)leave * distance;
        Vector3 end = Forward(join.Heading) * (float)arrive * distance;
        Vector3 turn = Left(end) * (float)join.Curvature * end.Length();
        _c3 = 10 * way - 6 * _c1 - 4 * end + turn / 2;
        _c4 = -15 * way + 8 * _c1 + 7 * end - turn;
        _c5 = 6 * way - 3 * _c1 - 3 * end + turn / 2;
    }

    public bool Over => _u >= 1;

    public Vector3 Position => _u > 0 ? PositionAt(_u) : _start - _forward * (float)_straight;

    /// <summary>Direction of travel: radians around Y, 0 = towards -Z.</summary>
    public double Heading
    {
        get
        {
            Vector3 velocity = Velocity(_u);
            return Math.Atan2(-velocity.X, -velocity.Z);
        }
    }

    /// <summary>1 / radius of the turn, in 1/m: > 0 turning left, &lt; 0 turning right.</summary>
    public double Curvature => CurvatureAt(_u);

    /// <summary>Meters to the end.</summary>
    public double Remaining
    {
        get
        {
            double length = 0;
            for (int i = 0; i < _samples; i++)
            {
                length += Velocity(Mathf.Lerp(_u, 1, (i + 0.5) / _samples)).Length();
            }
            return _straight + length * (1 - _u) / _samples;
        }
    }

    /// <summary>How bad this way is, more or less in meters: long, with sharp or sudden turns, above all sharper than
    /// "maxCurvature", or going further than "radius" from the center of the eight.</summary>
    public double Cost(double maxCurvature, double radius)
    {
        double length = 0, bend = 0, jerk = 0, sharpest = 0, furthest = 0, lastCurvature = 0;
        Vector3 last = Velocity(0);
        for (int i = 1; i <= _samples; i++)
        {
            // Compare directions, instead of using the curvature at some points: it could miss a sudden turn between them.
            Vector3 velocity = Velocity((double)i / _samples);
            double step = Math.Max((last.Length() + velocity.Length()) / 2 / _samples, 1e-3);
            double curvature = last.SignedAngleTo(velocity, Vector3.Up) / step;
            length += step;
            bend += curvature * curvature * step;
            jerk += (curvature - lastCurvature) * (curvature - lastCurvature) / step;
            sharpest = Math.Max(sharpest, Math.Abs(curvature));
            furthest = Math.Max(furthest, PositionAt((double)i / _samples).Length());
            (last, lastCurvature) = (velocity, curvature);
        }
        return length + bend + _smooth * jerk + _sharp * Math.Max(0, sharpest - maxCurvature) + _stray * Math.Max(0, furthest - radius);
    }

    /// <summary>Move forward, in meters. Returns those left once it is over.</summary>
    public double Advance(double distance)
    {
        if (_u == 0 && distance <= _straight)
        {
            _straight -= distance;   // also when it goes backward
            return 0;
        }

        distance -= _straight;
        _straight = 0;
        double speed = Velocity(_u).Length();
        _u += distance / speed;
        if (_u < 0)
        {
            _straight = -_u * speed;
            _u = 0;
        }
        return _u > 1 ? (_u - 1) * speed : 0;
    }

    private Vector3 PositionAt(double u) =>
        _start + (float)u * (_c1 + (float)(u * u) * (_c3 + (float)u * (_c4 + (float)u * _c5)));

    private Vector3 Velocity(double u) =>
        _c1 + (float)(u * u) * (3 * _c3 + (float)u * (4 * _c4 + (float)u * 5 * _c5));

    private double CurvatureAt(double u)
    {
        Vector3 velocity = Velocity(u);
        Vector3 acceleration = (float)u * (6 * _c3 + (float)u * (12 * _c4 + (float)u * 20 * _c5));
        double speed = velocity.Length();
        return acceleration.Dot(Left(velocity)) / Math.Max(speed * speed * speed, 1e-9);
    }

    private static Vector3 Forward(double heading) => new(-(float)Math.Sin(heading), 0, -(float)Math.Cos(heading));

    /// <summary>The same, turned a quarter to the left.</summary>
    private static Vector3 Left(Vector3 forward) => new(forward.Z, 0, -forward.X);
}
