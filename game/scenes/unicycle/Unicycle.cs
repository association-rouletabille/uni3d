using System;
using System.Collections.Generic;
using Godot;
using Uni3D.Modeling;
using static Uni3D.Modeling.Scad;

namespace Uni3D;

/// <summary>
/// The unicycle, OpenSCAD style, with the dimensions of a QU-AX QX #rgb Disc Muni 27.5"
/// and 125 mm cranks. Meters, Z up, rolls along +Y, axle along X (+X = rider's right).
///
/// [spec]  = published by QU-AX or a dealer (sources in notes.md)
/// [photo] = measured on the official product photos, a few mm of error
/// [est]   = plausible value, no source found
/// </summary>
[Tool]
public partial class Unicycle : ShapeModel
{
	const string Paint = "#e8553e";       // frame, seat post, clamp and rim
	const string Black = "#1d1d1d";
	const string HubRed = "#c4202f";
	const string Steel = "#b0b0b0";

	// Wheel: 27.5 x 3.0" tire (ETRTO 80-584)
	const double WheelR = 0.370;          // [est] outer radius: 584 mm bead seat + 3.0" tire, about 740 mm across
	const double BeadR = 0.292;           // [spec] 584 mm / 2
	const double TireW = 0.076;           // [spec] 3.0", nominal
	const double RimW = 0.045;            // [spec]
	const double RimR = 0.298;            // [est] bead seat + 6 mm flange
	const double RimDepth = 0.025;        // [photo]
	const int Spokes = 36;                // [spec] 36-hole hub

	// Hub and disc
	const double BearingX = 0.050;        // [spec] 100 mm between bearing centers
	const double BearingR = 0.021;        // [spec] 42 x 24 x 12 mm bearings
	const double BearingW = 0.012;        // [spec]
	const double SpindleR = 0.012;        // [spec]
	const double FlangeRightX = 0.030;    // [est]
	const double FlangeLeftX = -0.022;    // [est] closer to the middle, to make room for the disc
	const double RotorR = 0.080;          // [spec] 160 mm rotor
	const double RotorX = -0.034;         // [photo] on the hub, inside the left fork leg

	// Frame, heights measured from the axle
	const double CrownH = 0.378;          // [spec] axle to lower end of the crown
	const double LegX = 0.062;            // 94 mm clear width at the tire [spec] + leg radius
	const double LegR = 0.015;            // [photo]
	const double LegTipR = 0.011;         // [photo]
	const double ArchH = 0.345;           // [photo] where the legs start to arch
	const double SeatTubeR = 0.0349 / 2;  // [spec]
	const double SeatTubeTop = 0.568;     // [photo] 190 mm seat tube
	const double PostR = 0.0316 / 2;      // [spec]
	const double PostTop = 0.656;         // [photo] adjustable on the real one

	// Drive
	const double CrankL = 0.125;          // [spec] QU-AX 125/145 dual-hole cranks, pedal in the 125 mm hole
	const double CrankOuterHole = 0.145;  // [spec]
	const double CrankX = 0.086;          // [photo] clears the fork legs
	const double CrankT = 0.018;          // [est]
	const double PedalSize = 0.100;       // [est]
	const double CrankAngle = 51;         // degrees forward of straight down

	private double _wheelAngle;           // radians rolled forward

	// Every part is described relative to its pivot: the axle, or the crank's hole for the pedals.
	// The cranks are fixed to the hub (no chain, no freewheel), so they are part of the wheel.
	// The pedals hang from the cranks but spin freely, so each one is its own part.
	protected override IEnumerable<Part> Parts() =>
	[
		new("frame", Union(Fork(), SeatPost(), Saddle()), Pivot: At(0, 0, WheelR)),
		new("wheel", Union(Wheel(), Hub(), Disc(), CrankArm(-1), CrankArm(+1)), Pivot: At(0, 0, WheelR)),
		new("pedal_left", Pedal(-1), Pivot: CrankEnd(-1), Parent: "wheel"),
		new("pedal_right", Pedal(+1), Pivot: CrankEnd(+1), Parent: "wheel"),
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
		const double tube = (WheelR - BeadR) / 2;
		return Union(
			Torus(BeadR + tube, tube).Scale(1, 1, TireW / 2 / tube).Rotate(0, 90, 0).Color("#222222"),
			(OnAxle(0, RimW, RimR) - OnAxle(0, 2 * RimW, RimR - RimDepth)).Color(Paint),
			// Spokes alternate between the two hub flanges and meet in the middle of the rim
			For(0, Spokes - 1, i =>
				Tube(At(i % 2 == 0 ? FlangeRightX : FlangeLeftX, 0, 0.02), At(0, 0, RimR - RimDepth / 2), 0.0012, 0.0012, fn: 4)
					.Rotate(i * 360.0 / Spokes, 0, 0)).Color("#303030"));
	}

	static Shape Hub() => Union(
		Union(
			OnAxle(0, 0.076, 0.018),
			OnAxle(FlangeRightX, 0.004, 0.030),
			OnAxle(FlangeLeftX, 0.004, 0.030)).Color(HubRed),
		Union(
			OnAxle(0, 2 * CrankX, SpindleR),
			OnAxle(BearingX, BearingW, BearingR),
			OnAxle(-BearingX, BearingW, BearingR)).Color(Steel));

