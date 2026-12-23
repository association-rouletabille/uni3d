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
	const string Paint = "#f5502f";       // frame
	const string Black = "#1d1d1d";
	const string Steel = "#b0b0b0";
	const string Accent = "#f0b41e";      // saddle bumper
	const string Green = "#2aab45";       // seat clamp and hub
	// Wheel: a donut on a rim
	const double WheelR = 0.370;          // [est] outer radius, as with the real 27.5 x 3.0" tire
	public const double TireR = 0.065;    // [toon] radius of the donut's tube, treads included: 130 mm wide (the real tire: 76 mm)
	const double TireCenter = WheelR - TireR;   // from the axle to the middle of the tube
	const double TreadH = 0.004;          // [toon] how far the tread blocks stick out
	const int TreadRows = 44;             // [toon] rows around the tire, must be even: 3 blocks, 2 blocks, 3 blocks...
	const double RimW = 0.060;            // [toon]
	const double RimR = 0.262;            // [toon] its edges sink a few mm into the tire
	const double RimDepth = 0.032;        // [toon]

	// Hub and disc
	const double HubR = 0.033;            // [toon] one plain bar instead of the hub, bearings and axle
	const double ButtonBulge = 0.018;     // [toon] the hub ends in a domed button on each side
	const double DiscR = 0.095;           // [toon] solid, centered on the hub (the real rotor: 80 mm, on the left)
	const double DiscT = 0.018;           // [toon]

	// Frame, heights measured from the axle
	const double TubeR = 0.033;           // [toon] seat tube, arch and upper legs (the real ones: 17.5 and 15 mm)
	const double DropR = 0.060;           // [toon] teardrop at the end of each leg
	const double DropFlat = 0.68;         // [toon] its thickness along the axle: 1 = round
	const double DropH = 0.192;           // [toon] where the teardrop has become a plain tube
	const double DropX = 0.082;           // [toon] from the middle to each teardrop
	const double LegX = 0.1115;           // [toon] same, to each upper leg: tire + 13 mm clearance + leg radius
	const double ArchH = 0.329;           // [toon] where the legs start to arch
	const double FlareX = 0.060;          // [toon] how far the seat tube spreads over the arch, from the middle
	const double FlareTop = 0.512;        // [toon] where it has become a plain tube
	const double SeatTubeTop = 0.566;     // [photo]
	// Pedals: they circle the axle as if the cranks were still there
	const double PedalOrbit = 0.125;      // [spec] 125 mm cranks
	const double PedalX = 0.152;          // [toon] inner side of the pedal, clears the legs and the hub's buttons
	const double PedalW = 0.150;          // [toon] along the axle, at the widest (in the middle)
	const double PedalEndW = 0.116;       // [toon] same, at the front and back edges
	const double PedalL = 0.105;          // [toon] front to back
	const double PedalT = 0.024;          // [toon] thickness
	const double PedalAngle = 51;         // degrees forward of straight down

	private double _wheelAngle;           // radians rolled forward

	// Every part is described relative to its pivot: the axle, or the pedal's own center line.
	// The pedals circle the axle with the wheel (no chain, no freewheel) but stay level,
	// so each one is its own part.
	protected override IEnumerable<Part> Parts() =>
	[
		new("frame", Union(Fork(), SeatClamp(), Saddle()), Pivot: At(0, 0, WheelR)),
		new("wheel", Union(Wheel(), Hub(), Disc()), Pivot: At(0, 0, WheelR)),
		new("pedal_left", Pedal(-1), Pivot: PedalPivot(-1), Parent: "wheel"),
		new("pedal_right", Pedal(+1), Pivot: PedalPivot(+1), Parent: "wheel"),
	];

	/// <summary>Tip the frame over the axle (radians, forward > 0). The wheel stays where it is.</summary>
	public void Pitch(double angle)
	{
		if (GetPart("frame") is { } frame) frame.Rotation = new Vector3(-(float)angle, 0, 0);
	}

	/// <summary>Turn the wheel as if it rolled this far (meters, forward > 0) without slipping.</summary>
	public void Roll(double distance)
	{
		_wheelAngle = Math.IEEERemainder(_wheelAngle + distance / WheelR, Math.Tau);

		// Forward is -Z, so rolling forward is a negative rotation around X.
		var turn = new Vector3(-(float)_wheelAngle, 0, 0);
		if (GetPart("wheel") is { } wheel) wheel.Rotation = turn;
		// Cancel the wheel's rotation so the pedals stay level.
		if (GetPart("pedal_left") is { } left) left.Rotation = -turn;
		if (GetPart("pedal_right") is { } right) right.Rotation = -turn;
	}

	// ------------------------------------------------------------------ helpers

	static Vector3 At(double x, double y, double z) => new((float)x, (float)y, (float)z);

	static double Lerp(double a, double b, double t) => a + (b - a) * t;

	/// <summary>Cylinder around the axle line, centered at x along it.</summary>
	static Shape OnAxle(double x, double width, double r) =>
		Cylinder(h: width, r: r, center: true).Rotate(0, 90, 0).Translate(x, 0, 0);

	/// <summary>Smooth step from 0 (at a) to 1 (at b).</summary>
	static double Smooth(double a, double b, double v)
	{
		double t = Math.Clamp((v - a) / (b - a), 0, 1);
		return t * t * (3 - 2 * t);
	}

	/// <summary>Evenly spaced values from a to b, both included.</summary>
	static IEnumerable<double> Steps(double a, double b, int count) =>
		Enumerable.Range(0, count + 1).Select(i => Lerp(a, b, (double)i / count));

	// ------------------------------------------------------------------ wheel

	static Shape Wheel()
	{
		return Union(
			Torus(TireCenter, TireR - TreadH).Rotate(0, 90, 0).Color("#222222"),
			Treads(),
			(OnAxle(0, RimW, RimR) - OnAxle(0, 2 * RimW, RimR - RimDepth)).Metal(Steel));
	}

	/// <summary>[toon] Square blocks over the rounded top of the tire: rows of 3 alternate with rows of 2, placed between them.</summary>
	static Shape Treads()
	{
		const double size = 0.029;
		const double spread = 44;        // degrees between two blocks of a row, around the tube
		const double sunk = 0.004;       // hidden part, so the blocks' edges touch the tire
		return For(0, TreadRows - 1, row =>
		{
			int count = row % 2 == 0 ? 3 : 2;
			return For(0, count - 1, i =>
				Cube(size, size, TreadH + sunk, center: true)
					.Translate(0, 0, TireR - (TreadH + sunk) / 2)
					.Rotate(0, (i - (count - 1) / 2.0) * spread, 0)
					.Translate(0, 0, TireCenter)
					.Rotate(row * 360.0 / TreadRows, 0, 0));
		}).Color("#2e2e2e");
	}

	/// <summary>[toon] A bar from leg to leg, with a domed button on the outside of each teardrop.</summary>
	static Shape Hub()
	{
		const double buttonX = DropX + DropR * DropFlat - 0.0055;   // sunk a bit into the teardrop
		return Union(
			OnAxle(0, 2 * DropX, HubR),
			Sphere(1).Scale(ButtonBulge, HubR, HubR).Translate(-buttonX, 0, 0),
			Sphere(1).Scale(ButtonBulge, HubR, HubR).Translate(buttonX, 0, 0)).Color(Green);
	}

	static Shape Disc() => OnAxle(0, DiscT, DiscR).Metal("#c8c8c8");
	// ------------------------------------------------------------------ frame

	static Shape Fork() => Union(LegsAndArch(), SeatTube()).Glossy(Paint);

	/// <summary>One skin from the bottom of a teardrop, up the leg, over the tire and down to the other teardrop.</summary>
	static Shape LegsAndArch()
	{
		static Vector3[] LegRing(int side, double x, double z, double halfWidth, double halfDepth) =>
			Ellipse(At(side * x, 0, z), At(side * halfWidth, 0, 0), At(0, halfDepth, 0));

		static IEnumerable<Vector3[]> Leg(int side)
		{
			// Rounded bottom of the teardrop
			foreach (double a in Steps(0, Math.PI / 2, 16).Skip(1))
				yield return LegRing(side, DropX, -DropR * Math.Cos(a), DropR * DropFlat * Math.Sin(a), DropR * Math.Sin(a));
			// Its top melts into the tube, while the leg moves away from the wheel
			foreach (double z in Steps(0, ArchH, 56).Skip(1))
			{
				double r = Lerp(TubeR, DropR, Math.Pow(1 - Smooth(0, DropH, z), 1.15));
				double flat = Lerp(DropFlat, 1, Smooth(0.009, DropH - 0.018, z));
				yield return LegRing(side, Lerp(DropX, LegX, Smooth(0.018, 0.256, z)), z, r * flat, r);
			}
		}

		var arch = Steps(0, Math.PI, 48).Skip(1).SkipLast(1).Select(a =>
		{
			var outward = At(Math.Cos(a), 0, Math.Sin(a));
			return Ellipse(At(0, 0, ArchH) + outward * (float)LegX, outward * (float)TubeR, At(0, TubeR, 0));
		});
		return Loft([.. Leg(+1), .. arch, .. Leg(-1).Reverse()]);
	}

	/// <summary>Seat tube that spreads at the bottom, so that it flows out of the arch without an edge.</summary>
	static Shape SeatTube()
	{
		// Point of the arch's surface: along = angle from its top, around = angle around its tube, 0 on the outside
		static Vector3 OnArch(double along, double around, double r)
		{
			var outward = At(Math.Sin(along), 0, Math.Cos(along));
			return At(0, 0, ArchH) + outward * (float)(LegX + r * Math.Cos(around)) + At(0, r * Math.Sin(around), 0);
		}

		// The tube's foot: an oval drawn on the arch, which reaches the arch's middle at the front and back
		static Vector3 Foot(double angle, double size, double r) => OnArch(
			size * FlareX / (LegX + TubeR) * Math.Cos(angle), size * Math.PI / 2 * Math.Sin(angle), r);

		// t = 0 on the foot, 1 where the plain tube starts. Each side of the skin is a Bezier curve
		// that leaves along the arch's surface and arrives along the tube.
		static Vector3 Skin(double angle, double t)
		{
			const double r = TubeR - 0.0003;   // barely under the arch's surface
			var from = Foot(angle, 1, r);
			var to = At(TubeR * Math.Cos(angle), TubeR * Math.Sin(angle), FlareTop);
			float handle = 0.45f * from.DistanceTo(to);
			var leave = from + (Foot(angle, 0.99, r) - from).Normalized() * handle;
			var arrive = to + Vector3.Forward * handle;   // (0, 0, -1): down
			return from.BezierInterpolate(leave, arrive, to, (float)t);
		}

		static Vector3[] Ring(Func<double, Vector3> point) =>
			Enumerable.Range(0, 64).Select(i => point(Math.Tau * i / 64)).ToArray();

		return Loft(
		[
			Ring(a => Foot(a, 0.9, TubeR - 0.015)),   // these two are hidden inside the arch
			Ring(a => Foot(a, 1.1, TubeR - 0.003)),
			.. Steps(0, 1, 20).Select(t => Ring(a => Skin(a, t))),
			Ring(a => At(TubeR * Math.Cos(a), TubeR * Math.Sin(a), SeatTubeTop)),
		]);
	}

	/// <summary>[toon] A ring with rounded edges that closes the seat tube.</summary>
	static Shape SeatClamp()
	{
		const double r = 0.046, height = 0.040, round = 0.012;
		static Vector3[] Ring(double z, double r) => Ellipse(At(0, 0, SeatTubeTop + z), At(r, 0, 0), At(0, r, 0));
		var upper = Steps(0, Math.PI / 2, 8)
			.Select(a => (Z: height / 2 - round * (1 - Math.Sin(a)), R: r - round * (1 - Math.Cos(a)))).ToList();
		return Loft(
		[
			.. upper.AsEnumerable().Reverse().Select(p => Ring(-p.Z, p.R)),
			.. upper.Select(p => Ring(p.Z, p.R)),
		]).Color(Green);
	}

	// ------------------------------------------------------------------ saddle

	const double SaddleRear = -0.119, SaddleFront = 0.146;   // [toon] where the rounded ends start, 406 mm overall
	const double SaddleH = 0.713;                            // [toon] lowest point of its middle line, 68 mm of air below the pad
	const double SaddleRearW = 0.121, SaddleFrontW = 0.084;  // [toon] half widths
	const double SaddleRearT = 0.058, SaddleFrontT = 0.042;  // [toon] half thicknesses
	const double SaddleRearEnd = 0.087, SaddleFrontEnd = 0.055;   // [toon] length of the rounded ends

	/// <summary>The saddle floats above the clamp. It has a smooth pad, wider at the back, and a bumper.</summary>
	static Shape Saddle() => Union(SaddlePad(), SaddleBumper());

	static Shape SaddlePad()
	{
		// Slice across the saddle: t = 0 at the back, 1 at the front, y further along the slope
		static Vector3[] Slice(double t, double y, double size)
		{
			double halfWidth = Lerp(SaddleRearW, SaddleFrontW, Smooth(0, 1, t)) * size;
			double halfHeight = Lerp(SaddleRearT, SaddleFrontT, Smooth(0, 1, t)) * size;
			return Ellipse(Vector3.Zero, At(halfWidth, 0, 0), At(0, 0, halfHeight))
				.Select(p => OnSaddle(t, p + At(0, y, 0))).ToArray();
		}

		return Loft(
		[
			.. Steps(0, Math.PI / 2, 16).Skip(1).Select(a => Slice(0, -SaddleRearEnd * Math.Cos(a), Math.Sin(a))),
			.. Steps(0, 1, 40).Skip(1).Select(t => Slice(t, 0, 1)),
			.. Steps(Math.PI / 2, 0, 16).Skip(1).SkipLast(1).Select(a => Slice(1, SaddleFrontEnd * Math.Cos(a), Math.Sin(a))),
		]).Color(Black);
	}

	/// <summary>Place a point on the saddle's middle line, which dips in the middle: Y follows it forward, Z points out of the top.</summary>
	static Vector3 OnSaddle(double t, Vector3 p)
	{
		const double dip = 0.45, rearRise = 0.009, frontRise = 0.020;
		double rear = Math.Max(0, dip - t) / dip, front = Math.Max(0, t - dip) / (1 - dip);
		double height = SaddleH + rearRise * rear * rear + frontRise * front * front;
		double slope = 2 * (frontRise * front / (1 - dip) - rearRise * rear / dip) / (SaddleFront - SaddleRear);
		return At(0, Lerp(SaddleRear, SaddleFront, t), height) + p.Rotated(Vector3.Right, (float)Math.Atan(slope));
	}

	/// <summary>[toon] Bumper: a fat roll around the back edge, half sunk into the pad, for when the unicycle falls.</summary>
	static Shape SaddleBumper()
	{
		const double r = 0.035, sunk = 0.020, below = 0.011;
		const double reach = 82.5 * Math.PI / 180;   // how far it goes around each side

		static Vector3 Center(double a) =>
			At((SaddleRearW - sunk) * Math.Sin(a), -(SaddleRearEnd - sunk) * Math.Cos(a), -below);
		static Vector3 Along(double a) => (Center(a + 0.001) - Center(a - 0.001)).Normalized();
		// Ring around the roll at angle a, moved along it to round off the ends
		static Vector3[] Ring(double a, double shift, double size) =>
			Ellipse(Center(a) + Along(a) * (float)shift, Along(a).Cross(Vector3.Back) * (float)size, Vector3.Back * (float)size)
				.Select(p => OnSaddle(0, p)).ToArray();

		return Loft(
		[
			.. Steps(0, Math.PI / 2, 12).Skip(1).Select(b => Ring(-reach, -r * Math.Cos(b), r * Math.Sin(b))),
			.. Steps(-reach, reach, 48).Skip(1).Select(a => Ring(a, 0, r)),
			.. Steps(Math.PI / 2, 0, 12).Skip(1).SkipLast(1).Select(b => Ring(reach, r * Math.Cos(b), r * Math.Sin(b))),
		]).Color(Accent);
	}
	// ------------------------------------------------------------------ pedals

	/// <summary>Center line of a pedal (side = -1 left / +1 right). They are half a turn apart.</summary>
	static Vector3 PedalPivot(int side)
	{
		double a = (side < 0 ? PedalAngle : PedalAngle + 180) * Math.PI / 180;
		return At(side * PedalX, PedalOrbit * Math.Sin(a), -PedalOrbit * Math.Cos(a));
	}

	/// <summary>Platform pedal: a flat hexagonal frame, with an opening on each side of the bar that holds the axle.</summary>
	static Shape Pedal(int side)
	{
		const double rail = 0.013, bar = 0.012;   // front and back rails, half of the center bar
		const double end = PedalL / 2;

		// Half of the outline's width, y away from the axle line
		static double HalfWidth(double y) => Lerp(PedalW, PedalEndW, y / end) / 2;

		var outline = LinearExtrude(PedalT, center: true, points:
		[
			(HalfWidth(0), 0), (HalfWidth(end), end), (-HalfWidth(end), end),
			(-HalfWidth(0), 0), (-HalfWidth(end), -end), (HalfWidth(end), -end),
		]);
		double near = HalfWidth(bar) - 0.016, far = HalfWidth(end - rail) - 0.016;
		var opening = LinearExtrude(2 * PedalT, center: true, points:
			[(near, bar), (far, end - rail), (-far, end - rail), (-near, bar)]);

		return Union(
			outline - opening - opening.Rotate(0, 0, 180),
			OnAxle(0, PedalW - 0.012, 0.016)   // axle barrel, a bit thicker than the frame
		).Translate(side * PedalW / 2, 0, 0).Color("#333333");
	}
}
