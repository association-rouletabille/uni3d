using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Godot;

namespace Uni3D;

/// <summary>
/// Films one trick from three angles at once: a title, then the unicycle rides in, does the trick and rides out.
/// Run by film.ps1, see docs/video.md. Arguments: pass, key, name, notes file, then for a preview: folder, seconds.
///
/// Each trick needs these passes, in this order. The first two leave notes for the next ones:
/// "rehearse" finds where the trick happens, to center it.
/// "measure" checks that it fits in every view, and finds when the unicycle comes in.
/// "film" and "preview" play the real thing.
/// </summary>
public partial class Video : Node
{
    /// <summary>One of the areas of the screen. The unicycle rides along +X, and does its trick around X = 0.</summary>
    /// <param name="Name">Only for messages.</param>
    /// <param name="Place">In pixels.</param>
    /// <param name="From">Where the camera is, in meters.</param>
    /// <param name="Target">What is in the center of the view.</param>
    /// <param name="Fov">The zoom: height of the view, in degrees. Smaller = closer.</param>
    private sealed record View(string Name, Rect2I Place, Vector3 From, Vector3 Target, float Fov)
    {
        /// <summary>Half the height of the view, one meter away from the camera.</summary>
        public float HalfHeight => Mathf.Tan(Mathf.DegToRad(Fov / 2));

        public float HalfWidth => HalfHeight * Place.Size.X / Place.Size.Y;
    }

    /// <summary>
    /// What a view shows: its own copy of the main scene, so that it can have its own light. The copies are always in
    /// the same position. In the game too, the question marks face the camera of the viewport they are in.
    /// </summary>
    private sealed record Stage(View View, SubViewport Viewport, Rider Rider, Unicycle Unicycle)
    {
        public Transform3D ToCamera { get; } = CameraOf(View).AffineInverse();

        public List<Part> Parts { get; } = [];

        /// <summary>Everything that the trick covered so far, see <see cref="Bounds"/>.</summary>
        public Rect2? Covered { get; set; }
    }

    /// <summary>A part of a model, and some of its points.</summary>
    private sealed record Part(Node3D Node, bool IsUnicycle, Vector3[] Points);

    private const int _width = 1920, _height = 1080;
    private const int _line = 4;               // black lines between the views, in pixels
    private const int _halfWidth = (_width - _line) / 2, _halfHeight = (_height - _line) / 2;

    // The same for all tricks, on purpose: the unicycle must not change size from one to the next.
    private static readonly View[] _views =
    [
        new("top left", new(0, 0, _halfWidth, _halfHeight), new(25, 3, 0), new(0, 0.771f, 0), Fov: 5.1f),
        new("top right", new(_halfWidth + _line, 0, _halfWidth, _halfHeight), new(12.73f, 3, 12.73f), new(0, 0.79f, 0), Fov: 6.9f),
        new("bottom", new(0, _halfHeight + _line, _width, _halfHeight), new(0, 2.9f, 10.5f), new(0, 0.906f, 0), Fov: 10.3f),
    ];

    private const int _fadeView = 1;           // the scene fades in and out as the unicycle enters and leaves this view
    private const double _titleTime = 1.5;     // seconds
    private const int _titleSize = 160;        // font size
    private const float _rideIn = 3.4f;        // meters before pressing the key: enough to start outside the fade view
    private const double _warmUp = 0.1;        // seconds before riding: Godot needs a few frames to build the models
    private const double _tooLong = 60;        // seconds, something went wrong

