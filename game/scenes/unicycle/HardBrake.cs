using System;

namespace Uni3D;

/// <summary>
/// The wheel locks at once, and the pedals with it: the unicycle leans back and skids straight ahead, with its saddle
/// level and a bit forward. It stands still for a moment, then rides off.
/// Angles are in radians, forward > 0.
/// </summary>
/// <param name="speed">How fast it goes when it brakes, in m/s.</param>
/// <param name="pitch">How far the frame is tipped at that time.</param>
/// <param name="lean">How far it leans to the left at that time.</param>
/// <param name="endSpeed">Riding speed after, in m/s.</param>
/// <param name="ridingPitch">How far the frame is tipped after.</param>
/// <param name="startDistance">Meters to get back to that speed.</param>
public sealed class HardBrake(double speed, double pitch, double lean, double endSpeed, double ridingPitch, double startDistance) : Trick
{
    private const double _grip = 4.5;           // m/s² lost while skidding. Less = longer skids
    private const double _leanBack = 24;        // degrees the frame tips back
    private const double _fullLeanSpeed = 2;    // m/s. It leans back less if it was slower
    private const double _leanTime = 0.16;      // seconds to lean back
    private const double _nod = 5;              // degrees the frame tips forward when it stops
    private const double _saddleAhead = 0.05;   // meters
    private const double _recovery = 0.35;      // seconds to stand upright, once stopped
    private const double _pause = 0.8;          // seconds between the stop and riding off, recovery included

    private readonly double _skidTime = speed / _grip;
    private readonly double _startTime = StopTime(startDistance, endSpeed);

    /// <summary>In meters: twice as fast skids four times as far.</summary>
    public double SkidDistance { get; } = speed * speed / (2 * _grip);

    public override double Duration => _skidTime + _pause + _startTime;

    public override TrickPose At(double time)
    {
        double stopped = _skidTime + _pause;
        if (time >= stopped)
        {
            TrickPose start = RideOff(time - stopped, _startTime, 0, ridingPitch, startDistance, endSpeed);
            return start with
            {
                Travel = SkidDistance + start.Travel, Skid = SkidDistance,
                Saddle = new SaddlePose(Level: 1 - start.Riding),
            };
        }

        double skidding = Math.Min(time, _skidTime);
        double skid = speed * skidding - _grip * skidding * skidding / 2;
        double braked = Ramp(time, 0, _leanTime);
        double back = braked - Ramp(time, _skidTime, _skidTime + _recovery);
        double nod = Ramp(time, _skidTime, _skidTime + _recovery) - Ramp(time, _skidTime + _recovery, stopped);
        return new TrickPose(
            pitch * (1 - braked) + Radians(_nod * nod - _leanBack * back) * Math.Min(speed / _fullLeanSpeed, 1),
            Riding: 0, Travel: skid, Skid: skid,
            Lean: lean * (1 - Ramp(time, 0, 2 * _leanTime)),
            Saddle: new SaddlePose(Ahead: _saddleAhead * back, Level: braked));
    }
}
