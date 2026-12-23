using System;

namespace Uni3D;

/// <summary>
/// What a trick does to the unicycle at some point in time, compared to where it started.
/// Angles are in radians, forward > 0.
/// </summary>
/// <param name="Pitch">How far the frame is tipped.</param>
/// <param name="Riding">1 = still riding, 0 = standing. Fades the lean of a turn.</param>
/// <param name="Travel">Meters rolled along the path.</param>
/// <param name="Offset">Meters rolled straight ahead, away from the path.</param>
/// <param name="Lift">Meters off the ground.</param>
/// <param name="Stretch">Height of the wheel and frame: 1 = normal.</param>
public readonly record struct TrickPose(
    double Pitch, double Riding, double Travel = 0, double Offset = 0, double Lift = 0, double Stretch = 1);

/// <summary>A movement written as a function of time. It starts and ends at riding speed.</summary>
public abstract class Trick
{
    /// <summary>In seconds.</summary>
    public abstract double Duration { get; }

    public abstract TrickPose At(double time);

    /// <summary>
    /// Meters covered while slowing down from "speed" to 0, exactly at "distance" and after "duration"
    /// (u from 0 to 1): a cubic Hermite curve. With 1 - u, the same as speeding up, seen from the end.
    /// </summary>
    protected static double Brake(double u, double distance, double speed, double duration) =>
        distance * u * u * (3 - 2 * u) + speed * duration * u * (1 - u) * (1 - u);

    protected static double Mix(double a, double b, double t) => a + (b - a) * t;

    /// <summary>From 0 to 1, starting and stopping gently.</summary>
    protected static double Ease(double u) => u * u * (3 - 2 * u);
}
