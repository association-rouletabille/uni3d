using System;
using System.Collections.Generic;
using Godot;
using Uni3D.Modeling;
using static Uni3D.Modeling.Scad;

namespace Uni3D;

/// <summary>
/// The unicycle, OpenSCAD style. Its proportions come from a QU-AX QX #rgb Disc Muni 27.5" with
/// 125 mm cranks, made toon-ish: no spokes or cranks, so the rim and the pedals float in place.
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
	const string Paint = "#e8553e";       // frame
	const string Black = "#1d1d1d";
	const string HubRed = "#c4202f";
	const string Steel = "#b0b0b0";
	const string Accent = "#f7c325";      // saddle handle and bumper
	const string ClampGreen = "#2f9e44";

	// Wheel: a donut on a rim
	const double WheelR = 0.370;          // [est] outer radius, as with the real 27.5 x 3.0" tire
	public const double TireR = 0.065;    // [toon] radius of the donut's tube: 130 mm wide (the real tire: 76 mm)
	const double TireCenter = WheelR - TireR;   // from the axle to the middle of the tube
	const double RimW = 0.060;            // [toon]
	const double RimR = 0.255;            // [toon] its edges sink 8 mm into the tire
	const double RimDepth = 0.025;        // [photo]

	// Hub and disc
	const double BearingX = 0.068;        // [toon] from the middle to each bearing (the real hub: 50 mm)
	const double BearingR = 0.021;        // [spec] 42 x 24 x 12 mm bearings
	const double BearingW = 0.012;        // [spec]
	const double SpindleR = 0.012;        // [spec]
	const double SpindleL = 0.172;        // [toon] stops just outside the bearing housings
	const double DiscR = 0.095;           // [toon] solid, centered on the hub (the real rotor: 80 mm, on the left)
	const double DiscT = 0.010;           // [toon]

	// Frame, heights measured from the axle
	const double CrownH = 0.405;          // [toon] lower end of the seat tube, 35 mm above the tire
	const double LegX = 0.100;            // [toon] tire + 13 mm clearance + leg radius
	const double KneeX = 0.091;           // [toon] the legs are thinner and closer to the wheel below the knee
	const double KneeH = 0.188;           // [photo]
	const double LegR = 0.022;            // [toon] (the real one: 15 mm)
	const double LegTipR = 0.017;         // [toon] (11 mm)
	const double ArchH = 0.325;           // [toon] where the legs start to arch
	const double SeatTubeR = 0.025;       // [toon] (17.5 mm)
	const double SeatTubeTop = 0.568;     // [photo]
	const double PostR = 0.020;           // [toon] (15.8 mm)
	const double PostTop = 0.656;         // [photo] adjustable on the real one

	// Pedals: they circle the axle as if the cranks were still there
	const double PedalOrbit = 0.125;      // [spec] 125 mm cranks
	const double PedalX = 0.126;          // [toon] inner side of the pedal, clears the legs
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
		new("frame", Union(Fork(), SeatPost(), Saddle()), Pivot: At(0, 0, WheelR)),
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

	/// <summary>Straight tube between two points, tapering from r1 to r2.</summary>
	static Shape Tube(Vector3 from, Vector3 to, double r1, double r2, int fn = 0) =>
		Cylinder(h: from.DistanceTo(to), r1: r1, r2: r2, fn: fn)
			.Transformed(new Transform3D(new Basis(new Quaternion(Vector3.Back, from.DirectionTo(to))), from));

	// ------------------------------------------------------------------ wheel

	static Shape Wheel()
	{
		return Union(
			Torus(TireCenter, TireR).Rotate(0, 90, 0).Color("#222222"),
			(OnAxle(0, RimW, RimR) - OnAxle(0, 2 * RimW, RimR - RimDepth)).Metal(Steel));
	}

	static Shape Hub() => Union(
		OnAxle(0, 2 * BearingX - 0.032, 0.018).Color(HubRed),
		Union(
			OnAxle(0, SpindleL, SpindleR),
			OnAxle(BearingX, BearingW, BearingR),
			OnAxle(-BearingX, BearingW, BearingR)).Color(Steel));

	static Shape Disc() => OnAxle(0, DiscT, DiscR).Metal("#c8c8c8");
	// ------------------------------------------------------------------ frame

	static Shape Fork() => Union(
		Leg(-1),
		Leg(+1),
		// Unicrown: the legs arch over the tire and meet at the seat tube
		(Torus(LegX, LegR).Rotate(90, 0, 0)
			& Cube(0.3, 0.1, 0.2, center: true).Translate(0, 0, 0.1)).Translate(0, 0, ArchH),
		// Seat tube, thicker at the bottom
		Cylinder(h: SeatTubeTop - CrownH, r: SeatTubeR).Translate(0, 0, CrownH),
		Cylinder(h: 0.097, r: SeatTubeR + 0.004).Translate(0, 0, CrownH),
		BearingHousing(-1),
		BearingHousing(+1)
	).Color(Paint);

	static Shape Leg(int side)
	{
		var tip = At(side * BearingX, 0, 0.022);
		var knee = At(side * KneeX, 0, KneeH);
		var top = At(side * LegX, 0, ArchH);
		return Union(
			Tube(tip, knee, LegTipR, LegR),
			Sphere(LegR).Translate(knee),
			Tube(knee, top, LegR, LegR));
	}

	static Shape BearingHousing(int side) => Difference(
		Union(
			OnAxle(side * BearingX, 0.026, BearingR + 0.009),
			Cube(0.026, 0.084, 0.024, center: true).Translate(side * BearingX, 0, 0)),   // bolt ears
		OnAxle(side * BearingX, 0.04, BearingR));

	static Shape SeatPost() => Union(
		Cylinder(h: PostTop - SeatTubeTop + 0.05, r: PostR).Translate(0, 0, SeatTubeTop - 0.05).Metal(Steel),
		Cylinder(h: 0.030, r: SeatTubeR + 0.007, center: true).Translate(0, 0, SeatTubeTop - 0.008).Color(ClampGreen));

	const double SaddleRear = -0.115, SaddleFront = 0.175;   // [photo] centers of the end ellipsoids, 370 mm overall

	static Shape Saddle() => Union(SaddlePad(), SaddleHandle(), SaddleBumper());

	/// <summary>Pad: a row of overlapping ellipsoids along a curve that dips over the seat post.</summary>
	static Shape SaddlePad()
	{
		const int last = 40;   // fewer show ridges
		return For(0, last, i =>
		{
			double t = (double)i / last;
			double halfWidth = Lerp(0.078, 0.052, t);   // [toon] 156 mm at the back, 104 mm at the front
			double halfHeight = Lerp(0.046, 0.037, t);  // [toon] 92 mm thick at the back, 74 mm at the front
			return OnSaddle(Lerp(SaddleRear, SaddleFront, t), Sphere(1, fn: 32).Scale(halfWidth, 0.045, halfHeight));
		}).Color(Black);
	}

	/// <summary>Place a shape on the saddle's curve: its Y follows the curve forward, its Z points out of the top.</summary>
	static Shape OnSaddle(double y, Shape shape)
	{
		double bend = y > 0 ? 3.0 : 1.8;
		double slope = Math.Atan(2 * bend * y) * 180 / Math.PI;
		return shape.Rotate(slope, 0, 0).Translate(0, y, PostTop + 0.034 + bend * y * y);
	}

	/// <summary>[toon] Grab handle: a solid cap over the nose. The fingers curl into the groove below.</summary>
	static Shape SaddleHandle()
	{
		var cap = Sphere(1).Scale(0.064, 0.086, 0.045).Translate(0, 0.020, 0)
			- Cube(0.2, 0.2, 0.2, center: true).Translate(0, -0.120, 0);   // straight edge against the pad
		return OnSaddle(SaddleFront, cap).Color(Accent);
	}
	/// <summary>[toon] Bumper: a crescent around the lower back edge, for when the unicycle falls.</summary>
	static Shape SaddleBumper()
	{
		const double r = 0.060, tube = 0.018, endAngle = 18;   // the ends reach this far forward, in degrees
		double x = r * Math.Cos(endAngle * Math.PI / 180), y = r * Math.Sin(endAngle * Math.PI / 180);
		return OnSaddle(SaddleRear, Union(
			Torus(r, tube) - Cube(0.2, 0.2, 0.1, center: true).Translate(0, y + 0.1, 0),
			Sphere(tube).Translate(x, y, 0),
			Sphere(tube).Translate(-x, y, 0)).Scale(1.19, 0.80, 1.2).Translate(0, 0, -0.015)).Color(Accent);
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
