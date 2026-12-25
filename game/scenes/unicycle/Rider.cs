using System;
using Godot;

namespace Uni3D;

/// <summary>
/// Rides its child <see cref="Unicycle"/> around a figure eight centered on this node
/// and does tricks on request: I = idle, H = hop, S = sad, E = excited, P = puzzled, D = dizzy,
/// B = hard brake. R switches between riding and racing, at any time. The player sees these keys in scenes/ui/commands.tscn.
///
/// A trick waits until the cranks are in the right position (dizzy and hard brake start at once), plays once,
/// then the ride resumes from where the trick left it. A hard brake skids off the figure eight: the ride goes back to it.
/// </summary>
public partial class Rider : Node3D
{
    /// <summary>Distance from the crossing to the tip of each loop, in meters.</summary>
    [Export(PropertyHint.Range, "1,10,0.1")]
    public float Size { get; set; } = 3f;

    /// <summary>How fast it rides, in m/s. Of all the tricks, it only changes the hard brake.</summary>
    [Export(PropertyHint.Range, "0,5,0.1")]
    public float Speed { get; set; } = 2.2f;

    /// <summary>The same when it races.</summary>
    [Export(PropertyHint.Range, "0,8,0.1")]
    public float RaceSpeed { get; set; } = 3.8f;

    /// <summary>
    /// How fast it goes when a trick starts and ends, in m/s. The ride slows down (or speeds up) to it just before.
    /// In a turn, the unicycle always leans as if it rode at this speed.
    /// </summary>
    [Export(PropertyHint.Range, "0.5,5,0.1")]
    public float TrickSpeed { get; set; } = 1.6f;

    /// <summary>1 = the lean a real rider needs at TrickSpeed. More is cartoonish, 0 stays upright.</summary>
    [Export(PropertyHint.Range, "0,3,0.1")]
    public float LeanAmount { get; set; } = 2f;

    /// <summary>How far the frame tips forward while rolling, in degrees per m/s of TrickSpeed.</summary>
    [Export(PropertyHint.Range, "0,15,0.5")]
    public float ForwardLean { get; set; } = 6f;

    /// <summary>The same at RaceSpeed, in degrees.</summary>
    [Export(PropertyHint.Range, "0,45,0.5")]
    public float RaceLean { get; set; } = 28f;

    /// <summary>Meters to stop before a trick on the spot (all but idle, dizzy and hard brake), and to get back to speed after.</summary>
    [Export(PropertyHint.Range, "0.1,1,0.05")]
    public float BrakeDistance { get; set; } = 0.35f;

    [ExportGroup("Idle")]

    /// <summary>How far the cranks turn forward of the center, in degrees. They turn a bit less backward.</summary>
    [Export(PropertyHint.Range, "20,120,1")]
    public float IdleCrankTurn { get; set; } = 90f;

    /// <summary>How far the frame tips back when the wheel is all the way forward, in degrees.</summary>
    [Export(PropertyHint.Range, "0,30,0.5")]
    public float IdleLean { get; set; } = 15f;

    /// <summary>How far the frame tips forward at the center, in degrees.</summary>
    [Export(PropertyHint.Range, "0,15,0.5")]
    public float IdlePitch { get; set; } = 6f;

    /// <summary>How many times the wheel goes forward, then backward.</summary>
    [Export(PropertyHint.Range, "1,10")]
    public int IdleRoundTrips { get; set; } = 3;

    /// <summary>Seconds from one end to the other.</summary>
    [Export(PropertyHint.Range, "0.3,2,0.01")]
    public float IdleSwingTime { get; set; } = 0.74f;

    [ExportGroup("Hop")]

    /// <summary>Height of the first two hops, in meters.</summary>
    [Export(PropertyHint.Range, "0.05,0.5,0.01")]
    public float HopSmallHeight { get; set; } = 0.18f;

    /// <summary>Height of the last hop, in meters.</summary>
    [Export(PropertyHint.Range, "0.1,2,0.01")]
    public float HopBigHeight { get; set; } = 0.57f;

    /// <summary>How much the wheel and frame squish and stretch, also when excited: 0 = not at all, more than 1 = exaggerated.</summary>
    [Export(PropertyHint.Range, "0,2,0.05")]
    public float HopSquash { get; set; } = 1f;

    /// <summary>How far the frame tips forward while hopping, in degrees: 0 = upright.</summary>
    [Export(PropertyHint.Range, "0,15,0.5")]
    public float HopPitch { get; set; } = 0f;

