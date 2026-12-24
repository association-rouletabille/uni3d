using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Uni3D.Modeling;

namespace Uni3D;

/// <summary>
/// Starts the game: opens <see cref="Scene"/> with the models saved by a previous launch. If some are missing,
/// shows a screen while it builds them, a few parts at a time to keep the progress bar moving.
/// </summary>
public partial class Loading : CanvasLayer
{
    /// <summary>Small parts are built together until they reach this share of the work: each frame costs time too.</summary>
    private const double _minShare = 0.04;

    [Export(PropertyHint.File, "*.tscn")]
    public string Scene { get; set; } = "";

    public override async void _Ready()
    {
        try
        {
            await Open();
        }
        catch (Exception e)
        {
            // Godot would only log it, and leave this screen up forever.
            OS.Crash($"The game can't start. {e}");
        }
    }

    private async Task Open()
    {
        Hide();
        SceneTree tree = GetTree();
        await NextFrame();   // nothing can be added next to this node before

        MeshCache.Open();
        Node scene = GD.Load<PackedScene>(Scene).Instantiate();
        ProcessModeEnum processMode = scene.ProcessMode;
        scene.ProcessMode = ProcessModeEnum.Disabled;   // the ride starts once everything is built
        IReadOnlyList<BuildStep> steps = ShapeModel.Postpone(() => tree.Root.AddChild(scene));
        if (steps.Count > 0)
        {
            await Build(steps);
        }

        scene.ProcessMode = processMode;
        tree.CurrentScene = scene;
        QueueFree();
    }

    private async Task Build(IReadOnlyList<BuildStep> steps)
    {
        ProgressBar bar = GetNode<ProgressBar>("%Bar");
        Label counter = GetNode<Label>("%Counter");
        double total = steps.Sum(step => step.Weight), weight = 0;
        int built = 0;

        counter.Text = $"0/{steps.Count}";
        Show();
        await NextFrame();   // building blocks the game, so make sure this screen shows first

        MeshCache.BeginSaving();
        List<BuildStep> batch = [];
        foreach (BuildStep step in steps)
        {
            step.Start();
            batch.Add(step);
            weight += step.Weight;
            built++;
            if (weight / total - bar.Value < _minShare && built < steps.Count)
            {
                continue;
            }

            // Not too early: Godot computes the geometry at the end of the frame, then draws this screen.
            bar.Value = weight / total;
            counter.Text = $"{built}/{steps.Count}";
            await NextFrame();
            batch.ForEach(done => done.Finish());
            batch.Clear();
        }
        MeshCache.EndSaving();
    }

    private SignalAwaiter NextFrame() => ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
}
