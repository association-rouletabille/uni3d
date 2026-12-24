using System;
using System.Collections.Generic;
using Godot;

namespace Uni3D.Modeling;

/// <summary>
/// A piece of a model that can move on its own. <paramref name="Shape"/> is described relative to
/// <paramref name="Pivot"/>, and the pivot relative to the parent part's pivot (both Z up).
/// </summary>
public sealed record Part(string Name, Shape Shape, Vector3 Pivot = default, string? Parent = null);

/// <summary>
/// Building one part. <paramref name="Weight"/> says how long it takes, compared to the others.
/// Godot computes the geometry at the end of the frame, so run <paramref name="Finish"/> in the next one.
/// </summary>
public sealed record BuildStep(int Weight, Action Start, Action Finish);

/// <summary>
/// Base node for a model written in code. Subclass it, override <see cref="Build"/>
/// (or <see cref="Parts"/> if some pieces must move), and attach the script to a Node3D.
/// The CSG nodes are generated as children at load time (also in the editor) and are never saved
/// into the .tscn, so the C# file stays the only source.
/// </summary>
[Tool]
public partial class ShapeModel : Node3D
{
    private const string _generatedName = "_generated";

    private static List<BuildStep>? _postponed;   // null = build right away

    private int _segments = 64;
    private float _unitScale = 1f;
    private bool _useCollision;
    private readonly Dictionary<string, Node3D> _parts = new();

    /// <summary>Default $fn: number of sides for round primitives.</summary>
    [Export(PropertyHint.Range, "3,128")]
    public int Segments { get => _segments; set { _segments = value; RebuildIfReady(); } }

    /// <summary>Model units → meters. 1 = model written in meters, 0.001 = in millimeters.</summary>
    [Export]
    public float UnitScale { get => _unitScale; set { _unitScale = value; RebuildIfReady(); } }

    [Export]
    public bool UseCollision { get => _useCollision; set { _useCollision = value; RebuildIfReady(); } }

    [Export]
    public Color DefaultColor { get; set; } = new(0.9f, 0.9f, 0.9f);

    /// <summary>Editor button: rebuild after recompiling the C# project.</summary>
    [ExportToolButton("Rebuild")]
    public Callable RebuildButton => Callable.From(Rebuild);

    /// <summary>Describe a model that is a single rigid piece. Z is up, as in OpenSCAD.</summary>
    protected virtual Shape? Build() => null;

    /// <summary>
    /// Describe a model made of moving parts. List parents before their children.
    /// Each part gets its own CSG root, so moving it never recomputes any geometry.
    /// </summary>
    protected virtual IEnumerable<Part> Parts()
    {
        if (Build() is { } shape)
        {
            yield return new Part("body", shape);
        }
    }

    /// <summary>
    /// The node to move or rotate to animate a part; null if it isn't built.
    /// Its axes are Godot's: X right, Y up, -Z forward.
    /// </summary>
    protected Node3D? GetPart(string name) => _parts.GetValueOrDefault(name);

    /// <summary>
    /// Run <paramref name="load"/>, but take the parts of the models that it adds to the scene from the
    /// <see cref="MeshCache"/>. The missing ones can be moved, but stay empty: run the returned steps to build
    /// them and save them there.
    /// </summary>
    public static IReadOnlyList<BuildStep> Postpone(Action load)
    {
        List<BuildStep> steps = [];
        _postponed = steps;
        try
        {
            load();
        }
        finally
        {
            _postponed = null;
        }
        return steps;
    }

    public override void _Ready() => Rebuild();

    public void Rebuild()
    {
        Node old = GetNodeOrNull(_generatedName);
        if (old != null)
        {
            RemoveChild(old);
            old.QueueFree();
        }
        _parts.Clear();

        // No Owner is set: the generated nodes are not written into the scene file.
        Node3D root = new() { Name = _generatedName, Scale = Vector3.One * UnitScale };
        Basis zUpToYUp = new(Vector3.Right, -Mathf.Pi / 2);
        BuildContext context = new(Segments, Scad.ToonMaterial(DefaultColor));

        foreach (Part part in Parts())
        {
            Node3D pivot = new() { Name = part.Name, Position = zUpToYUp * part.Pivot };
            if (_postponed == null)
            {
                CsgCombiner3D csg = new() { Name = "csg", UseCollision = UseCollision, Basis = zUpToYUp };
                csg.AddChild(part.Shape.ToNode(context));
                pivot.AddChild(csg);
            }
            else
            {
                MeshInstance3D skin = new() { Name = "mesh", Basis = zUpToYUp };
                pivot.AddChild(skin);
                // Values set in a scene don't change the stamp of the cache, so those that matter are in the name.
                string name = $"{GetType().Name}_{part.Name}_{Segments}_{DefaultColor.ToHtml()}";
                if (MeshCache.Load(name) is { } mesh)
                {
                    SetMesh(skin, mesh);
                }
                else
                {
                    _postponed.Add(NewStep(part.Shape, context, skin, name));
                }
            }

            (part.Parent == null ? root : _parts[part.Parent]).AddChild(pivot);
            _parts[part.Name] = pivot;
        }
        AddChild(root);
    }

    private BuildStep NewStep(Shape shape, BuildContext context, MeshInstance3D skin, string name)
    {
        CsgCombiner3D csg = new() { Name = "csg" };
        return new BuildStep(shape.CountTriangles(context.Segments),
            Start: () =>
            {
                csg.AddChild(shape.ToNode(context));
                skin.AddChild(csg);
            },
            Finish: () =>
            {
                Mesh mesh = csg.BakeStaticMesh();
                csg.QueueFree();
                SetMesh(skin, mesh);
                MeshCache.Save(name, mesh);
            });
    }

    private void SetMesh(MeshInstance3D skin, Mesh mesh)
    {
        skin.Mesh = mesh;
        if (UseCollision)
        {
            skin.CreateTrimeshCollision();
        }
    }

    private void RebuildIfReady()
    {
        if (IsNodeReady())
        {
            Rebuild();
        }
    }
}
