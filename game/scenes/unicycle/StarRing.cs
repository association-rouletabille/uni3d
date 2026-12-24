using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Uni3D.Modeling;
using static Uni3D.Modeling.Scad;

namespace Uni3D;

/// <summary>
/// Golden stars that circle around the saddle, each spinning around its own axis. They pop out of
/// a cloud of white bubbles, which grow and burst.
/// Everything only depends on <see cref="Stars"/>: nothing to start or stop.
/// </summary>
public partial class StarRing : ShapeModel
{
    private const int _starCount = 5;
    private const double _ringR = 0.34;       // meters
    private const double _ringH = 0.19;       // above the middle of the saddle
    private const double _turns = 0.45;       // per second
    private const double _starTurns = 0.8;    // per second, around its own axis
    private const double _starR = 0.075;      // to the tips
    private const double _notchR = 0.041;     // to the corners between them
    private const double _starT = 0.026;      // half thickness
    private const double _popStart = 0.04;    // seconds after the first bubbles
    private const double _popTime = 0.30;     // seconds to reach full size

    private const int _bubbleCount = 20;
    private const double _bubbleTime = 0.60;  // seconds from appearing to bursting
    private const double _burst = 0.75;       // when it bursts: 1 = at the very end

    /// <summary>Where each bubble appears around the ring, its size and its delay.</summary>
    private static readonly Bubble[] _bubbles = ScatterBubbles();

    private bool _shown;

    private sealed record Bubble(double Angle, double R, double Height, double Size, double Start);

    protected override IEnumerable<Part> Parts() =>
    [
        .. Enumerable.Range(0, _starCount).Select(i => new Part(StarName(i), Star().Glossy("#f7a600"))),
        .. _bubbles.Select((bubble, i) => new Part(BubbleName(i), Sphere(bubble.Size, fn: 24).Color("#d5dde8"))),
    ];

    public override void _Ready()
    {
        base._Ready();
        foreach (string name in Enumerable.Range(0, _starCount).Select(StarName).Concat(_bubbles.Select((_, i) => BubbleName(i))))
        {
            Node3D part = GetPart(name).Require();
            part.Visible = false;
            Skin(part).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;   // they only exist in its head
        }
    }

    /// <summary>Place everything around the head (in the axes of this node's parent). Call it once per frame.</summary>
    public void Pose(Stars stars, Transform3D head)
    {
        bool wasShown = _shown;
        _shown = stars.Age > 0;
        if (!_shown && !wasShown)
        {
            return;   // already hidden
        }

        // The ring follows part of the head's tilt, but doesn't turn with it.
        Basis tilt = new(Quaternion.Identity.Slerp(new Quaternion(Vector3.Up, head.Basis.Y.Normalized()), 0.5f));
        Vector3 OnRing(double angle, double r, double height) =>
            head.Origin + tilt * new Vector3((float)(r * Math.Cos(angle)), (float)(_ringH + height), (float)(-r * Math.Sin(angle)));

        for (int i = 0; i < _starCount; i++)
        {
            double size = Pop((stars.Age - _popStart) / _popTime);
            double angle = Math.Tau * (stars.Age * _turns + (double)i / _starCount);
            // Half a turn looks the same: spread over it, so that they are never all seen edge-on.
            double turn = Math.Tau * stars.Age * _starTurns + Math.PI * i / _starCount;
            Show(StarName(i), OnRing(angle, _ringR, 0), tilt * new Basis(Vector3.Up, (float)turn), size, stars.Fade);
        }

        for (int i = 0; i < _bubbles.Length; i++)
        {
            Bubble bubble = _bubbles[i];
            double u = (stars.Age - bubble.Start) / _bubbleTime;
            double grown = 1 - Math.Pow(1 - Math.Clamp(u / _burst, 0, 1), 3);
            double burst = Math.Clamp((u - _burst) / (1 - _burst), 0, 1);
            Vector3 position = OnRing(bubble.Angle, bubble.R + 0.07 * grown, bubble.Height + 0.05 * u);
            Show(BubbleName(i), position, Basis.Identity, grown * (1 + 0.35 * burst), burst);
        }
    }

    private void Show(string name, Vector3 position, Basis basis, double size, double fade)
    {
        Node3D part = GetPart(name).Require();
        part.Visible = size > 0 && fade < 1;
        if (part.Visible)
        {
            part.Transform = new Transform3D(basis.Scaled(Vector3.One * (float)size), position);
            Skin(part).Transparency = (float)fade;
        }
    }

    /// <summary>From 0 to 1, a bit too far first.</summary>
    private static double Pop(double u)
    {
        const double overshoot = 2.2;
        double left = 1 - Math.Clamp(u, 0, 1);
        return 1 - left * left * ((overshoot + 1) * left - overshoot);
    }

    private static GeometryInstance3D Skin(Node3D part) => part.GetChild<GeometryInstance3D>(0);

    private static string StarName(int i) => $"star_{i}";

    private static string BubbleName(int i) => $"bubble_{i}";

    // ------------------------------------------------------------------ shapes

    /// <summary>A plump star with rounded tips, standing up, one tip at the top.</summary>
    private static Shape Star()
    {
        const int sides = 80, layers = 12;
        Vector3[] outline = Enumerable.Range(0, sides).Select(i =>
        {
            const double half = Math.PI / _starCount;   // from a tip to the next corner
            double angle = Math.Tau * i / sides;
            double fromTip = Math.Abs(Math.IEEERemainder(angle, 2 * half));
            fromTip = Math.Sqrt(fromTip * fromTip + 0.015);   // rounds the tip
            // Straight line from the tip to the corner
            double r = _starR * _notchR * Math.Sin(half)
                / (_starR * Math.Sin(fromTip) + _notchR * Math.Sin(half - fromTip));
            return new Vector3((float)(r * Math.Sin(angle)), 0, (float)(r * Math.Cos(angle)));
        }).ToArray();

        return Loft(Enumerable.Range(1, layers - 1).Select(i =>
        {
            double a = Math.PI * i / layers;
            Vector3 shift = new(0, (float)(_starT * Math.Cos(a)), 0);
            return outline.Select(p => p * (float)Math.Sin(a) + shift).ToArray();
        }));
    }

    /// <summary>All around the ring, but not too evenly. Always the same ones.</summary>
    private static Bubble[] ScatterBubbles()
    {
        Random random = new(5);
        double Between(double a, double b) => a + (b - a) * random.NextDouble();
        return Enumerable.Range(0, _bubbleCount).Select(i => new Bubble(
            Angle: Math.Tau * (i + Between(-0.4, 0.4)) / _bubbleCount,
            R: _ringR + Between(-0.10, 0.04),
            Height: Between(-0.07, 0.07),
            Size: Between(0.050, 0.095),
            Start: Between(0, 0.15))).ToArray();
    }
}
