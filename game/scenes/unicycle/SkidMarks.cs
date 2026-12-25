using System;
using System.Collections.Generic;
using Godot;

namespace Uni3D;

/// <summary>
/// The black marks that a locked wheel leaves on the ground. Each one stays for a few seconds, then slowly fades away.
/// See shaders/skid_mark.gdshader for what they look like.
/// </summary>
public partial class SkidMarks : Node3D
{
    private const double _width = 2 * Unicycle.TireR;   // meters
    private const double _height = 0.003;     // above the ground, so that it doesn't flicker
    private const double _stay = 3;           // seconds after the end of the skid
    private const double _fadeTime = 4;       // seconds

    private readonly List<Mark> _marks = [];  // the oldest first
    private readonly PlaneMesh _strip = new() { Size = Vector2.One };
    private Shader? _shader;                  // null until the first mark

    private sealed class Mark(MeshInstance3D strip, ShaderMaterial material, Vector3 start, double heading)
    {
        public MeshInstance3D Strip => strip;

        public ShaderMaterial Material => material;

        public Vector3 Start => start;

        public Basis Facing { get; } = new(Vector3.Up, (float)heading);

        /// <summary>Seconds since it stopped growing.</summary>
        public double Age { get; set; }
    }

    /// <summary>Begin a new mark. It can't be seen until it grows.</summary>
    /// <param name="start">On the ground, in the axes of this node.</param>
    /// <param name="heading">Where it will go: radians around Y, 0 = towards -Z.</param>
    public void Begin(Vector3 start, double heading)
    {
        _shader ??= GD.Load<Shader>("res://shaders/skid_mark.gdshader");
        ShaderMaterial material = new() { Shader = _shader };
        MeshInstance3D strip = new()
        {
            Mesh = _strip,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = false,
        };
        AddChild(strip);
        _marks.Add(new Mark(strip, material, start, heading));
    }

    /// <summary>Make the last mark this long, in meters.</summary>
    public void Grow(double length)
    {
        Mark mark = _marks[^1];
        mark.Age = 0;
        mark.Strip.Visible = length > 0;
        if (length > 0)
        {
            // The strip's UV.y grows towards +Z, so it is laid backward for the mark to start at 0.
            Basis basis = mark.Facing * Basis.FromScale(new Vector3(-(float)_width, 1, -(float)length));
            Vector3 middle = mark.Start + mark.Facing * Vector3.Forward * (float)(length / 2);
            mark.Strip.Transform = new Transform3D(basis, middle + Vector3.Up * (float)_height);
            mark.Material.SetShaderParameter("strip_length", length);
        }
    }

    /// <summary>Let the marks get older, and remove those that are gone. Call it once per frame.</summary>
    public void Fade(double seconds)
    {
        foreach (Mark mark in _marks)
        {
            mark.Age += seconds;
            mark.Material.SetShaderParameter("fade", Math.Clamp((mark.Age - _stay) / _fadeTime, 0, 1));
        }

        // In order: they all last as long.
        while (_marks.Count > 0 && _marks[0].Age >= _stay + _fadeTime)
        {
            _marks[0].Strip.QueueFree();
            _marks.RemoveAt(0);
        }
    }
}