    private const double _gravity = 9.81;
    private const double _acceleration = 2;   // m/s², between the speed of the ride and the speed of the tricks
    private const double _maxTurnLean = Math.PI / 4;   // some turns are tight after a hard brake

    private readonly Trail _path = new();
    private readonly StarRing _stars = new() { Name = "Stars" };
    private readonly QuestionMarks _questions = new() { Name = "Questions" };
    private readonly SkidMarks _skidMarks = new() { Name = "SkidMarks" };
    private Unicycle? _unicycle;    // null until _Ready
    private double _speed;          // m/s, while riding
    private bool _racing;
    private Key _requested;         // key of the trick waiting for the cranks, or None
    private Trick? _trick;          // null while riding
    private double _trickTime;      // seconds since it started
    private TrickPose _trickPose;

    private Unicycle Unicycle => _unicycle.Require();

    /// <summary>How far the frame is tipped at the speed of the tricks, and up to Speed.</summary>
    private double RidingPitch => Mathf.DegToRad(ForwardLean * TrickSpeed);

    /// <summary>How far the frame is tipped right now, while riding: more and more from Speed to RaceSpeed.</summary>
    private double CurrentPitch => RaceSpeed > Speed
        ? Mathf.Lerp(RidingPitch, Mathf.DegToRad(RaceLean), Mathf.SmoothStep(Speed, RaceSpeed, _speed))
        : RidingPitch;

    /// <summary>
    /// How far it leans in the turn it is in. Balanced (LeanAmount = 1): gravity and centrifugal force line up with the frame.
    /// </summary>
    private double TurnLean => Math.Clamp(
        LeanAmount * Math.Atan(TrickSpeed * TrickSpeed * _path.Curvature / _gravity), -_maxTurnLean, _maxTurnLean);

    public override void _Ready()
    {
        _unicycle = GetNode<Unicycle>("Unicycle");
        AddChild(_stars);
        AddChild(_questions);
        AddChild(_skidMarks);
        _speed = Speed;
        Ride(0);
        Unicycle.Pose(0);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        if (key.Keycode == Key.R)
        {
            _racing = !_racing;   // during a trick, it shows once the ride resumes
        }
        // Ignored during a trick. While waiting for the cranks, the last key wins.
        else if (_trick == null && key.Keycode is Key.I or Key.H or Key.S or Key.E or Key.P or Key.D or Key.B)
        {
            _requested = key.Keycode;
        }
    }

    public override void _Process(double delta)
    {
        // Riding and tricks hand over in the middle of a frame: each one gets its share of the time.
        double left = delta;
        if (_trick == null)
        {
            left = Ride(left);
        }

        if (_trick != null)
        {
            left = Perform(left);
        }

        if (left > 0)
        {
            Ride(left);
        }

        Unicycle.Pose(delta);
        TrickPose shown = _trick == null ? default : _trickPose;
        _stars.Pose(shown.Stars, Unicycle.Head);
        _questions.Pose(shown.Questions, Unicycle.Head);
        _skidMarks.Fade(delta);
    }

    /// <summary>Follow the path. Returns the seconds left if a trick starts before the end.</summary>
    private double Ride(double seconds)
    {
        // Dizzy crashes without warning, and a hard brake is sudden too: they don't slow down first.
        bool atOnce = _requested is Key.D or Key.B;
        double target = _requested != Key.None && !atOnce ? TrickSpeed : _racing ? RaceSpeed : Speed;
        bool ready = _speed == target;
        double change = Math.Min(Math.Abs(target - _speed) / _acceleration, seconds);   // in seconds
        double newSpeed = Mathf.MoveToward(_speed, target, _acceleration * seconds);
        double distance = (_speed + newSpeed) / 2 * change + newSpeed * (seconds - change);
        _speed = newSpeed;

        double left = 0;
        if (atOnce || (_requested != Key.None && ready))
        {
            // Idling is centered on vertical cranks, one pedal at the bottom.
            // Dizzy and hard brake start right away, in any position.
            // The other tricks need them horizontal, once the unicycle has stopped.
            double toStart = _requested switch
            {
                Key.I => DistanceToCrank(0),
                Key.D or Key.B => 0,
                _ => DistanceToCrank(Math.PI / 2, BrakeDistance),
            };
            if (toStart <= distance)
            {
                left = toStart == 0 ? seconds : seconds - toStart / _speed;
                distance = toStart;
                Start(NewTrick(_requested));
            }
        }

        _path.Size = Size;
        _path.Advance(distance);
        Unicycle.Roll(distance);
        Place(new TrickPose(CurrentPitch, Riding: 1));
        return left;
    }