    private static readonly FieldInfo _currentTrick = typeof(Rider).GetField("_trick", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new MissingFieldException("Rider._trick was renamed: update Video.cs");

    private readonly List<Stage> _stages = [];  // in the order of the views
    private string _pass = "", _notes = "", _folder = "";
    private Key _key;
    private double _every;                     // seconds between the pictures of a preview
    private int _pictures;

    private readonly ColorRect _black = new() { Color = Colors.Black, Size = new Vector2(_width, _height) };
    private readonly Label _title = new()
    {
        Size = new Vector2(_width, _height),
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,
    };

    private double _time, _rideTime;           // now, and when it starts riding
    private double _middle;                    // meters from the start to the middle of the trick
    private double _enterTime = -1;            // seconds from the start until it enters the fade view
    private bool _pressed, _performed;
    private float _min = float.MaxValue, _max = float.MinValue;   // where the trick happens

    private bool Performing => _currentTrick.GetValue(_stages[0].Rider) != null;

    public override void _Ready()
    {
        string[] args = OS.GetCmdlineUserArgs();
        _pass = args[0];
        _key = Enum.Parse<Key>(args[1]);
        _notes = args[3];
        _rideTime = _warmUp;
        if (_pass != "rehearse")
        {
            double[] notes = File.ReadAllLines(_notes).Select(line => double.Parse(line, CultureInfo.InvariantCulture)).ToArray();
            _middle = notes[0];
            if (_pass != "measure")
            {
                _rideTime = _titleTime - notes[1];   // it comes in right after the title
            }
        }
        if (_pass == "preview")
        {
            _folder = args[4];
            _every = double.Parse(args[5], CultureInfo.InvariantCulture);
        }

        ProcessPriority = 10;   // after the unicycle has moved
        foreach (Node autoload in GetTree().Root.GetChildren().Where(node => node != this))
        {
            autoload.QueueFree();
        }
        AddViews();
        AddTitle(args[2]);
    }

    // ------------------------------------------------------------------ setup

    private void AddViews()
    {
        CanvasLayer layer = new();
        AddChild(layer);
        layer.AddChild(new ColorRect { Color = Colors.Black, Size = new Vector2(_width, _height) });   // seen between the views
        foreach (View view in _views)
        {
            SubViewport viewport = new()
            {
                Size = view.Place.Size,
                OwnWorld3D = true,
                Msaa3D = Viewport.Msaa.Msaa4X,
                RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
                GuiDisableInput = true,   // someone may be typing
            };
            SubViewportContainer container = new() { Position = view.Place.Position, Size = view.Place.Size };
            container.AddChild(viewport);
            layer.AddChild(container);
            viewport.AddChild(new Camera3D { Fov = view.Fov, Transform = CameraOf(view), Current = true });
            _stages.Add(AddStage(view, viewport));
        }
    }

    /// <summary>The main scene, without its camera nor any panel, on a huge ground and with a straight path.</summary>
    private Stage AddStage(View view, SubViewport viewport)
    {
        Node main = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate();
        foreach (Node node in main.GetChildren().Where(node => node is Camera3D or CanvasLayer or Control))
        {
            node.Free();
        }
        main.GetNode<CsgBox3D>("Ground").Size = new Vector3(200, 0.2f, 200);

        // In the game, the camera looks towards -Z with the sun behind it. Turn the sun with the camera, so that the
        // light and shadows look the same in all views.
        DirectionalLight3D sun = main.GetNode<DirectionalLight3D>("Sun");
        sun.Basis = new Basis(Vector3.Up, Mathf.Atan2(view.From.X, view.From.Z)) * sun.Basis;
        sun.DirectionalShadowMaxDistance = 65;   // the cameras are far away

        Rider rider = main.GetNode<Rider>("Rider");
        rider.Size = 100000;   // a figure eight so big that its start is a straight line
        viewport.AddChild(main);

        Unicycle unicycle = rider.GetNode<Unicycle>("Unicycle");
        rider.Rotation = new Vector3(0, Mathf.DegToRad(-225), 0);   // it starts towards +X
        rider.Position += new Vector3(-(float)_middle, 0, 0) - unicycle.GlobalPosition with { Y = 0 };
        rider.ProcessMode = ProcessModeEnum.Disabled;
        return new Stage(view, viewport, rider, unicycle);
    }

    private void AddTitle(string name)
    {
        CanvasLayer layer = new() { Layer = 5 };
        AddChild(layer);
        _title.Text = name;
        _title.AddThemeColorOverride("font_color", Colors.White);
        _title.AddThemeFontSizeOverride("font_size", _titleSize);
        layer.AddChild(_black);
        layer.AddChild(_title);
    }

    private static Transform3D CameraOf(View view) => new Transform3D(Basis.Identity, view.From).LookingAt(view.Target, Vector3.Up);

    // ------------------------------------------------------------------ action

    public override void _Process(double delta)
    {
        if (_pass == "preview" && _time >= 0.05 + _pictures * _every)
        {
            // The last picture drawn, so one frame late.
            GetViewport().GetTexture().GetImage().SaveJpg($"{_folder}/{_pictures++:0000}.jpg", 0.95f);
        }

        _time += delta;
        if (_time > _tooLong)
        {
            GD.PrintErr("The trick never starts or never ends");
            GetTree().Quit(1);
            return;
        }
        if (_stages[0].Rider.ProcessMode == ProcessModeEnum.Disabled)
        {
            if (_time >= _rideTime - 1e-6)
            {
                foreach (Stage stage in _stages)
                {
                    FindParts(stage);
                    stage.Rider.ProcessMode = ProcessModeEnum.Inherit;
                }
            }
            return;
        }

        float x = _stages[0].Unicycle.GlobalPosition.X;
        if (!_pressed && x + _middle >= _rideIn)
        {
            _pressed = true;
            foreach (Stage stage in _stages)
            {
                stage.Viewport.GuiDisableInput = false;
                stage.Viewport.PushInput(new InputEventKey { Keycode = _key, Pressed = true });
                stage.Viewport.GuiDisableInput = true;
            }
        }
        if (Performing)
        {
            _performed = true;
            _min = Math.Min(_min, x);
            _max = Math.Max(_max, x);
        }

        switch (_pass)
        {
            case "rehearse":
                if (_performed && !Performing)
                {
                    TakeNotes((_min + _max) / 2);
                    GetTree().Quit();
                }
                break;

            case "measure":
                Measure();
                break;

            default:
                float shown = ShownInFadeView();
                _title.Visible = shown == 0 && !_performed;
                _black.Color = new Color(0, 0, 0, 1 - Mathf.SmoothStep(0, 1, shown));
                if (_performed && !Performing && shown == 0)
                {
                    GetTree().Quit();
                }
                break;
        }
    }

    private void Measure()
    {
        float shown = ShownInFadeView();
        if (_enterTime < 0 && shown > 0)
        {
            _enterTime = _time - _rideTime;
        }
        if (Performing)
        {
            foreach (Stage stage in _stages)
            {
                Rect2 now = Bounds(stage, onlyUnicycle: false);
                stage.Covered = stage.Covered?.Merge(now) ?? now;
            }
        }
        if (!_performed || Performing || shown > 0)
        {
            return;
        }

        TakeNotes(_middle, _enterTime);
        foreach (Stage stage in _stages)
        {
            // Room left on each side, in % of the height of the view. Less than 0 = cut off.
            View view = stage.View;
            Rect2 seen = stage.Covered.Require();
            float[] room =
            [
                view.HalfWidth + seen.Position.X, view.HalfWidth - seen.End.X,     // left, right
                view.HalfHeight - seen.End.Y, view.HalfHeight + seen.Position.Y,   // top, bottom
            ];
            GD.Print($"room;{view.Name};" + string.Join(';', room.Select(side =>
                (side / view.HalfHeight * 50).ToString("0.0", CultureInfo.InvariantCulture))));
        }
        GetTree().Quit();
    }

    private void TakeNotes(params double[] notes) =>
        File.WriteAllLines(_notes, notes.Select(note => note.ToString("R", CultureInfo.InvariantCulture)));

    // ------------------------------------------------------------------ what the cameras see

    private static void FindParts(Stage stage)
    {
        foreach (Node node in stage.Rider.FindChildren("*", "CSGCombiner3D", recursive: true, owned: false))
        {
            if (node is CsgCombiner3D csg && csg.IsRootShape())
            {
                // Some of the points are enough to know how far a part goes.
                Vector3[] points = csg.BakeStaticMesh().GetFaces().Distinct().Where((_, i) => i % 5 == 0).ToArray();
                stage.Parts.Add(new Part(csg, stage.Unicycle.IsAncestorOf(csg), points));
            }
        }
        if (stage.Parts.Sum(part => part.Points.Length) == 0)
        {
            throw new InvalidOperationException("The models aren't built yet");
        }
    }

    /// <summary>Rectangle around what is visible, seen from this camera: X to the right, Y up, for something one meter away.</summary>
    private static Rect2 Bounds(Stage stage, bool onlyUnicycle)
    {
        Vector2 min = Vector2.Inf, max = -Vector2.Inf;
        foreach ((Node3D node, bool isUnicycle, Vector3[] points) in stage.Parts)
        {
            if (!node.IsVisibleInTree() || (onlyUnicycle && !isUnicycle))
            {
                continue;
            }
            Transform3D toCamera = stage.ToCamera * node.GlobalTransform;
            foreach (Vector3 point in points)
            {
                Vector3 p = toCamera * point;
                Vector2 seen = new(p.X / -p.Z, p.Y / -p.Z);
                min = min.Min(seen);
                max = max.Max(seen);
            }
        }
        return new Rect2(min, max - min);
    }

    /// <summary>How much of the unicycle's width is inside the fade view: 0 = still or again outside, 1 = all of it.</summary>
    private float ShownInFadeView()
    {
        Rect2 bounds = Bounds(_stages[_fadeView], onlyUnicycle: true);
        float half = _views[_fadeView].HalfWidth;
        return Math.Clamp(Math.Min(bounds.End.X + half, half - bounds.Position.X) / bounds.Size.X, 0, 1);
    }
}
