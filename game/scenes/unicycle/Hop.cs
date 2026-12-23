using System;
using System.Collections.Generic;

namespace Uni3D;

/// <summary>
/// Two small hops on the spot, then a big one, with the cranks horizontal.
///
/// It starts while riding: brake to a stop, hop, then speed up again. The wheel and frame squish before
/// each takeoff and after each landing, never before the tire touches the ground, and stretch in the air.
/// Angles are in radians, forward > 0.
/// </summary>
public sealed class Hop : Trick
{
    private const double _gravity = 38;        // m/s², about 4 g: snappy, as in the 2D animation
    private const double _maxBrakeTime = 0.6;  // seconds, for very slow rides
    private const double _brakeTip = 5 * Math.PI / 180;   // the frame tips back this much more while braking
    private const double _startTip = 4 * Math.PI / 180;    // and forward while speeding up

    private readonly record struct Jump(double Start, double End, double Height);

    private readonly double _speed, _ridingPitch, _pitch, _brakeDistance, _squash;
    private readonly double _brakeTime;
    private readonly double _hopTime;
    private readonly List<Jump> _jumps = [];
    private readonly List<(double Time, double Stretch)> _stretch = [(0, 1)];

    /// <param name="speed">Riding speed before and after, in m/s.</param>
    /// <param name="ridingPitch">How far the frame is tipped before and after.</param>
    /// <param name="brakeDistance">Meters to stop, and to get back to speed.</param>
    /// <param name="pitch">How far the frame is tipped while hopping.</param>
    /// <param name="smallHeight">In meters.</param>
    /// <param name="bigHeight">In meters.</param>
    /// <param name="squash">1 = as drawn, 0 = rigid, more = exaggerated.</param>
    public Hop(double speed, double ridingPitch, double brakeDistance, double pitch, double smallHeight, double bigHeight, double squash)
    {
        (_speed, _ridingPitch, _brakeDistance, _pitch, _squash) = (speed, ridingPitch, brakeDistance, pitch, squash);
        // Twice the time it takes at full speed: a constant deceleration.
        _brakeTime = Math.Min(2 * brakeDistance / speed, _maxBrakeTime);

        // Crouch, small hop, small hop, deeper crouch, big hop, impact. Times are seconds after the last landing.
        double time = 0;
        Squash(time + 0.070, 0.85);
        time = JumpAt(time + 0.096, smallHeight, 1.05);
        Squash(time + 0.042, 0.85);
        time = JumpAt(time + 0.096, smallHeight, 1.05);
        Squash(time + 0.044, 0.85);
        Squash(time + 0.114, 0.80);
        time = JumpAt(time + 0.160, bigHeight, 1.08);
        Squash(time + 0.042, 0.78);
        Squash(time + 0.162, 1);
        _hopTime = time + 0.162;
    }

    public override double Duration => _brakeTime + _hopTime + _brakeTime;

    public override TrickPose At(double time)
    {
        if (time < _brakeTime)
        {
            double u = time / _brakeTime, eased = Ease(u);
            return new TrickPose(Mix(_ridingPitch, _pitch, eased) - _brakeTip * Bump(u), 1 - eased,
                Travel: Brake(u, _brakeDistance, _speed, _brakeTime));
        }
        time -= _brakeTime;

        if (time < _hopTime)
        {
            return new TrickPose(_pitch, 0, Travel: _brakeDistance, Lift: LiftAt(time), Stretch: StretchAt(time));
        }

        time -= _hopTime;

        {
            double u = Math.Min(time / _brakeTime, 1), eased = Ease(u);
            return new TrickPose(Mix(_pitch, _ridingPitch, eased) + _startTip * Bump(u), eased,
                Travel: 2 * _brakeDistance - Brake(1 - u, _brakeDistance, _speed, _brakeTime));
        }
    }

    private void Squash(double time, double stretch) => _stretch.Add((time, stretch));

    /// <summary>Returns the landing time.</summary>
    private double JumpAt(double start, double height, double takeoffStretch)
    {
        double air = 2 * Math.Sqrt(2 * height / _gravity);
        double end = start + air;
        _jumps.Add(new Jump(start, end, height));
        Squash(start + 0.18 * air, takeoffStretch);
        Squash(start + 0.50 * air, 1);
        Squash(start + 0.88 * air, 1.05);
        Squash(end, 1);
        return end;
    }

    private double LiftAt(double time)
    {
        foreach (Jump jump in _jumps)
        {
            if (time <= jump.Start || time >= jump.End)
            {
                continue;
            }

            double u = 2 * (time - jump.Start) / (jump.End - jump.Start) - 1;   // -1 = takeoff, 0 = top, 1 = landing
            return jump.Height * (1 - u * u);
        }
        return 0;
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
        double stretch = Mix(from.Stretch, to.Stretch, Ease((time - from.Time) / (to.Time - from.Time)));
        return Math.Max(0.4, 1 + _squash * (stretch - 1));
    }

    /// <summary>From 0 up to 1 in the middle, and back to 0.</summary>
    private static double Bump(double u) => 16 * u * u * (1 - u) * (1 - u);
}
