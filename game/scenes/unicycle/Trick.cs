using System;

namespace Uni3D;

/// <summary>
/// What a trick does to the unicycle at some point in time, compared to where it started.
/// Angles are in radians, forward > 0.
/// </summary>
/// <param name="Pitch">How far the frame is tipped.</param>
/// <param name="Riding">1 = still riding, 0 = standing. Fades the lean of a turn.</param>
/// <param name="Travel">Meters covered along the path, or beside it with Swerve.</param>
/// <param name="Offset">Meters rolled straight ahead, away from the path.</param>
/// <param name="Lift">Meters off the ground.</param>
/// <param name="Stretch">Height of the wheel and frame: 1 = normal.</param>
/// <param name="Spot">Where it hopped to, away from the path.</param>
/// <param name="Saddle">What the saddle does on top of following the frame.</param>
/// <param name="Swerve">Meters rolled to the left of the path. Spot.Turn has to face that way.</param>
/// <param name="Lean">How far it all leans to the left, on top of the lean of a turn.</param>
/// <param name="Stars">The ones that circle around its head.</param>
/// <param name="Questions">Size of the <see cref="QuestionMarks"/> above its head: 0 = none, 1 = normal.</param>
/// <param name="Skid">How many of the meters of Travel it slid, without turning the wheel.</param>
public readonly record struct TrickPose(
    double Pitch, double Riding, double Travel = 0, double Offset = 0, double Lift = 0, double Stretch = 1,
    Spot Spot = default, SaddlePose Saddle = default, double Swerve = 0, double Lean = 0, Stars Stars = default,
    double Questions = 0, double Skid = 0);

/// <summary>A place reached by hopping, so without turning the wheel.</summary>
/// <param name="Ahead">In meters.</param>
/// <param name="Side">In meters, left > 0.</param>
/// <param name="Turn">In radians, left > 0.</param>
public readonly record struct Spot(double Ahead, double Side, double Turn);

/// <summary>See <see cref="StarRing"/>.</summary>
/// <param name="Age">Seconds since they popped. None at 0 or before.</param>
/// <param name="Fade">1 = gone.</param>
public readonly record struct Stars(double Age, double Fade);

/// <summary>The saddle moves like a head, with its nose at the front. Angles are in radians.</summary>
/// <param name="Pitch">Nose down > 0, nose up &lt; 0.</param>
/// <param name="Yaw">Looks left > 0, as when saying no.</param>
/// <param name="Roll">Tilts towards its left shoulder > 0.</param>
/// <param name="Side">Meters to the left.</param>
/// <param name="Lift">Meters up. It never goes further than the springs allow.</param>
/// <param name="Steady">Holds it at its height above the frame: 0 = bounces freely on its springs, 1 = not at all.</param>
/// <param name="Turn">Turns left > 0 around the vertical, whatever its other angles. Yaw is around its own axis.</param>
/// <param name="Ahead">Meters forward.</param>
/// <param name="Level">1 = stays horizontal when the frame tips, 0 = tips with it.</param>
public readonly record struct SaddlePose(double Pitch = 0, double Yaw = 0, double Roll = 0, double Side = 0, double Lift = 0,
    double Steady = 0, double Turn = 0, double Ahead = 0, double Level = 0);

/// <summary>A movement written as a function of time. It ends at riding speed.</summary>
public abstract class Trick
{
    private const double _maxStopTime = 0.6;  // seconds, for very slow rides
    private const double _startTip = 4 * Math.PI / 180;    // the frame tips forward this much more while speeding up

    /// <summary>In seconds.</summary>
    public abstract double Duration { get; }

    public abstract TrickPose At(double time);

    /// <summary>
    /// Meters covered while slowing down from "speed" to 0, exactly at "distance" and after "duration"
    /// (u from 0 to 1): a cubic Hermite curve. With 1 - u, the same as speeding up, seen from the end.
    /// </summary>
    protected static double Brake(double u, double distance, double speed, double duration) =>
        distance * u * u * (3 - 2 * u) + speed * duration * u * (1 - u) * (1 - u);

    /// <summary>Seconds to stop within this distance: twice the time it takes at full speed, a constant deceleration.</summary>
    protected static double StopTime(double distance, double speed) => Math.Min(2 * distance / speed, _maxStopTime);

    /// <summary>From standing still to "speed" within "distance" and "duration". Its Travel starts at 0.</summary>
    protected static TrickPose RideOff(double time, double duration, double standingPitch, double ridingPitch, double distance, double speed)
    {
        double u = Math.Min(time / duration, 1), eased = Ease(u);
        return new TrickPose(Mix(standingPitch, ridingPitch, eased) + _startTip * Bump(u), eased,
            Travel: distance - Brake(1 - u, distance, speed, duration));
    }

    protected static double Mix(double a, double b, double t) => a + (b - a) * t;

    /// <summary>From 0 up to 1 in the middle, and back to 0.</summary>
    protected static double Bump(double u) => 16 * u * u * (1 - u) * (1 - u);

    /// <summary>From 0 to 1, starting and stopping gently.</summary>
    protected static double Ease(double u) => u * u * (3 - 2 * u);

    /// <summary>0 until "start", 1 from "end" on, gently in between.</summary>
    protected static double Ramp(double time, double start, double end) =>
        Ease(Math.Clamp((time - start) / (end - start), 0, 1));

    protected static double Radians(double degrees) => degrees * Math.PI / 180;
}
