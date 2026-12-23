using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Uni3D.Modeling;
using static Uni3D.Modeling.Scad;

namespace Uni3D;

/// <summary>
/// The unicycle, OpenSCAD style. Its proportions come from a QU-AX QX #rgb Disc Muni 27.5" with
/// 125 mm cranks, made toon-ish: no spokes, cranks or seat post, so the rim, the pedals and
/// the saddle float in place. The teardrop fork and the saddle come from docs/monocycle_toon_goutte_v3.scad.
/// Meters, Z up, rolls along +Y, axle along X (+X = rider's right).
///
/// [toon]  = chosen for looks
/// [spec]  = published by QU-AX or a dealer (sources in notes.md)
/// [photo] = measured on the official product photos, a few mm of error
/// [est]   = plausible value, no source found
/// </summary>
[Tool]
public partial class Unicycle : ShapeModel
{
    private const string _paint = "#f5502f";       // frame
    private const string _black = "#1d1d1d";
    private const string _steel = "#b0b0b0";
    private const string _accent = "#f0b41e";      // saddle bumpers and pedals
    private const string _green = "#2aab45";       // seat clamp and hub

    // Wheel: a donut on a rim
    public const double WheelR = 0.370;          // [est] outer radius, as with the real 27.5 x 3.0" tire
    public const double TireR = 0.065;    // [toon] radius of the donut's tube, treads included: 130 mm wide (the real tire: 76 mm)
    private const double _tireCenter = WheelR - TireR;   // from the axle to the middle of the tube
    private const double _treadH = 0.004;          // [toon] how far the tread blocks stick out
    private const int _treadRows = 44;             // [toon] rows around the tire, must be even: 3 blocks, 2 blocks, 3 blocks...
    private const double _rimW = 0.060;            // [toon]
    private const double _rimR = 0.262;            // [toon] its edges sink a few mm into the tire
    private const double _rimDepth = 0.032;        // [toon]

    // Hub and disc
    private const double _hubR = 0.033;            // [toon] one plain bar instead of the hub, bearings and axle
    private const double _buttonBulge = 0.018;     // [toon] the hub ends in a domed button on each side
    private const double _discR = 0.095;           // [toon] solid, centered on the hub (the real rotor: 80 mm, on the left)
    private const double _discT = 0.018;           // [toon]

    // Frame, heights measured from the axle
    private const double _tubeR = 0.033;           // [toon] seat tube, arch and upper legs (the real ones: 17.5 and 15 mm)
    private const double _dropR = 0.060;           // [toon] teardrop at the end of each leg
    private const double _dropFlat = 0.68;         // [toon] its thickness along the axle: 1 = round
    private const double _dropH = 0.192;           // [toon] where the teardrop has become a plain tube
    private const double _dropX = 0.082;           // [toon] from the middle to each teardrop
    private const double _legX = 0.1115;           // [toon] same, to each upper leg: tire + 13 mm clearance + leg radius
    private const double _archH = 0.329;           // [toon] where the legs start to arch
    private const double _flareX = 0.060;          // [toon] how far the seat tube spreads over the arch, from the middle
    private const double _flareTop = 0.512;        // [toon] where it has become a plain tube
    private const double _seatTubeTop = 0.566;     // [photo]
    private const double _clampH = 0.040;          // [toon] height of the ring that closes the seat tube
    private const double _clampTop = _seatTubeTop + _clampH / 2;   // the saddle floats above this point, and tilts around it

    // Pedals: they circle the axle as if the cranks were still there
    private const double _pedalOrbit = 0.125;      // [spec] 125 mm cranks
    private const double _pedalX = 0.154;          // [toon] inner side of the pedal, clears the legs and the hub's buttons
    private const double _pedalW = 0.145;          // [toon] along the axle
    private const double _pedalAngle = 51;         // degrees forward of straight down

    private const double _maxBob = 0.040;          // the saddle never gets closer to the clamp than 28 mm

    /// <summary>Spring that makes the saddle trail when the frame tips, in Hz. Lower is softer: it trails more.</summary>
    [Export(PropertyHint.Range, "0.5,10,0.1")]
    public float SaddleFrequency { get; set; } = 1.8f;