    private void Start(Trick trick)
    {
        _requested = Key.None;
        _trick = trick;
        _trickTime = 0;
        _trickPose = default;
        if (trick is HardBrake brake)
        {
            _skidMarks.Begin(_path.Position, _path.Heading);
            _path.Skid(brake.SkidDistance);
        }
    }

    private Trick NewTrick(Key key) => key switch
    {
        Key.I => NewIdle(),
        Key.S => new Sad(TrickSpeed, RidingPitch, BrakeDistance),
        Key.E => new Excited(TrickSpeed, RidingPitch, BrakeDistance, HopSquash),
        Key.P => new Puzzled(TrickSpeed, RidingPitch, BrakeDistance),
        Key.D => new Dizzy(TrickSpeed, RidingPitch, CurrentPitch),
        Key.B => new HardBrake(_speed, CurrentPitch, TurnLean, TrickSpeed, RidingPitch, BrakeDistance),
        _ => NewHop(),
    };

    private Idle NewIdle() => new(TrickSpeed, RidingPitch,
        travel: Mathf.DegToRad(IdleCrankTurn) * Unicycle.WheelR,
        lean: Mathf.DegToRad(IdleLean), pitch: Mathf.DegToRad(IdlePitch),
        IdleRoundTrips, IdleSwingTime);

    private Hop NewHop() => new(TrickSpeed, RidingPitch, BrakeDistance, Mathf.DegToRad(HopPitch),
        HopSmallHeight, HopBigHeight, HopSquash);

    /// <summary>Continue the trick. Returns the seconds left once it is over.</summary>
    private double Perform(double seconds)
    {
        _trickTime += seconds;
        TrickPose pose = _trick.Require().At(_trickTime);
        double travel = pose.Travel - _trickPose.Travel;
        double ahead = travel + pose.Offset - _trickPose.Offset - (pose.Skid - _trickPose.Skid);
        // Away from the path, a turn is longer on the outside and shorter on the inside.
        _path.Advance(travel / (1 - _path.Curvature * pose.Swerve));
        Unicycle.Roll(Math.CopySign(double.Hypot(ahead, pose.Swerve - _trickPose.Swerve), ahead));
        if (pose.Skid > _trickPose.Skid)
        {
            _skidMarks.Grow(pose.Skid);
        }
        _trickPose = pose;
        Place(pose);

        double left = _trickTime - _trick.Duration;
        if (left < 0)
        {
            return 0;
        }

        _trick = null;
        _speed = TrickSpeed;
        return left;
    }

    /// <summary>
    /// Meters to roll until a crank, left or right, is "early" meters away from pointing this way
    /// (radians forward of straight down).
    /// </summary>
    private double DistanceToCrank(double angle, double early = 0)
    {
        // Rolling forward makes the angle decrease, and the two cranks are half a turn apart.
        double turn = (Unicycle.CrankAngle - angle - early / Unicycle.WheelR) % Math.PI;
        return (turn < 0 ? turn + Math.PI : turn) * Unicycle.WheelR;
    }

    /// <summary>Put the unicycle in this pose, at its place on the path.</summary>
    private void Place(TrickPose pose)
    {
        double lean = pose.Riding * TurnLean + pose.Lean;

        // The unicycle's origin is where the tire touches the ground, so leaning pivots around that
        // point. The tire is round: without raising it a little, its side would sink into the ground.
        double rise = Unicycle.TireR * (1 - Math.Cos(lean));

        double heading = _path.Heading;
        Vector3 forward = new(-(float)Math.Sin(heading), 0, -(float)Math.Cos(heading));
        Vector3 left = new(forward.Z, 0, -forward.X);
        Unicycle.Position = _path.Position + forward * (float)(pose.Offset + pose.Spot.Ahead) + left * (float)(pose.Spot.Side + pose.Swerve)
            + Vector3.Up * (float)(rise + pose.Lift);
        Unicycle.Rotation = new Vector3(0, (float)(heading + pose.Spot.Turn), (float)lean);
        Unicycle.Pitch = pose.Pitch;
        Unicycle.Stretch = pose.Stretch;
        Unicycle.Saddle = pose.Saddle;
    }
}
