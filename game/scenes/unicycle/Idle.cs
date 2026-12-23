using System;

namespace Uni3D;

/// <summary>
/// Idling: rocking back and forth on the spot. The wheel swings under the saddle, so the frame tips
/// away from where the wheel goes.
///
/// It starts and ends at the center of the swings, at riding speed, so the ride flows into it and out
/// of it: a first swing forward that brakes, the swings themselves, then one from the back that
/// accelerates. Angles are in radians, forward > 0.
/// </summary>
/// <param name="speed">Riding speed before and after, in m/s.</param>
/// <param name="ridingPitch">How far the frame is tipped before and after.</param>
/// <param name="travel">How far the wheel goes forward of the center, in meters.</param>
/// <param name="lean">How far the frame tips back when the wheel is that far forward.</param>
/// <param name="pitch">How far the frame is tipped at the center.</param>
/// <param name="roundTrips">How many times the wheel goes forward, then backward.</param>
/// <param name="swingTime">Seconds from one end to the other.</param>
public sealed class Idle(double speed, double ridingPitch, double travel, double lean, double pitch, int roundTrips, double swingTime) : Trick
{
    /// <summary>The wheel goes less far backward than forward, so it doesn't look like a metronome.</summary>
    private const double _backwardFactor = 0.8;

    private readonly double _back = -_backwardFactor * travel;
    private readonly int _swings = 2 * roundTrips - 1;
    private readonly double _entryTime = JoinTime(travel, speed, swingTime);
    private readonly double _exitTime = JoinTime(_backwardFactor * travel, speed, swingTime);

    public override double Duration => _entryTime + _swings * swingTime + _exitTime;

    public override TrickPose At(double time)
    {
        if (time < _entryTime)
        {
            double u = time / _entryTime, eased = Ease(u);
            return new TrickPose(Mix(ridingPitch, PitchAt(travel), eased), 1 - eased, Offset: Brake(u, travel, speed, _entryTime));
        }
        time -= _entryTime;

        if (time < _swings * swingTime)
        {
            int swing = (int)(time / swingTime);
            double u = (1 - Math.Cos(Math.PI * (time / swingTime - swing))) / 2;
            double offset = swing % 2 == 0 ? Mix(travel, _back, u) : Mix(_back, travel, u);
            return new TrickPose(PitchAt(offset), 0, Offset: offset);
        }
        time -= _swings * swingTime;

        {
            // The same as braking, played backward.
            double u = Math.Min(time / _exitTime, 1), eased = Ease(u);
            return new TrickPose(Mix(PitchAt(_back), ridingPitch, eased), eased, Offset: -Brake(1 - u, -_back, speed, _exitTime));
        }
    }

    private double PitchAt(double offset) => pitch - lean * offset / travel;

    /// <summary>
    /// Seconds to brake over this distance. The factor 1.5 makes the braking start gently, from no
    /// deceleration at all. A slow ride doesn't make it longer than a swing.
    /// </summary>
    private static double JoinTime(double distance, double speed, double swingTime) =>
        Math.Min(1.5 * distance / speed, swingTime);
}
