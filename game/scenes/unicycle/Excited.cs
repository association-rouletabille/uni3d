using System;

namespace Uni3D;

/// <summary>
/// Like a puppy: the saddle trembles while the unicycle bounces forward, to the sides and back. Then a
/// high hop with a full turn in the air, which calms the saddle, and two small ones, left and right.
/// It ends in a crouch, leans forward, and rides off from there.
/// </summary>
public sealed class Excited : StandingTrick
{
    private const double _tremble = 0.012;     // meters up and down
    private const double _trembleRate = 11;    // per second
    private const double _spinHeight = 0.65;   // meters. Higher also means a slower turn
    private const double _launchLean = 16;     // degrees forward, after landing
    private const double _steady = 0.85;       // the saddle bounces this much less during the last hops, too quick for its springs

    /// <summary>Height of each hop before the high one, and where it lands. The last one goes back to the start.</summary>
    private static readonly (double Height, Spot To)[] _hops =
    [
        (0.09, new Spot(0.16, 0, 0)),
        (0.07, new Spot(0.12, 0.15, Radians(20))),
        (0.10, new Spot(0.12, -0.15, Radians(-20))),
        (0.06, new Spot(0.20, -0.04, Radians(-8))),
        (0.05, new Spot(0.20, 0.04, Radians(12))),
        (0.08, default),
    ];

    /// <summary>The same after the high one, which made a full turn. The last one goes back to the start.</summary>
    private static readonly (double Height, Spot To)[] _lastHops =
    [
        (0.07, new Spot(0, 0.12, Math.Tau + Radians(10))),
        (0.06, new Spot(0, 0, Math.Tau)),
    ];

    private readonly JumpTrack _jumps;
    private readonly double _spinLanding, _landing;   // from the high hop, and from the last one

    protected override double StandingTime { get; }

    /// <param name="speed">Riding speed before and after, in m/s.</param>
    /// <param name="ridingPitch">How far the frame is tipped before and after, in radians.</param>
    /// <param name="brakeDistance">Meters to stop, and to get back to speed.</param>
    /// <param name="squash">1 = as drawn, 0 = rigid, more = exaggerated.</param>
    public Excited(double speed, double ridingPitch, double brakeDistance, double squash) : base(speed, ridingPitch, brakeDistance)
    {
        _jumps = new JumpTrack(squash);
        double time = Bounce(0.35, _hops);   // trembles on the spot first
        // Gathers itself, then spins. A full turn ends where it started, so the ride resumes without a jump.
        _jumps.Squash(time + 0.045, 0.85);
        _jumps.Squash(time + 0.150, 0.76);
        _spinLanding = _jumps.Jump(time + 0.200, _spinHeight, 1.10, new Spot(0, 0, Math.Tau));
        _jumps.Squash(_spinLanding + 0.060, 0.80);

        _landing = Bounce(_spinLanding + 0.070, _lastHops);
        _jumps.Squash(_landing + 0.060, 0.84);
        _jumps.Squash(_landing + 0.220, 0.87);
        _jumps.Squash(_landing + 0.500, 1);
        StandingTime = _landing + 0.50;
    }

    /// <summary>Small hops in quick succession. Returns the last landing time.</summary>
    private double Bounce(double time, (double Height, Spot To)[] hops)
    {
        foreach ((double height, Spot to) in hops)
        {
            _jumps.Squash(time + 0.045, 0.87);
            time = _jumps.Jump(time + 0.080, height, 1.05, to);
        }
        return time;
    }

    protected override TrickPose Stand(double time)
    {
        double strength = Ramp(time, 0, 0.15) * (1 - Ramp(time, _spinLanding - 0.25, _spinLanding));
        double steady = _steady * (Ramp(time, _spinLanding, _spinLanding + 0.12) - Ramp(time, _landing + 0.25, _landing + 0.50));
        double lean = Radians(_launchLean) * Ramp(time, _landing + 0.12, _landing + 0.45);
        return _jumps.At(time, StandingPitch + lean) with
        {
            Saddle = new SaddlePose(Lift: _tremble * strength * Math.Sin(Math.Tau * _trembleRate * time), Steady: steady),
        };
    }
}
