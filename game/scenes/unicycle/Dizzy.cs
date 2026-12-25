using System;

namespace Uni3D;

/// <summary>
/// As if it had slammed into a wall: it stops dead, its frame whips forward, and it is thrown back a little.
/// Stars pop out at once and circle around its head. It sways on the spot, then zigzags along the path like
/// a drunk, very slowly at first, then faster and faster. The stars fade out as it gets back to riding.
/// </summary>
/// <param name="speed">Riding speed after, in m/s.</param>
/// <param name="ridingPitch">How far the frame is tipped after, in radians.</param>
/// <param name="startPitch">And before.</param>
public sealed class Dizzy(double speed, double ridingPitch, double startPitch) : Trick
{
    // The crash
    private const double _rebound = 0.30;       // meters thrown back
    private const double _whip = 26;            // degrees the frame tips forward
    private const double _recoil = 15;          // and then backward
    private const double _squeeze = 0.22;       // how hard it is squeezed against the wall: 0 = rigid

    // The zigzag
    private const double _setOff = 1.2;         // seconds after the crash
    private const double _length = 3.7;         // meters along the path to get from there to the riding speed
    private const double _slowStart = 1.5;      // 1 = speeds up steadily, more = stays slow for longer
    private const double _swerve = 0.14;        // meters to each side of the path, a bit more at times
    private const double _swerves = 3.5;        // how many times it goes left, then right
    private const double _shortStart = 0.6;     // 1 = they are all as long, less = the first ones are shorter

    // The rest, from the crash on
    private const double _stagger = 10;         // degrees the frame leans to each side, a bit more at times
    private const double _reel = 3;             // degrees it tips forward and back
    private const double _loll = 17;            // degrees the head tilts to each side
    private const double _nod = 7;              // degrees it goes up and down meanwhile, so that it rolls around
    private const double _lollPeriod = 1.5;     // seconds
    private const double _starsFade = 1.0;      // seconds. They are gone just before it is back to normal

    /// <summary>
    /// Meters that the wheel has rolled when it is at 0, 1, 2... thousandths of the length: zigzagging makes
    /// the way longer.
    /// </summary>
    private static readonly double[] _rolled = MeasureZigzag();

    /// <summary>Seconds it takes to roll all that way, and to end at the riding speed.</summary>
    private readonly double _speedUp = _rolled[^1] * (_slowStart + 1) / speed;

    public override double Duration => _setOff + _speedUp;

    public override TrickPose At(double time)
    {
        time = Math.Min(time, Duration);
        double recovered = Ramp(time, Duration - 1.8, Duration - 0.1);
        double dizzy = Ramp(time, 0.3, 1.0) - recovered;
        double stopped = Ramp(time, 0, 0.25) - recovered;

        double crash = _whip * Ramp(time, 0, 0.11) - (_whip + _recoil) * Ramp(time, 0.11, 0.42) + _recoil * Ramp(time, 0.50, 1.15);
        double squeezed = _squeeze * Math.Exp(-9 * time) * Math.Sin(Math.Tau * 3.2 * time);

        // In step with the zigzag: it leans the way it is about to go. Before that, it sways slower and slower.
        // The second wave makes it irregular.
        double along = Along(time);
        double sway = Math.Max(_setOff + 0.6 - time, 0);
        double swing = Swing(along) - sway * sway;
        double lean = _stagger * (Math.Cos(swing + Math.Tau / 8) + 0.35 * Math.Sin(1.7 * swing));
        double loll = Math.Tau * time / _lollPeriod;

        return new TrickPose(
            Mix(time < _setOff ? startPitch : ridingPitch, 0, stopped) + Radians(crash) + Radians(_reel) * Math.Sin(0.8 * swing) * dizzy,
            Riding: 1 - stopped,
            Travel: along - _rebound * ThrownBack(time),
            Stretch: 1 + squeezed,
            Swerve: Swerve(along), Lean: Radians(lean) * dizzy,
            Spot: new Spot(0, 0, Heading(along)),
            Saddle: new SaddlePose(
                Pitch: Radians(_nod) * Math.Cos(loll) * dizzy,
                Roll: Radians(_loll) * Math.Sin(loll) * dizzy),
            Stars: new Stars(time, Ramp(time, Duration - 0.1 - _starsFade, Duration - 0.1)));
    }

    /// <summary>From 0 to 1: at full speed right away, then slower and slower.</summary>
    private static double ThrownBack(double time)
    {
        double left = 1 - Math.Clamp((time - 0.05) / 0.60, 0, 1);
        return 1 - left * left;
    }

    /// <summary>
    /// Meters covered along the path since it set off. The wheel rolls faster and faster: its speed follows a
    /// power of the time.
    /// </summary>
    private double Along(double time)
    {
        double rolled = _rolled[^1] * Math.Pow(Math.Clamp((time - _setOff) / _speedUp, 0, 1), _slowStart + 1);
        int next = Array.FindIndex(_rolled, 1, distance => distance >= rolled);
        if (next < 0)
        {
            return _length;
        }

        double part = (rolled - _rolled[next - 1]) / (_rolled[next] - _rolled[next - 1]);
        return _length * (next - 1 + part) / (_rolled.Length - 1);
    }

    private static double[] MeasureZigzag()
    {
        const int steps = 1000;
        double[] rolled = new double[steps + 1];
        for (int i = 1; i <= steps; i++)
        {
            double from = _length * (i - 1) / steps, to = _length * i / steps;
            rolled[i] = rolled[i - 1] + double.Hypot(to - from, Swerve(to) - Swerve(from));
        }
        return rolled;
    }

    /// <summary>How far it is in the zigzag, in radians: a full turn each time it has gone left, then right.</summary>
    private static double Swing(double along) => Math.Tau * _swerves * Math.Pow(Math.Max(along, 0) / _length, _shortStart);

    /// <summary>
    /// Meters to the left of the path. A slower second wave makes it irregular. It depends on the distance and
    /// not on the time, so that it only turns while it rolls.
    /// </summary>
    private static double Swerve(double along)
    {
        double swing = Swing(along);
        double strength = Ramp(along, 0, 0.6) * Ramp(_length - along, 0.15, 1.5);
        return _swerve * strength * (Math.Sin(swing) + 0.35 * Math.Sin(0.55 * swing + 1));
    }

    /// <summary>It faces where it goes: radians to the left of the path.</summary>
    private static double Heading(double along)
    {
        const double step = 0.001;
        return Math.Atan((Swerve(along + step) - Swerve(along - step)) / (2 * step));
    }
}
