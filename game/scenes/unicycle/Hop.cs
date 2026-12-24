namespace Uni3D;

/// <summary>
/// Two small hops on the spot, then a big one, with the cranks horizontal.
///
/// The wheel and frame squish before each takeoff and after each landing, never before the tire touches
/// the ground, and stretch in the air.
/// </summary>
public sealed class Hop : StandingTrick
{
    private readonly JumpTrack _jumps;

    protected override double StandingTime { get; }

    /// <param name="speed">Riding speed before and after, in m/s.</param>
    /// <param name="ridingPitch">How far the frame is tipped before and after, in radians.</param>
    /// <param name="brakeDistance">Meters to stop, and to get back to speed.</param>
    /// <param name="pitch">How far the frame is tipped while hopping, in radians.</param>
    /// <param name="smallHeight">In meters.</param>
    /// <param name="bigHeight">In meters.</param>
    /// <param name="squash">1 = as drawn, 0 = rigid, more = exaggerated.</param>
    public Hop(double speed, double ridingPitch, double brakeDistance, double pitch, double smallHeight, double bigHeight, double squash)
        : base(speed, ridingPitch, brakeDistance, pitch)
    {
        _jumps = new JumpTrack(squash);

        // Crouch, small hop, small hop, deeper crouch, big hop, impact. Times are seconds after the last landing.
        double time = 0;
        _jumps.Squash(time + 0.070, 0.85);
        time = _jumps.Jump(time + 0.096, smallHeight, 1.05);
        _jumps.Squash(time + 0.042, 0.85);
        time = _jumps.Jump(time + 0.096, smallHeight, 1.05);
        _jumps.Squash(time + 0.044, 0.85);
        _jumps.Squash(time + 0.114, 0.80);
        time = _jumps.Jump(time + 0.160, bigHeight, 1.08);
        _jumps.Squash(time + 0.042, 0.78);
        _jumps.Squash(time + 0.162, 1);
        StandingTime = time + 0.162;
    }

    protected override TrickPose Stand(double time) => _jumps.At(time, StandingPitch);
}
