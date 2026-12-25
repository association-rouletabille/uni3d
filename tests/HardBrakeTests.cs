using System;
using Xunit;

namespace Uni3D.Tests;

public sealed class HardBrakeTests
{
    private const double _pitch = 0.3, _lean = 0.4, _endSpeed = 1.6, _ridingPitch = 0.17;

    private static HardBrake New(double speed) => new(speed, _pitch, _lean, _endSpeed, _ridingPitch, startDistance: 0.35);

    [Fact]
    public void SkidsFurtherWhenFaster() => Assert.True(New(3.6).SkidDistance > 2 * New(2.2).SkidDistance);

    [Theory]
    [InlineData(0)]
    [InlineData(2.2)]
    [InlineData(3.6)]
    public void SlidesThenRolls(double speed)
    {
        HardBrake brake = New(speed);
        TrickPose last = brake.At(0);
        Assert.Equal(new TrickPose(_pitch, 0, Lean: _lean), last with { Saddle = default });

        for (double time = 0; time < brake.Duration; time += 0.001)
        {
            TrickPose pose = brake.At(time);
            Assert.True(pose.Travel >= last.Travel - 1e-9, "It goes backward");
            Assert.True(Math.Abs(pose.Travel - last.Travel) < 0.005 && Math.Abs(pose.Pitch - last.Pitch) < 0.01, "It jumps");
            if (pose.Skid < brake.SkidDistance - 1e-9)
            {
                Assert.Equal(pose.Travel, pose.Skid, 1e-9);   // the wheel doesn't turn at all
            }
            last = pose;
        }

        TrickPose end = brake.At(brake.Duration);
        Assert.Equal(brake.SkidDistance, end.Skid, 1e-9);
        Assert.Equal(brake.SkidDistance + 0.35, end.Travel, 1e-9);
        Assert.Equal(_ridingPitch, end.Pitch, 1e-9);
        Assert.Equal(1, end.Riding, 1e-9);
    }
}
