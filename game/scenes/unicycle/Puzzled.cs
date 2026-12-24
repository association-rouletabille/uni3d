using System;

namespace Uni3D;

/// <summary>
/// "Huh?": it straightens up while braking, then it rolls back a little while the frame leans back
/// under a level head. Right away, it cocks its head towards its shoulder, nose down, to look at you from
/// under, like a dog trying to understand. The head wobbles before settling.
/// Question marks pop up above it as it tilts, and shrink away as it straightens up.
/// </summary>
public sealed class Puzzled(double speed, double ridingPitch, double brakeDistance) : StandingTrick(speed, ridingPitch, brakeDistance)
{
    private const double _tuck = 18;        // degrees the nose goes down, whatever the frame does
    private const double _leanBack = 7;     // degrees the frame tips back
    private const double _rollBack = Math.Tau / 8 * Unicycle.WheelR;    // meters, meanwhile: 1/8 of a turn of the wheel
    private const double _tilt = 45;        // degrees, once settled. It first goes about 10 further
    private const double _turnIn = 15;      // degrees the nose turns back towards the middle, to look right in front of it
    private const double _dodge = 0.040;    // meters to the side, once settled
    private const double _tiltStart = 0.35; // seconds after stopping. Just before the lean ends, so that there is no pause
    private const double _wobbleRate = 1.7; // per second
    private const double _wobbleFade = 5;   // higher = settles sooner

    protected override double StandingTime => 2.70;

    protected override TrickPose Stand(double time)
    {
        double back = 1 - Ramp(time, 2.15, 2.65);
        double tilt = Wobble(time - _tiltStart) * back;
        double recoil = Ramp(time, 0.10, 0.40);
        double lean = Radians(_leanBack) * recoil * back;
        double look = Ramp(time, _tiltStart, _tiltStart + 0.35) * back;
        return new TrickPose(StandingPitch - lean, 0, Travel: -_rollBack * recoil, Saddle: new SaddlePose(
            Pitch: Radians(_tuck) * look + lean,   // the saddle follows the frame: make up for its lean
            Roll: Radians(_tilt) * tilt,
            Side: _dodge * tilt,
            Turn: -Radians(_turnIn) * look),
            Questions: tilt);   // so they wobble too
    }

    /// <summary>From 0 to 1 like a damped spring: too far, not far enough, then there.</summary>
    private static double Wobble(double time)
    {
        if (time <= 0)
        {
            return 0;
        }

        double angle = Math.Tau * _wobbleRate * time;
        return 1 - Math.Exp(-_wobbleFade * time) * (Math.Cos(angle) + _wobbleFade / (Math.Tau * _wobbleRate) * Math.Sin(angle));
    }
}
