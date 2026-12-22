using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Uni3D.Modeling;

/// <summary>
/// An immutable CSG description (OpenSCAD style). Shapes are only descriptions:
/// <see cref="ToNode"/> turns them into Godot CSG nodes, and Godot computes the geometry.
/// Coordinates follow OpenSCAD: Z is up. <see cref="ShapeModel"/> converts to Godot's Y-up.
/// </summary>
public abstract record Shape
{
    // --- Transforms (chained: Cube().Rotate(..).Translate(..) == translate(..) rotate(..) cube()) ---

    public Shape Translate(double x, double y, double z) =>
        Transformed(new Transform3D(Basis.Identity, V(x, y, z)));

    public Shape Translate(Vector3 v) => Transformed(new Transform3D(Basis.Identity, v));

    /// <summary>OpenSCAD rotate([x, y, z]): degrees, applied about X, then Y, then Z.</summary>
    public Shape Rotate(double x, double y, double z) =>
        Transformed(new Transform3D(Scad.RotationBasis(x, y, z), Vector3.Zero));

    /// <summary>OpenSCAD rotate(a, v): degrees around an arbitrary axis.</summary>
    public Shape Rotate(double angle, Vector3 axis) =>
        Transformed(new Transform3D(new Basis(axis.Normalized(), Mathf.DegToRad((float)angle)), Vector3.Zero));

    public Shape Scale(double x, double y, double z) =>
        Transformed(new Transform3D(Basis.FromScale(V(x, y, z)), Vector3.Zero));

    public Shape Scale(double s) => Scale(s, s, s);

    /// <summary>OpenSCAD color(): applies to every part below that has no color of its own.</summary>
    public Shape Color(Color color) => new Colored(this, color);

    public Shape Color(string htmlColor) => Color(new Color(htmlColor));

    /// <summary>Like <see cref="Color(string)"/>, but shiny metal that reflects the sky.</summary>
    public Shape Metal(string htmlColor) => new Colored(this, new Color(htmlColor), Metallic: true);

    public Shape Transformed(Transform3D t) => this switch
    {
        // Collapse nested transforms into one node.
        TransformedShape inner => inner with { Transform = t * inner.Transform },
        _ => new TransformedShape(this, t),
    };

    // --- Boolean operators ---

    public static Shape operator +(Shape a, Shape b) => Scad.Union(a, b);
    public static Shape operator -(Shape a, Shape b) => Scad.Difference(a, b);
    public static Shape operator &(Shape a, Shape b) => Scad.Intersection(a, b);

    // --- Building Godot nodes ---

    public abstract CsgShape3D ToNode(BuildContext ctx);

    protected static Vector3 V(double x, double y, double z) => new((float)x, (float)y, (float)z);
}

/// <summary>Settings passed down while building nodes.</summary>
public sealed record BuildContext(int Segments, Material? Material);

// ---------------------------------------------------------------- primitives

public sealed record Box(Vector3 Size, bool Center) : Shape
{
    public override CsgShape3D ToNode(BuildContext ctx) => new CsgBox3D
    {
        Name = "cube",
        Size = Size,
        Material = ctx.Material,
        // OpenSCAD cubes start at the origin unless centered; Godot boxes are always centered.
        Position = Center ? Vector3.Zero : Size / 2,
    };
}

public sealed record SphereShape(double R, int Fn) : Shape
{
    public override CsgShape3D ToNode(BuildContext ctx)
    {
        int n = Fn > 0 ? Fn : ctx.Segments;
        return new CsgSphere3D
        {
            Name = "sphere",
            Radius = (float)R,
            RadialSegments = n,
            Rings = Mathf.Max(n / 2, 8),
            SmoothFaces = true,
            Material = ctx.Material,
        };
    }
}

public sealed record CylinderShape(double H, double R1, double R2, bool Center, int Fn) : Shape
{
    // Godot cylinders are centered on the Y axis; OpenSCAD cylinders stand on Z = 0 along Z.
    private static readonly Basis YToZ = new(Vector3.Right, Mathf.Pi / 2);

