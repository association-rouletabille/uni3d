using System;

namespace Uni3D;

/// <summary>
/// Hopeless: it stands still for a second, slumps forward, hangs its head and slowly shakes it in
/// disbelief. Then the head rises a little, the frame follows, and it rides on.
/// </summary>
public sealed class Sad(double speed, double ridingPitch, double brakeDistance) : StandingTrick(speed, ridingPitch, brakeDistance)
{
    private const double _slump = 16;       // degrees the frame tips forward
    private const double _sag = 0.05;       // and how much it shrinks
    private const double _droop = 30;       // degrees the saddle tips further than the frame
    private const double _halfRaised = 13;  // what is left of it when the frame starts to rise
    private const double _shakeAngle = 26;  // degrees to each side
    private const double _shakes = 3.5;     // left and right = one
    private const double _shakeStart = 2.3, _shakeEnd = 4.7;   // seconds after stopping

    protected override double StandingTime => 6.5;

    protected override TrickPose Stand(double time)
    {
        double slumped = Ramp(time, 1.0, 1.8) - Ramp(time, 5.6, 6.4);

        // The head follows the frame down, but leads the way up.
        double droop = _droop * Ramp(time, 1.3, 2.2)
            - (_droop - _halfRaised) * Ramp(time, 5.0, 5.5)
            - _halfRaised * Ramp(time, 5.7, 6.4);

        // It loses heart: each shake is a bit smaller than the last.
        double u = Math.Clamp((time - _shakeStart) / (_shakeEnd - _shakeStart), 0, 1);
        double shake = _shakeAngle * Mix(1, 0.55, u) * Ramp(u, 0, 0.12) * Ramp(1 - u, 0, 0.12) * Math.Sin(Math.Tau * _shakes * u);

        return new TrickPose(Radians(_slump * slumped), 0, Stretch: 1 - _sag * slumped,
            Saddle: new SaddlePose(Pitch: Radians(droop), Yaw: Radians(shake)));
    }
}
