using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Uni3D.Modeling;

/// <summary>
/// OpenSCAD-named building functions. Use with <c>using static Uni3D.Modeling.Scad;</c>
/// so models read like .scad files: <c>Difference(Cube(10, center: true), Sphere(6))</c>.
/// Parameters are doubles so models don't need <c>0.4f</c> suffixes.
/// </summary>
public static class Scad
{
    // --- 3D primitives ---

    /// <summary>cube(size, center)</summary>
    public static Shape Cube(double size, bool center = false) => Cube(size, size, size, center);

    /// <summary>cube([x, y, z], center)</summary>
    public static Shape Cube(double x, double y, double z, bool center = false) =>
        new Box(new Vector3((float)x, (float)y, (float)z), center);

    /// <summary>sphere(r, $fn)</summary>
    public static Shape Sphere(double r, int fn = 0) => new SphereShape(r, fn);

    /// <summary>cylinder(h, r | r1 + r2, center, $fn)</summary>
    public static Shape Cylinder(double h, double r = 1, double? r1 = null, double? r2 = null,
                                 bool center = false, int fn = 0) =>
        new CylinderShape(h, r1 ?? r, r2 ?? r, center, fn);

    /// <summary>Torus around the Z axis: R = center of the tube to the axis, r = tube radius.</summary>
    public static Shape Torus(double R, double r, int fn = 0) => new TorusShape(R, r, fn);

    /// <summary>linear_extrude(height, center) polygon(points): a flat outline in XY, thickened along Z.</summary>
    public static Shape LinearExtrude(double height, (double X, double Y)[] points, bool center = false) =>
        new ExtrudedPolygon(points.Select(p => new Vector2((float)p.X, (float)p.Y)).ToArray(), height, center);

    /// <summary>Smooth skin over successive rings, like hull() between each pair of slices. See <see cref="Ellipse"/>.</summary>
    public static Shape Loft(IEnumerable<Vector3[]> rings) => new LoftShape(rings.ToList());

    /// <summary>A ring for <see cref="Loft"/>: a and b are the ellipse's half axes, as vectors.</summary>
    public static Vector3[] Ellipse(Vector3 center, Vector3 a, Vector3 b, int fn = 64) =>
        Enumerable.Range(0, fn).Select(i => Mathf.Tau * i / fn)
            .Select(angle => center + a * Mathf.Cos(angle) + b * Mathf.Sin(angle)).ToArray();

    // --- Booleans ---

    public static Shape Union(params Shape[] shapes) => Flatten(BooleanOp.Union, shapes);
    public static Shape Union(IEnumerable<Shape> shapes) => Union(shapes.ToArray());

    /// <summary>difference(): the first shape minus all the others.</summary>
    public static Shape Difference(params Shape[] shapes) => new BooleanShape(BooleanOp.Difference, shapes);

    public static Shape Intersection(params Shape[] shapes) => new BooleanShape(BooleanOp.Intersection, shapes);

    /// <summary>OpenSCAD for loop helper: <c>For(0, 7, i => ...)</c>, both ends included, unioned.</summary>
    public static Shape For(int from, int to, System.Func<int, Shape> body) =>
        Union(Enumerable.Range(from, to - from + 1).Select(body));

    // --- Helpers ---

    /// <summary>OpenSCAD rotate([x, y, z]) in degrees: about X first, then Y, then Z.</summary>
    public static Basis RotationBasis(double x, double y, double z) =>
        new Basis(Vector3.Back, Mathf.DegToRad((float)z)) *     // Z axis (0, 0, 1)
        new Basis(Vector3.Up, Mathf.DegToRad((float)y)) *       // Y axis
        new Basis(Vector3.Right, Mathf.DegToRad((float)x));     // X axis

    /// <summary>Flat-colored toon material (all textures stay procedural).</summary>
    public static Material ToonMaterial(Color color) => new StandardMaterial3D
    {
        AlbedoColor = color,
        DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon,
        SpecularMode = BaseMaterial3D.SpecularModeEnum.Toon,
        RimEnabled = true,
        Rim = 0.3f,
    };

    /// <summary>Glossy paint: toon shading under a clear varnish that shows crisp highlights and reflects the sky.</summary>
    public static Material GlossyMaterial(Color color) => new StandardMaterial3D
    {
        AlbedoColor = color,
        DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Toon,
        SpecularMode = BaseMaterial3D.SpecularModeEnum.Toon,
        Roughness = 0.45f,   // lower values darken the shaded side a lot
        MetallicSpecular = 0.8f,
        RimEnabled = true,
        Rim = 0.3f,
        ClearcoatEnabled = true,
        Clearcoat = 1f,
        ClearcoatRoughness = 0.2f,
    };

    /// <summary>Metal: the color mixed with a reflection of the sky.</summary>
    public static Material MetalMaterial(Color color) => new StandardMaterial3D
    {
        AlbedoColor = color,
        Metallic = 0.5f,   // higher values turn nearly black when reflecting the dark lower half of the sky
        Roughness = 0.3f,
        SpecularMode = BaseMaterial3D.SpecularModeEnum.Toon,
    };

    // a + b + c builds one union with three children instead of nested unions.
    private static Shape Flatten(BooleanOp op, Shape[] shapes) => new BooleanShape(op,
        shapes.SelectMany(s => s is BooleanShape b && b.Op == op ? b.Children : new[] { s }).ToList());
}