    /// <summary>
    /// Spring that makes the saddle bounce when the unicycle hops or squishes, in Hz. It has to be much
    /// stiffer: hops are far more violent.
    /// </summary>
    [Export(PropertyHint.Range, "2,20,0.5")]
    public float SaddleBounceFrequency { get; set; } = 9f;

    /// <summary>How fast the saddle stops wobbling: 0 = never, 1 = without swinging back.</summary>
    [Export(PropertyHint.Range, "0,1,0.05")]
    public float SaddleDamping { get; set; } = 0.35f;

    /// <summary>How far the frame tips over the axle (radians, forward > 0).</summary>
    public double Pitch { get; set; }

    /// <summary>
    /// Height of the wheel and frame: 1 = normal, less = squished, more = stretched. They get wider or
    /// narrower to keep their volume. The saddle and pedals follow them without changing shape.
    /// </summary>
    public double Stretch { get; set; } = 1;

    /// <summary>Where the left crank points: radians forward of straight down. Rolling forward makes it decrease.</summary>
    public double CrankAngle => _pedalAngle * Math.PI / 180 - _wheelAngle;

    private double _wheelAngle;           // radians rolled forward
    private readonly Spring _saddlePitch = new(), _saddleSway = new(), _saddleBounce = new();
    private bool _posed;

    // Every part is described relative to its pivot: the axle, the pedal's own center line or the top of the clamp.
    // None is attached to another: Pose() places them all.
    protected override IEnumerable<Part> Parts() =>
    [
        new("frame", Union(Fork(), SeatClamp()), Pivot: At(0, 0, WheelR)),
        new("wheel", Union(Wheel(), Hub(), Disc()), Pivot: At(0, 0, WheelR)),
        new("saddle", Saddle().Translate(0, 0, -_clampTop), Pivot: At(0, 0, WheelR + _clampTop)),
        new("pedal_left", Pedal(-1), Pivot: At(0, 0, WheelR) + PedalPivot(-1)),
        new("pedal_right", Pedal(+1), Pivot: At(0, 0, WheelR) + PedalPivot(+1)),
    ];

    /// <summary>Turn the wheel as if it rolled this far (meters, forward > 0) without slipping.</summary>
    public void Roll(double distance) => _wheelAngle = Math.IEEERemainder(_wheelAngle + distance / WheelR, Math.Tau);

    /// <summary>Place every part. Call it once per frame, after moving the unicycle, with the seconds elapsed.</summary>
    public void Pose(double delta)
    {
        // From here on, axes are Godot's: Y up, -Z forward. So tipping or rolling forward is a negative rotation around X.
        float width = (float)(1 / Math.Sqrt(Stretch));
        Basis squash = Basis.FromScale(new Vector3(width, (float)Stretch, width));   // from the ground, where the origin is
        Basis frame = new(Vector3.Right, -(float)Pitch);
        Basis wheel = new(Vector3.Right, -(float)_wheelAngle);
        Vector3 axle = new(0, (float)WheelR, 0);

        Place("frame", squash * frame, squash * axle);
        Place("wheel", squash * wheel, squash * axle);

        // The pedals circle the axle with the wheel (no chain, no freewheel) but stay level.
        Place("pedal_left", Basis.Identity, squash * (axle + wheel * YUp(PedalPivot(-1))));
        Place("pedal_right", Basis.Identity, squash * (axle + wheel * YUp(PedalPivot(+1))));

        // The saddle trails behind the frame. Springs pull it to the frame's angle, and to its place above
        // the clamp: a soft one for the height it loses when the frame tips, a stiff one for hops and squash.
        Vector3 tipped = frame * new Vector3(0, (float)_clampTop, 0);
        Vector3 clamp = squash * (axle + tipped);
        double sway = tipped.Y, bounce = Position.Y + clamp.Y - tipped.Y;
        if (_posed)
        {
            _saddlePitch.Follow(Pitch, SaddleFrequency, SaddleDamping, delta);
            _saddleSway.Follow(sway, SaddleFrequency, SaddleDamping, delta);
            _saddleBounce.Follow(bounce, SaddleBounceFrequency, SaddleDamping, delta);
        }
        else
        {
            _saddlePitch.Rest(Pitch);
            _saddleSway.Rest(sway);
            _saddleBounce.Rest(bounce);
            _posed = true;
        }
        // Slows down as it gets close to the limit, instead of hitting it.
        double bob = _maxBob * Math.Tanh((_saddleSway.Value - sway + _saddleBounce.Value - bounce) / _maxBob);
        Place("saddle", new Basis(Vector3.Right, -(float)_saddlePitch.Value), clamp + Vector3.Up * (float)bob);
    }

