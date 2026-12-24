using System;

namespace Uni3D;

/// <summary>
/// A trick done on the spot: brake to a stop, do it, then speed up again.
/// Angles are in radians, forward > 0.
/// </summary>
/// <param name="speed">Riding speed before and after, in m/s.</param>
/// <param name="ridingPitch">How far the frame is tipped before and after.</param>
/// <param name="brakeDistance">Meters to stop, and to get back to speed.</param>
/// <param name="standingPitch">How far the frame is tipped once stopped.</param>
public abstract class StandingTrick(double speed, double ridingPitch, double brakeDistance, double standingPitch = 0) : Trick
{
    private const double _maxBrakeTime = 0.6;  // seconds, for very slow rides
    private const double _brakeTip = 5 * Math.PI / 180;   // the frame tips back this much more while braking
    private const double _startTip = 4 * Math.PI / 180;    // and forward while speeding up

    // Twice the time it takes at full speed: a constant deceleration.
    private readonly double _brakeTime = Math.Min(2 * brakeDistance / speed, _maxBrakeTime);

    public sealed override double Duration => _brakeTime + StandingTime + _brakeTime;

    /// <summary>Seconds between braking and speeding up.</summary>
    protected abstract double StandingTime { get; }

    protected double StandingPitch { get; } = standingPitch;

    /// <summary>
    /// The pose once stopped, from 0 to <see cref="StandingTime"/>. It has to start at
    /// <see cref="StandingPitch"/>, and to start and end with everything else at rest. Only its Pitch, and
    /// its Travel (counted from where it stopped), may end elsewhere: the ride resumes from there.
    /// </summary>
    protected abstract TrickPose Stand(double time);

    public sealed override TrickPose At(double time)
    {
        if (time < _brakeTime)
        {
            double u = time / _brakeTime, eased = Ease(u);
            return new TrickPose(Mix(ridingPitch, StandingPitch, eased) - _brakeTip * Bump(u), 1 - eased,
                Travel: Brake(u, brakeDistance, speed, _brakeTime));
        }
        time -= _brakeTime;

        if (time < StandingTime)
        {
            TrickPose pose = Stand(time);
            return pose with { Travel = brakeDistance + pose.Travel };
        }
        time -= StandingTime;

        {
            double u = Math.Min(time / _brakeTime, 1), eased = Ease(u);
            TrickPose last = Stand(StandingTime);
            return new TrickPose(Mix(last.Pitch, ridingPitch, eased) + _startTip * Bump(u), eased,
                Travel: 2 * brakeDistance + last.Travel - Brake(1 - u, brakeDistance, speed, _brakeTime));
        }
    }

    /// <summary>From 0 up to 1 in the middle, and back to 0.</summary>
    private static double Bump(double u) => 16 * u * u * (1 - u) * (1 - u);
}
