using System;
using Godot;
using Xunit;

namespace Uni3D.Tests;

public sealed class TrailTests
{
    private const double _step = 0.01;   // meters

    /// <summary>Skid lengths, from places all around the figure eight (its length is 5.244 times its size).</summary>
    public static TheoryData<double, double> Skids()
    {
        TheoryData<double, double> skids = [];
        foreach (double distance in new[] { 0, 0.4, 0.7, 1.9 })
        {
            for (int i = 0; i < 16; i++)
            {
                skids.Add(distance, i * 5.244 * 3 / 16);
            }
        }
        return skids;
    }

    [Theory]
    [MemberData(nameof(Skids))]
    public void SkidsInAStraightLine(double distance, double from)
    {
        Trail trail = At(from);
        Vector3 start = trail.Position;
        double heading = trail.Heading;

        trail.Skid(distance);
        Assert.True(start.DistanceTo(trail.Position) < 1e-4);
        trail.Advance(distance);

        Assert.Equal(distance, start.DistanceTo(trail.Position), 1e-4);
        Assert.Equal(0, Turn(heading, trail.Heading), 1e-4);
        Assert.Equal(0, trail.Curvature, 1e-4);
    }

    [Theory]
    [MemberData(nameof(Skids))]
    public void RidesBackToTheEightWithoutJumps(double distance, double from)
    {
        Trail trail = At(from);
        trail.Skid(distance);
        trail.Advance(distance);

        AssertSmoothWayBack(trail);
    }

    [Theory]
    [MemberData(nameof(Skids))]
    public void StaysCloseToTheEight(double distance, double from)
    {
        Trail trail = At(from);
        trail.Skid(distance);

        while (!trail.OnEight)
        {
            Assert.True(trail.Position.Length() < trail.Size + distance + 0.5);
            trail.Advance(_step);
        }
    }

    [Theory]
    [MemberData(nameof(Skids))]
    public void CanSkidAgainOnTheWayBack(double distance, double from)
    {
        Trail trail = At(from);
        trail.Skid(distance);
        Ride(trail, distance + 0.8);
        trail.Skid(distance);
        trail.Advance(distance);

        AssertSmoothWayBack(trail);
    }

    private static void AssertSmoothWayBack(Trail trail)
    {
        double length = 0;
        while (!trail.OnEight)
        {
            Vector3 position = trail.Position;
            double heading = trail.Heading, curvature = trail.Curvature;
            trail.Advance(_step);
            length += _step;

            Assert.True(length < 20, "It never gets back");
            Assert.Equal(_step, position.DistanceTo(trail.Position), 2e-3);
            Assert.True(Math.Abs(Turn(heading, trail.Heading)) < 0.03, "It turns too fast");
            Assert.True(Math.Abs(trail.Curvature - curvature) < 0.15, "Its lean jumps");
        }
    }

    private static Trail At(double distance)
    {
        Trail trail = new();
        Ride(trail, distance);
        return trail;
    }

    private static void Ride(Trail trail, double distance)
    {
        for (double done = 0; done < distance; done += _step)
        {
            trail.Advance(_step);
        }
    }

    private static double Turn(double from, double to) => Math.IEEERemainder(to - from, Math.Tau);
}