    private void Place(string part, Basis basis, Vector3 position)
    {
        if (GetPart(part) is { } node)
        {
            node.Transform = new Transform3D(basis, position);
        }
    }

    // ------------------------------------------------------------------ helpers

    private static Vector3 At(double x, double y, double z) => new((float)x, (float)y, (float)z);

    /// <summary>The same point in Godot's axes.</summary>
    private static Vector3 YUp(Vector3 p) => new(p.X, p.Z, -p.Y);

    private static double Lerp(double a, double b, double t) => a + (b - a) * t;

    /// <summary>Cylinder around the axle line, centered at x along it.</summary>
    private static Shape OnAxle(double x, double width, double r) =>
        Cylinder(h: width, r: r, center: true).Rotate(0, 90, 0).Translate(x, 0, 0);

    /// <summary>Smooth step from 0 (at a) to 1 (at b).</summary>
    private static double Smooth(double a, double b, double v)
    {
        double t = Math.Clamp((v - a) / (b - a), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>Evenly spaced values from a to b, both included.</summary>
    private static IEnumerable<double> Steps(double a, double b, int count) =>
        Enumerable.Range(0, count + 1).Select(i => Lerp(a, b, (double)i / count));

    // ------------------------------------------------------------------ wheel

    private static Shape Wheel()
    {
        return Union(
            Torus(_tireCenter, TireR - _treadH).Rotate(0, 90, 0).Color("#222222"),
            Treads(),
            (OnAxle(0, _rimW, _rimR) - OnAxle(0, 2 * _rimW, _rimR - _rimDepth)).Metal(_steel));
    }

    /// <summary>[toon] Square blocks over the rounded top of the tire: rows of 3 alternate with rows of 2, placed between them.</summary>
    private static Shape Treads()
    {
        const double size = 0.029;
        const double spread = 44;        // degrees between two blocks of a row, around the tube
        const double sunk = 0.004;       // hidden part, so the blocks' edges touch the tire
        return For(0, _treadRows - 1, row =>
        {
            int count = row % 2 == 0 ? 3 : 2;
            return For(0, count - 1, i =>
                Cube(size, size, _treadH + sunk, center: true)
                    .Translate(0, 0, TireR - (_treadH + sunk) / 2)
                    .Rotate(0, (i - (count - 1) / 2.0) * spread, 0)
                    .Translate(0, 0, _tireCenter)
                    .Rotate(row * 360.0 / _treadRows, 0, 0));
        }).Color("#2e2e2e");
    }

    /// <summary>[toon] A bar from leg to leg, with a domed button on the outside of each teardrop.</summary>
    private static Shape Hub()
    {
        const double buttonX = _dropX + _dropR * _dropFlat - 0.0055;   // sunk a bit into the teardrop
        return Union(
            OnAxle(0, 2 * _dropX, _hubR),
            Sphere(1).Scale(_buttonBulge, _hubR, _hubR).Translate(-buttonX, 0, 0),
            Sphere(1).Scale(_buttonBulge, _hubR, _hubR).Translate(buttonX, 0, 0)).Color(_green);
    }

    private static Shape Disc() => OnAxle(0, _discT, _discR).Metal("#c8c8c8");
    // ------------------------------------------------------------------ frame

    private static Shape Fork() => Union(LegsAndArch(), SeatTube()).Glossy(_paint);

    /// <summary>One skin from the bottom of a teardrop, up the leg, over the tire and down to the other teardrop.</summary>
    private static Shape LegsAndArch()
    {
        static Vector3[] LegRing(int side, double x, double z, double halfWidth, double halfDepth) =>
            Ellipse(At(side * x, 0, z), At(side * halfWidth, 0, 0), At(0, halfDepth, 0));

        static IEnumerable<Vector3[]> Leg(int side)
        {
            // Rounded bottom of the teardrop
            foreach (double a in Steps(0, Math.PI / 2, 16).Skip(1))
            {
                yield return LegRing(side, _dropX, -_dropR * Math.Cos(a), _dropR * _dropFlat * Math.Sin(a), _dropR * Math.Sin(a));
            }
            // Its top melts into the tube, while the leg moves away from the wheel
            foreach (double z in Steps(0, _archH, 56).Skip(1))
            {
                double r = Lerp(_tubeR, _dropR, Math.Pow(1 - Smooth(0, _dropH, z), 1.15));
                double flat = Lerp(_dropFlat, 1, Smooth(0.009, _dropH - 0.018, z));
                yield return LegRing(side, Lerp(_dropX, _legX, Smooth(0.018, 0.256, z)), z, r * flat, r);
            }
        }

        IEnumerable<Vector3[]> arch = Steps(0, Math.PI, 48).Skip(1).SkipLast(1).Select(a =>
        {
            Vector3 outward = At(Math.Cos(a), 0, Math.Sin(a));
            return Ellipse(At(0, 0, _archH) + outward * (float)_legX, outward * (float)_tubeR, At(0, _tubeR, 0));
        });
        return Loft([.. Leg(+1), .. arch, .. Leg(-1).Reverse()]);
    }

    /// <summary>Seat tube that spreads at the bottom, so that it flows out of the arch without an edge.</summary>
    private static Shape SeatTube()
    {
        // Point of the arch's surface: along = angle from its top, around = angle around its tube, 0 on the outside
        static Vector3 OnArch(double along, double around, double r)
        {
            Vector3 outward = At(Math.Sin(along), 0, Math.Cos(along));
            return At(0, 0, _archH) + outward * (float)(_legX + r * Math.Cos(around)) + At(0, r * Math.Sin(around), 0);
        }

        // The tube's foot: an oval drawn on the arch, which reaches the arch's middle at the front and back
        static Vector3 Foot(double angle, double size, double r) => OnArch(
            size * _flareX / (_legX + _tubeR) * Math.Cos(angle), size * Math.PI / 2 * Math.Sin(angle), r);

        // t = 0 on the foot, 1 where the plain tube starts. Each side of the skin is a Bezier curve
        // that leaves along the arch's surface and arrives along the tube.
        static Vector3 Skin(double angle, double t)
        {
            const double r = _tubeR - 0.0003;   // barely under the arch's surface
            Vector3 from = Foot(angle, 1, r);
            Vector3 to = At(_tubeR * Math.Cos(angle), _tubeR * Math.Sin(angle), _flareTop);
            float handle = 0.45f * from.DistanceTo(to);
            Vector3 leave = from + (Foot(angle, 0.99, r) - from).Normalized() * handle;
            Vector3 arrive = to + Vector3.Forward * handle;   // (0, 0, -1): down
            return from.BezierInterpolate(leave, arrive, to, (float)t);
        }

        static Vector3[] Ring(Func<double, Vector3> point) =>
            Enumerable.Range(0, 64).Select(i => point(Math.Tau * i / 64)).ToArray();

        return Loft(
        [
            Ring(a => Foot(a, 0.9, _tubeR - 0.015)),   // these two are hidden inside the arch
			Ring(a => Foot(a, 1.1, _tubeR - 0.003)),
            .. Steps(0, 1, 20).Select(t => Ring(a => Skin(a, t))),
            Ring(a => At(_tubeR * Math.Cos(a), _tubeR * Math.Sin(a), _seatTubeTop)),
        ]);
    }

    /// <summary>[toon] A ring with rounded edges that closes the seat tube.</summary>
    private static Shape SeatClamp()
    {
        const double r = 0.046, round = 0.012;
        static Vector3[] Ring(double z, double r) => Ellipse(At(0, 0, _seatTubeTop + z), At(r, 0, 0), At(0, r, 0));
        List<(double Z, double R)> upper = Steps(0, Math.PI / 2, 8)
            .Select(a => (Z: _clampH / 2 - round * (1 - Math.Sin(a)), R: r - round * (1 - Math.Cos(a)))).ToList();
        return Loft(
        [
            .. upper.AsEnumerable().Reverse().Select(p => Ring(-p.Z, p.R)),
            .. upper.Select(p => Ring(p.Z, p.R)),
        ]).Color(_green);
    }

    // ------------------------------------------------------------------ saddle

    private const double _saddleRear = -0.119, _saddleFront = 0.146;   // [toon] where the rounded ends start, 406 mm overall
    private const double _saddleH = 0.713;                            // [toon] lowest point of its middle line, 68 mm of air below the pad
    private const double _saddleRearW = 0.121, _saddleFrontW = 0.084;  // [toon] half widths
    private const double _saddleRearT = 0.058, _saddleFrontT = 0.042;  // [toon] half thicknesses
    private const double _saddleRearEnd = 0.087, _saddleFrontEnd = 0.055;   // [toon] length of the rounded ends

    /// <summary>The saddle floats above the clamp. It has a smooth pad, wider at the back, and a bumper at each end.</summary>
    private static Shape Saddle() => Union(SaddlePad(), RearBumper(), FrontBumper());

    private static Shape SaddlePad()
    {
        // Slice across the saddle: t = 0 at the back, 1 at the front, y further along the slope
        static Vector3[] Slice(double t, double y, double size)
        {
            double halfWidth = Lerp(_saddleRearW, _saddleFrontW, Smooth(0, 1, t)) * size;
            double halfHeight = Lerp(_saddleRearT, _saddleFrontT, Smooth(0, 1, t)) * size;
            return Ellipse(Vector3.Zero, At(halfWidth, 0, 0), At(0, 0, halfHeight))
                .Select(p => OnSaddle(t, p + At(0, y, 0))).ToArray();
        }

        return Loft(
        [
            .. Steps(0, Math.PI / 2, 16).Skip(1).Select(a => Slice(0, -_saddleRearEnd * Math.Cos(a), Math.Sin(a))),
            .. Steps(0, 1, 40).Skip(1).Select(t => Slice(t, 0, 1)),
            .. Steps(Math.PI / 2, 0, 16).Skip(1).SkipLast(1).Select(a => Slice(1, _saddleFrontEnd * Math.Cos(a), Math.Sin(a))),
        ]).Color(_black);
    }

    /// <summary>Place a point on the saddle's middle line, which dips in the middle: Y follows it forward, Z points out of the top.</summary>
    private static Vector3 OnSaddle(double t, Vector3 p)
    {
        const double dip = 0.45, rearRise = 0.009, frontRise = 0.020;
        double rear = Math.Max(0, dip - t) / dip, front = Math.Max(0, t - dip) / (1 - dip);
        double height = _saddleH + rearRise * rear * rear + frontRise * front * front;
        double slope = 2 * (frontRise * front / (1 - dip) - rearRise * rear / dip) / (_saddleFront - _saddleRear);
        return At(0, Lerp(_saddleRear, _saddleFront, t), height) + p.Rotated(Vector3.Right, (float)Math.Atan(slope));
    }

    /// <summary>[toon] A fat roll around the back edge, for when the unicycle falls.</summary>
    private static Shape RearBumper() => Bumper(0, _saddleRearW, -_saddleRearEnd, r: 0.035, sunk: 0.020, below: 0.011, reach: 82.5);

    /// <summary>[toon] A thinner band, low around the nose.</summary>
    private static Shape FrontBumper() => Bumper(1, _saddleFrontW, _saddleFrontEnd, r: 0.018, sunk: 0.010, below: 0.010, reach: 58);

    /// <summary>
    /// A roll that follows the rounded end of the pad at t (0 = back, 1 = front), partly sunk into it.
    /// "length" is how far that end goes forward, "reach" how far the roll goes around each side, in degrees.
    /// </summary>
    private static Shape Bumper(double t, double halfWidth, double length, double r, double sunk, double below, double reach)
    {
        Vector3 Center(double a) =>
            At((halfWidth - sunk) * Math.Sin(a), (length - Math.CopySign(sunk, length)) * Math.Cos(a), -below);
        Vector3 Along(double a) => (Center(a + 0.001) - Center(a - 0.001)).Normalized();
        // Ring around the roll at angle a, moved along it to round off the ends
        Vector3[] Ring(double a, double shift, double size) =>
            Ellipse(Center(a) + Along(a) * (float)shift, Along(a).Cross(Vector3.Back) * (float)size, Vector3.Back * (float)size)
                .Select(p => OnSaddle(t, p)).ToArray();

        double end = reach * Math.PI / 180;
        return Loft(
        [
            .. Steps(0, Math.PI / 2, 12).Skip(1).Select(b => Ring(-end, -r * Math.Cos(b), r * Math.Sin(b))),
            .. Steps(-end, end, 48).Skip(1).Select(a => Ring(a, 0, r)),
            .. Steps(Math.PI / 2, 0, 12).Skip(1).SkipLast(1).Select(b => Ring(end, r * Math.Cos(b), r * Math.Sin(b))),
        ]).Color(_accent);
    }
    // ------------------------------------------------------------------ pedals

    /// <summary>Center line of a pedal (side = -1 left / +1 right). They are half a turn apart.</summary>
    private static Vector3 PedalPivot(int side)
    {
        double a = (side < 0 ? _pedalAngle : _pedalAngle + 180) * Math.PI / 180;
        return At(side * _pedalX, _pedalOrbit * Math.Sin(a), -_pedalOrbit * Math.Cos(a));
    }

    /// <summary>[toon] Rubber block pedal: two plump pads, one behind the other, held by a bar and two end plates.</summary>
    private static Shape Pedal(int side)
    {
        const double plate = 0.018;   // thickness
        static Shape Pad(double y) => Cushion(0.066, 0.0195, 0.046, round: 0.013, squareness: 4).Translate(0, y, 0);
        static Shape EndPlate(double x) => Cushion(0.019, 0.047, plate, round: 0.0085, squareness: 3).Rotate(0, 90, 0).Translate(x, 0, 0);

        return Union(
            Union(Pad(-0.032), Pad(0.032)).Color("#333333"),
            Union(
                EndPlate((plate - _pedalW) / 2),
                EndPlate((_pedalW - plate) / 2),
                OnAxle(0, _pedalW - plate, 0.0125)).Color(_accent)
        ).Translate(side * _pedalW / 2, 0, 0);
    }

    /// <summary>
    /// Flat block with rounded edges, centered. Seen from above it goes from an ellipse (squareness 2)
    /// to nearly a rectangle (squareness 5 and more).
    /// </summary>
    private static Shape Cushion(double halfX, double halfY, double thickness, double round, double squareness)
    {
        // The outline moved inward by "inset", at height z
        Vector3[] Ring(double inset, double z) => Enumerable.Range(0, 96).Select(i =>
        {
            double angle = Math.Tau * (i + 0.5) / 96, cos = Math.Cos(angle), sin = Math.Sin(angle);
            double x = Math.CopySign(Math.Pow(Math.Abs(cos), 2 / squareness), cos);
            double y = Math.CopySign(Math.Pow(Math.Abs(sin), 2 / squareness), sin);
            Vector3 outward = At(
                Math.CopySign(Math.Pow(Math.Abs(x), squareness - 1), x) / halfX,
                Math.CopySign(Math.Pow(Math.Abs(y), squareness - 1), y) / halfY, 0).Normalized();
            return At(halfX * x, halfY * y, z) - outward * (float)inset;
        }).ToArray();

        List<(double Inset, double Z)> upper = Steps(0, Math.PI / 2, 12)
            .Select(a => (Inset: round * (1 - Math.Cos(a)), Z: thickness / 2 - round * (1 - Math.Sin(a)))).ToList();
        return Loft(
        [
            .. upper.AsEnumerable().Reverse().Select(p => Ring(p.Inset, -p.Z)),
            .. upper.Select(p => Ring(p.Inset, p.Z)),
        ]);
    }
}
