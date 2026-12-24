using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Uni3D.Modeling;
using static Uni3D.Modeling.Scad;

namespace Uni3D;

/// <summary>
/// A fat question mark above the saddle, between two smaller ones that lean outward like a fan.
/// They always face the camera, wherever the unicycle is.
/// They only depend on <see cref="TrickPose.Questions"/>: nothing to start or stop.
/// </summary>
public partial class QuestionMarks : ShapeModel
{
    private const double _gap = 0.23;         // meters from the middle of the saddle to the middle of the big dot, clears a tilted saddle

    // The big one
    private const double _strokeR = 0.056;    // half thickness
    private const double _dotR = 0.061;
    private const double _hookR = 0.088;      // of the hook's middle line
    private const double _hookH = 0.289;      // height of its center above the middle of the dot

    protected override IEnumerable<Part> Parts() =>
    [
        new("marks", Union(
            Mark(),
            Mark().Scale(0.50).Rotate(0, -25, 0).Translate(-0.160, 0, 0.020),
            Mark().Scale(0.65).Rotate(0, 22, 0).Translate(0.190, 0, 0.030)).Glossy("#f7a600")),
    ];

    public override void _Ready()
    {
        base._Ready();
        Node3D marks = GetPart("marks").Require();
        marks.Visible = false;
        marks.GetChild<GeometryInstance3D>(0).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;   // they only exist in its head
    }

    /// <summary>Place them above the head (in the axes of this node's parent). Call it once per frame.</summary>
    /// <param name="size">0 = hidden, 1 = normal. They grow from the big dot.</param>
    /// <param name="head">The middle of the saddle.</param>
    public void Pose(double size, Transform3D head)
    {
        Node3D marks = GetPart("marks").Require();
        marks.Visible = size > 0;
        if (!marks.Visible)
        {
            return;
        }

        Vector3 position = head.Origin + Vector3.Up * (float)_gap;
        Basis facing = Basis.Identity;
        if (GetViewport().GetCamera3D() is { } camera)
        {
            facing = Basis.LookingAt(ToLocal(camera.GlobalPosition) - position, useModelFront: true);
        }
        marks.Transform = new Transform3D(facing.Scaled(Vector3.One * (float)size), position);
    }

    // ------------------------------------------------------------------ shapes

    /// <summary>The big one, seen from the front. Its origin is the middle of its dot.</summary>
    private static Shape Mark() => Union(Hook(), Dot());

    private static Shape Dot() => Sphere(_dotR);

    /// <summary>A thick round stroke: most of a circle, from the left over the top, then a bend into the stem.</summary>
    private static Shape Hook()
    {
        const int arcSteps = 48, bendSteps = 14, capSteps = 10;

        // Points of a circle as large as the hook. Angles in degrees: 0 = right, 90 = top.
        static IEnumerable<Vector2> Arc(double x, double height, double from, double to, int steps) =>
            Enumerable.Range(0, steps + 1).Select(i => (from + (to - from) * i / steps) * Math.PI / 180)
                .Select(a => new Vector2((float)(x + _hookR * Math.Cos(a)), (float)(height + _hookR * Math.Sin(a))));

        // The middle line. The second circle touches the first one where they meet, and ends straight down,
        // under the center of the first: a smooth S, without a crease.
        List<Vector2> line =
        [
            .. Arc(0, _hookH, 170, -60, arcSteps),
            .. Arc(_hookR, _hookH - Math.Sqrt(3) * _hookR, 120, 180, bendSteps).Skip(1),
        ];

        // Ring around the line at point i, moved along it to round off the ends
        Vector3[] Ring(int i, double shift, double size)
        {
            Vector2 along = (line[Math.Min(i + 1, line.Count - 1)] - line[Math.Max(i - 1, 0)]).Normalized();
            Vector2 center = line[i] + along * (float)shift, across = new Vector2(-along.Y, along.X) * (float)size;
            return Ellipse(new Vector3(center.X, 0, center.Y), new Vector3(across.X, 0, across.Y), new Vector3(0, (float)size, 0), fn: 32);
        }

        IEnumerable<double> cap = Enumerable.Range(1, capSteps - 1).Select(i => Math.PI / 2 * i / capSteps);
        return Loft(
        [
            .. cap.Select(a => Ring(0, -_strokeR * Math.Cos(a), _strokeR * Math.Sin(a))),
            .. Enumerable.Range(0, line.Count).Select(i => Ring(i, 0, _strokeR)),
            .. cap.Reverse().Select(a => Ring(line.Count - 1, _strokeR * Math.Cos(a), _strokeR * Math.Sin(a))),
        ]);
    }
}