	/// <summary>Two-piece brake disc: steel rotor on a red carrier.</summary>
	static Shape Disc() => Union(
		(OnAxle(RotorX, 0.002, RotorR) - OnAxle(RotorX, 0.01, RotorR - 0.022)).Color("#c8c8c8"),
		OnAxle(RotorX, 0.004, RotorR - 0.020).Color(HubRed));

	// ------------------------------------------------------------------ frame

	static Shape Fork() => Union(
		Leg(-1),
		Leg(+1),
		// Unicrown: the legs arch over the tire and meet at the seat tube
		(Torus(LegX, LegR).Rotate(90, 0, 0)
			& Cube(0.2, 0.1, 0.1, center: true).Translate(0, 0, 0.05)).Translate(0, 0, ArchH),
		// Seat tube, thicker at the bottom
		Cylinder(h: SeatTubeTop - CrownH, r: SeatTubeR).Translate(0, 0, CrownH),
		Cylinder(h: 0.097, r: SeatTubeR + 0.0015).Translate(0, 0, CrownH),
		BearingHousing(-1),
		BearingHousing(+1)
	).Color(Paint);

	static Shape Leg(int side)
	{
		var tip = At(side * BearingX, 0, 0.022);
		var knee = At(side * 0.059, 0, 0.188);   // [photo] thinner and closer to the wheel below this point
		var top = At(side * LegX, 0, ArchH);
		return Union(
			Tube(tip, knee, LegTipR, LegR),
			Sphere(LegR).Translate(knee),
			Tube(knee, top, LegR, LegR));
	}

	static Shape BearingHousing(int side) => Difference(
		Union(
			OnAxle(side * BearingX, 0.016, BearingR + 0.005),
			Cube(0.016, 0.074, 0.018, center: true).Translate(side * BearingX, 0, 0)),   // bolt ears
		OnAxle(side * BearingX, 0.03, BearingR));

	static Shape SeatPost() => Union(
		Cylinder(h: PostTop - SeatTubeTop + 0.05, r: PostR).Translate(0, 0, SeatTubeTop - 0.05),
		Cylinder(h: 0.022, r: SeatTubeR + 0.004, center: true).Translate(0, 0, SeatTubeTop - 0.008)   // clamp
	).Color(Paint);

	/// <summary>Saddle: a row of overlapping ellipsoids along a curve that dips over the seat post.</summary>
	static Shape Saddle()
	{
		const double rear = -0.155, front = 0.215;   // [photo] 370 mm long
		const int last = 24;
		return For(0, last, i =>
		{
			double t = (double)i / last;
			double y = Lerp(rear + 0.04, front - 0.04, t);
			double bend = y > 0 ? 3.0 : 1.8;
			double rise = bend * y * y;
			double slope = Math.Atan(2 * bend * y) * 180 / Math.PI;   // follow the curve, or ridges show
			double halfWidth = Lerp(0.070, 0.045, t);   // [est] 140 mm at the back, 90 mm at the front
			double halfHeight = Lerp(0.030, 0.024, t);
			return Sphere(1, fn: 32).Scale(halfWidth, 0.045, halfHeight).Rotate(slope, 0, 0)
				.Translate(0, y, PostTop + 0.022 + rise);
		}).Color(Black);
	}

	// ------------------------------------------------------------------ drive

	static double AngleOf(int side) => side < 0 ? CrankAngle : CrankAngle + 180;

	/// <summary>Where the pedal attaches (side = -1 left / +1 right).</summary>
	static Vector3 CrankEnd(int side)
	{
		double a = AngleOf(side) * Math.PI / 180;
		return At(side * CrankX, CrankL * Math.Sin(a), -CrankL * Math.Cos(a));
	}

	static Shape CrankArm(int side)
	{
		const double width = 0.028;
		var arm = Union(
			OnAxle(0, CrankT, 0.020),                                                         // around the spindle
			Cube(CrankT, width, CrankOuterHole, center: true).Translate(0, 0, -CrankOuterHole / 2),
			OnAxle(0, CrankT, width / 2).Translate(0, 0, -CrankOuterHole));                   // rounded end
		return Union(
			(arm - OnAxle(0, 0.05, 0.007).Translate(0, 0, -CrankOuterHole)).Color(Black),     // unused 145 mm hole
			OnAxle(side * (CrankT / 2 + 0.001), 0.004, 0.012).Color(HubRed),                  // axle cap
			OnAxle(side * -0.018, 0.020, 0.016).Color(Black)                                  // spacer to the bearing
		).Rotate(AngleOf(side), 0, 0).Translate(side * CrankX, 0, 0);
	}

	/// <summary>Pedal, relative to its hole in the crank.</summary>
	static Shape Pedal(int side)
	{
		const double inner = CrankT / 2 + 0.008;
		return Union(
			Cylinder(h: inner + 0.01, r: 0.006).Rotate(0, 90 * side, 0).Color(Steel),         // spindle, outward
			Cube(PedalSize, PedalSize, 0.020, center: true)
				.Translate(side * (inner + PedalSize / 2), 0, 0).Color("#333333"));
	}
}
