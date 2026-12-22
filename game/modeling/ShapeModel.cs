using System.Collections.Generic;
using Godot;

namespace Uni3D.Modeling;

/// <summary>
/// A piece of a model that can move on its own. <paramref name="Shape"/> is described relative to
/// <paramref name="Pivot"/>, and the pivot relative to the parent part's pivot (both Z up).
/// </summary>
public sealed record Part(string Name, Shape Shape, Vector3 Pivot = default, string? Parent = null);

/// <summary>
/// Base node for a model written in code. Subclass it, override <see cref="Build"/>
/// (or <see cref="Parts"/> if some pieces must move), and attach the script to a Node3D.
/// The CSG nodes are generated as children at load time (also in the editor) and are never saved
/// into the .tscn, so the C# file stays the only source.
/// </summary>
[Tool]
public partial class ShapeModel : Node3D
{
    private const string GeneratedName = "_generated";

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
            yield return new Part("body", shape);
    }

    /// <summary>
    /// The node to move or rotate to animate a part; null if it isn't built.
    /// Its axes are Godot's: X right, Y up, -Z forward.
    /// </summary>
    protected Node3D? GetPart(string name) => _parts.GetValueOrDefault(name);

    public override void _Ready() => Rebuild();

    public void Rebuild()
    {
        var old = GetNodeOrNull(GeneratedName);
        if (old != null)
        {
            RemoveChild(old);
            old.QueueFree();
        }
        _parts.Clear();

        // No Owner is set: the generated nodes are not written into the scene file.
        var root = new Node3D { Name = GeneratedName, Scale = Vector3.One * UnitScale };
        var zUpToYUp = new Basis(Vector3.Right, -Mathf.Pi / 2);
        var context = new BuildContext(Segments, Scad.ToonMaterial(DefaultColor));

        foreach (var part in Parts())
        {
            var pivot = new Node3D { Name = part.Name, Position = zUpToYUp * part.Pivot };
            var csg = new CsgCombiner3D { Name = "csg", UseCollision = UseCollision, Basis = zUpToYUp };
            csg.AddChild(part.Shape.ToNode(context));
            pivot.AddChild(csg);

            (part.Parent == null ? root : _parts[part.Parent]).AddChild(pivot);
            _parts[part.Name] = pivot;
        }
        AddChild(root);
    }

    private void RebuildIfReady()
    {
        if (IsNodeReady())
            Rebuild();
    }
}
