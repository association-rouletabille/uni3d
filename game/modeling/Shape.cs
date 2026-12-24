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
    public Shape Metal(string htmlColor) => new Colored(this, new Color(htmlColor), Finish.Metal);

    /// <summary>Like <see cref="Color(string)"/>, but shiny like fresh car paint.</summary>
    public Shape Glossy(string htmlColor) => new Colored(this, new Color(htmlColor), Finish.Glossy);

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

    /// <summary>Roughly how many triangles go into it, so how long it takes to build. For progress bars.</summary>
    public abstract int CountTriangles(int segments);

    protected static Vector3 V(double x, double y, double z) => new((float)x, (float)y, (float)z);
}

/// <summary>Settings passed down while building nodes.</summary>
public sealed record BuildContext(int Segments, Material? Material);

// ---------------------------------------------------------------- primitives

public sealed record Box(Vector3 Size, bool Center) : Shape
{
    public override int CountTriangles(int segments) => 12;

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
    public override int CountTriangles(int segments)
    {
        int n = Fn > 0 ? Fn : segments;
        return n * n;
    }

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
    private static readonly Basis _yToZ = new(Vector3.Right, Mathf.Pi / 2);

    public override int CountTriangles(int segments) => 4 * (Fn > 0 ? Fn : segments);

    public override CsgShape3D ToNode(BuildContext ctx)
    {
        int n = Fn > 0 ? Fn : ctx.Segments;
        Transform3D origin = new(_yToZ, new Vector3(0, 0, Center ? 0 : (float)H / 2));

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
    private static readonly Basis _yToZ = new(Vector3.Right, Mathf.Pi / 2);

    public override int CountTriangles(int segments)
    {
        int n = Fn > 0 ? Fn : segments;
        return n * n;
    }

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
            Basis = _yToZ,
        };
    }
}

public sealed record ExtrudedPolygon(Vector2[] Points, double Height, bool Center) : Shape
{
    public override int CountTriangles(int segments) => 4 * Points.Length;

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

/// <summary>
/// Smooth skin stretched over successive rings (all with the same number of points), closed at both ends.
/// Stands in for OpenSCAD's chains of hull() between thin slices, but makes a single surface without ridges.
/// </summary>
public sealed record LoftShape(IReadOnlyList<Vector3[]> Rings) : Shape
{
    public override int CountTriangles(int segments) => 2 * Rings.Count * Rings[0].Length;

    public override CsgShape3D ToNode(BuildContext ctx)
    {
        int n = Rings[0].Length, lastRing = (Rings.Count - 1) * n;
        List<Vector3> points = Rings.SelectMany(ring => ring).ToList();
        int start = points.Count, end = start + 1;   // centers of the two end caps
        points.Add(Center(Rings[0]));
        points.Add(Center(Rings[^1]));

        List<int> triangles = [];
        for (int j = 0; j < n; j++)
        {
            int next = (j + 1) % n;
            for (int ring = 0; ring < lastRing; ring += n)
            {
                int a = ring + j, b = ring + next;
                triangles.AddRange([a, b, b + n, a, b + n, a + n]);
            }
            triangles.AddRange([start, next, j, end, lastRing + j, lastRing + next]);
        }

        // Godot's front faces are clockwise. The sign of the volume tells which way the rings were listed.
        float volume = 0;
        for (int i = 0; i < triangles.Count; i += 3)
        {
            volume += points[triangles[i]].Dot(points[triangles[i + 1]].Cross(points[triangles[i + 2]]));
        }

        if (volume > 0)
        {
            triangles.Reverse();
        }

        Vector3[] normals = new Vector3[points.Count];
        for (int i = 0; i < triangles.Count; i += 3)
        {
            (int a, int b, int c) = (triangles[i], triangles[i + 1], triangles[i + 2]);
            Vector3 normal = (points[c] - points[a]).Cross(points[b] - points[a]);
            normals[a] += normal;
            normals[b] += normal;
            normals[c] += normal;
        }

        Godot.Collections.Array arrays = new();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = normals.Select(normal => normal.Normalized()).ToArray();
        arrays[(int)Mesh.ArrayType.Index] = triangles.ToArray();
        ArrayMesh mesh = new();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return new CsgMesh3D { Name = "loft", Mesh = mesh, Material = ctx.Material };
    }

    private static Vector3 Center(Vector3[] ring) => ring.Aggregate((a, b) => a + b) / ring.Length;
}

// ---------------------------------------------------------------- modifiers

public sealed record TransformedShape(Shape Child, Transform3D Transform) : Shape
{
    public override int CountTriangles(int segments) => Child.CountTriangles(segments);

    public override CsgShape3D ToNode(BuildContext ctx)
    {
        CsgShape3D node = Child.ToNode(ctx);
        node.Transform = Transform * node.Transform;
        return node;
    }
}

public enum Finish { Toon, Glossy, Metal }

public sealed record Colored(Shape Child, Color Value, Finish Finish = Finish.Toon) : Shape
{
    public override int CountTriangles(int segments) => Child.CountTriangles(segments);

    public override CsgShape3D ToNode(BuildContext ctx) =>
        Child.ToNode(ctx with
        {
            Material = Finish switch
            {
                Finish.Metal => Scad.MetalMaterial(Value),
                Finish.Glossy => Scad.GlossyMaterial(Value),
                _ => Scad.ToonMaterial(Value),
            }
        });
}

// ---------------------------------------------------------------- booleans

public enum BooleanOp { Union, Difference, Intersection }

public sealed record BooleanShape(BooleanOp Op, IReadOnlyList<Shape> Children) : Shape
{
    public override int CountTriangles(int segments) => Children.Sum(child => child.CountTriangles(segments));

    public override CsgShape3D ToNode(BuildContext ctx)
    {
        // Godot applies each child's operation to the result of the children before it,
        // which matches OpenSCAD: first child, then union / minus / intersect the rest.
        CsgCombiner3D combiner = new() { Name = Op.ToString().ToLowerInvariant() };
        foreach ((Shape child, int i) in Children.Select((c, i) => (c, i)))
        {
            CsgShape3D node = child.ToNode(ctx);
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