    public override CsgShape3D ToNode(BuildContext ctx)
    {
        int n = Fn > 0 ? Fn : ctx.Segments;
        var origin = new Transform3D(YToZ, new Vector3(0, 0, Center ? 0 : (float)H / 2));

        if (Mathf.IsEqualApprox((float)R1, (float)R2) || R2 == 0)
        {
            // Plain cylinder, or a cone (Godot cones point up, i.e. towards +Z here).
            return new CsgCylinder3D
            {
                Name = "cylinder",
                Height = (float)H,
                Radius = (float)R1,
                Cone = R2 == 0,
                Sides = n,
                SmoothFaces = true,
                Material = ctx.Material,
                Transform = origin,
            };
        }

        // Frustum (r1 != r2, both > 0): Godot's CSG cylinder can't do it, use a mesh.
        return new CsgMesh3D
        {
            Name = "cylinder",
            Mesh = new CylinderMesh
            {
                Height = (float)H,
                BottomRadius = (float)R1,
                TopRadius = (float)R2,
                RadialSegments = n,
                Rings = 0,
            },
            Material = ctx.Material,
            Transform = origin,
        };
    }
}

/// <summary>Not an OpenSCAD primitive (there it's rotate_extrude of a circle), but common enough.</summary>
public sealed record TorusShape(double R, double Tube, int Fn) : Shape
{
    // Godot tori lie in the XZ plane around Y; OpenSCAD-style, ours lies in XY around Z.
    private static readonly Basis YToZ = new(Vector3.Right, Mathf.Pi / 2);

    public override CsgShape3D ToNode(BuildContext ctx)
    {
        int n = Fn > 0 ? Fn : ctx.Segments;
        return new CsgTorus3D
        {
            Name = "torus",
            InnerRadius = (float)(R - Tube),
            OuterRadius = (float)(R + Tube),
            Sides = n,
            RingSides = Mathf.Max(n / 2, 16),
            SmoothFaces = true,
            Material = ctx.Material,
            Basis = YToZ,
        };
    }
}

public sealed record ExtrudedPolygon(Vector2[] Points, double Height, bool Center) : Shape
{
    public override CsgShape3D ToNode(BuildContext ctx) => new CsgPolygon3D
    {
        Name = "linear_extrude",
        Polygon = Points,
        Depth = (float)Height,
        Material = ctx.Material,
        // Godot extrudes towards -Z, OpenSCAD towards +Z.
        Position = new Vector3(0, 0, Center ? (float)Height / 2 : (float)Height),
    };
}

// ---------------------------------------------------------------- modifiers

public sealed record TransformedShape(Shape Child, Transform3D Transform) : Shape
{
    public override CsgShape3D ToNode(BuildContext ctx)
    {
        var node = Child.ToNode(ctx);
        node.Transform = Transform * node.Transform;
        return node;
    }
}

public sealed record Colored(Shape Child, Color Value, bool Metallic = false) : Shape
{
    public override CsgShape3D ToNode(BuildContext ctx) =>
        Child.ToNode(ctx with { Material = Metallic ? Scad.MetalMaterial(Value) : Scad.ToonMaterial(Value) });
}

// ---------------------------------------------------------------- booleans

public enum BooleanOp { Union, Difference, Intersection }

public sealed record BooleanShape(BooleanOp Op, IReadOnlyList<Shape> Children) : Shape
{
    public override CsgShape3D ToNode(BuildContext ctx)
    {
        // Godot applies each child's operation to the result of the children before it,
        // which matches OpenSCAD: first child, then union / minus / intersect the rest.
        var combiner = new CsgCombiner3D { Name = Op.ToString().ToLowerInvariant() };
        foreach (var (child, i) in Children.Select((c, i) => (c, i)))
        {
            var node = child.ToNode(ctx);
            node.Operation = i == 0 ? CsgShape3D.OperationEnum.Union : Op switch
            {
                BooleanOp.Union => CsgShape3D.OperationEnum.Union,
                BooleanOp.Difference => CsgShape3D.OperationEnum.Subtraction,
                _ => CsgShape3D.OperationEnum.Intersection,
            };
            combiner.AddChild(node);
        }
        return combiner;
    }
}
