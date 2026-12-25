# Architecture

How the project is organized, how its main parts work, and why.

Principle: **everything is text.** Objects, scenes, materials and music should be text files that diff cleanly
in git and, ideally, that a human can read and edit (like a POV-Ray scene).

## Layout

```
uni3d/
├── .github/               GitHub build workflow and Dependabot updates
├── build.ps1              exports the game to build/
├── Directory.Packages.props  versions of the NuGet packages
├── docs/                  this file, and the material the unicycle is based on
├── tests/                 unit tests, which run without Godot
├── video/                 films all the tricks, see [video.md](video.md)
└── game/                  Godot project (res://)
    ├── project.godot
    ├── Uni3D.csproj, .sln  C# project (the .sln is required to export)
    ├── export_presets.cfg Windows, Linux and macOS export settings
    ├── modeling/          OpenSCAD-style C# modeling library (Scad, Shape, ShapeModel, MeshCache)
    ├── scenes/            .tscn scenes, with their scripts alongside
    │   ├── main.tscn      main scene, opened by ui/loading.tscn once its models are built
    │   ├── ui/            loading screen (entry scene), and 2D overlays (build version and FPS in every scene,
    │   │                  commands in the main one)
    │   └── unicycle/      the main character: its model, ride and tricks
    ├── scripts/           shared scripts and autoloads
    ├── shaders/           procedural texture shaders (skid marks); later, toon shading and outlines
    ├── materials/         (empty for now) .tres materials and procedural texture resources
    └── audio/             (empty for now) FM synth and procedural music code
```

## Models

A model is a C# class that inherits from `ShapeModel` and describes its shapes, OpenSCAD style: Z up, meters.
`Unicycle.cs` is the main example.

1. The functions of `Scad` (`Cube`, `Sphere`, `Loft`, `Union`...) return a `Shape`: only a description.
   `a + b` is a union, `a - b` a difference and `a & b` an intersection.
2. `ShapeModel` turns each `Part` of the model into Godot CSG nodes, and converts to Godot's axes (Y up).
   These nodes are generated: they are never saved into `.tscn` files.
3. Godot computes the triangles.

Models are `[Tool]` scripts, so they also show in the editor. After recompiling, press their **Rebuild** button.

Computing the triangles is slow, but drawing them isn't. So each part that moves is a separate `Part`:
moving it costs nothing, while moving a shape inside a part would compute that part again at each frame.

## Mesh cache

Building all the models takes more than a second, so the game only does it once:

- The entry scene, `ui/loading.tscn`, opens the main scene. It shows a progress bar only if some parts have to be built.
- `MeshCache` saves the built meshes in `user://mesh_cache` (`%APPDATA%/Godot/app_userdata/Uni3D/mesh_cache`),
  in separate folders for the editor, debug exports and release exports. The next launches load them.
- The cache is stamped with an id that the compiler derives from the C# code, and with Godot's version. If either
  changes, all the meshes are dropped and built again, so there is nothing to clean by hand.
- The stamp is written last: if the game closes while building, the next launch starts over. A missing or damaged
  mesh is built again.
- Values set in a scene don't change the stamp. Those that change a shape must be part of the mesh's name in
  `ShapeModel.Rebuild`, as `Segments` is.
- The editor and scenes started with **F6** don't use this cache.

## The unicycle

Everything is in `game/scenes/unicycle/`:

- `Unicycle.cs` is the model. It also places the parts at each frame: rolling wheel, floating pedals, saddle on springs,
  and squash and stretch that keeps the volume of the wheel and frame.
- `Rider.cs` rides it around a figure eight (`FigureEight.cs`) and starts the tricks when the cranks are in the
  right position. The R key switches between riding and racing: faster, and leaning more forward.
- `Trail.cs` is what it follows: the figure eight or, after a hard brake, the way back to it (`Detour.cs`). It tries many
  curves and keeps the one that is short without sharp turns. All the tricks also work on the way back.
- Each trick is a `Trick`: a curve that gives a pose at any time. `StandingTrick` is for those done on the spot, between
  a stop and a start, and `JumpTrack` writes a series of jumps. The saddle acts as the head (`SaddlePose`).

| Key | Trick | |
|---|---|---|
| I | `Idle.cs` | rocks back and forth on vertical cranks, flowing into and out of the ride |
| H | `Hop.cs` | two small hops, then a big one, on horizontal cranks |
| S | `Sad.cs` | slumps and shakes its head |
| E | `Excited.cs` | bounces around like a puppy |
| P | `Puzzled.cs` | leans back and cocks its head, under a fan of question marks (`QuestionMarks.cs`) |
| D | `Dizzy.cs` | stops dead, then zigzags under a ring of stars that pop out of white bubbles (`StarRing.cs`) |
| B | `HardBrake.cs` | locks the wheel and skids straight ahead, further when faster, leaving marks that fade away (`SkidMarks.cs`), then rides back to the figure eight |

The real unicycle it is based on, with its dimensions and sources, is in [notes.md](../notes.md#references).

## Decisions

Newest first, dated YYYY-MM-DD.

| Date | Decision | Why |
|---|---|---|
| 2026-12-24 | Models are built at the first launch and [cached on disk](#mesh-cache) | Later launches are faster, with no generated file in the repo and no build step |
| 2026-12-23 | No large binary files in the repo, 3D models included | Models are C# code, textures and audio are procedural |
| 2026-12-23 | Only the wheel and frame squash; the saddle and pedals keep their shape and follow | Contrast between rubbery and solid; they float, so no joint gives it away |
| 2026-12-23 | Tricks are written curves (from the 2D animations of rouletabille.fr), only the saddle is on springs: soft when the frame tips (1.8 Hz), stiff for hops (9 Hz) | Exact timing, crank position and joins with the ride |
| 2026-12-21 | **Trying:** C# models with an OpenSCAD-style API (`game/modeling/`), Godot CSG nodes compute the booleans ([alternatives](#text-based-modeling-the-alternatives)) | Text-only, readable, no parser; smooth SDF blends to add later |
| 2026-12-21 | Godot 4.8 .NET build, .NET 10 (GodotSharp 4.8 requires net10.0) | C# for modeling and synth DSP (generating audio per sample can be heavy in GDScript) |
| 2026-12-21 | Godot 4.4+, Jolt Physics, Forward+ | Stable 3D physics; Jolt is built in since 4.4 |
| 2026-12-21 | All textures procedural, all audio synthesized | Project identity; tiny repo |
| 2026-12-21 | Audio renders ignored | Music is generated, never stored |
| 2026-12-21 | Collision shapes stay rigid; only visuals deform | Scaling physics bodies breaks the simulation |

## Text-based modeling: the alternatives

Written before choosing C# with Godot's CSG nodes. Kept for when that choice is questioned, or for smooth shapes (SDF).

Goal: describe shapes as readable text (primitives + CSG / SDF), not exported meshes.
Constraint: **no custom parser to maintain.** An existing language or format does the parsing.

### Code as the description language (chosen)

The model *is* a script. We maintain only a small library of building functions
(`sphere`, `torus`, `union`, `move`…), not a grammar. Variables, loops and macros
come for free, like POV-Ray's `#declare` / `#while`. A `[Tool]` / `@tool` script
rebuilds the mesh in the editor. Collision shapes are declared in the same file.

**C#** (chosen; needs the Godot .NET build + .NET SDK)

- ➕ Operator overloading for CSG, fluent chains, strong typing + IDE support
- ➕ ~10–50× faster than GDScript for SDF meshing; same language as the FM synth DSP
- ➕ Model library usable outside Godot (unit tests, CLI)
- ➖ Compile step before the editor updates; C# tool-script reload is occasionally flaky (editor restart)
- ➖ No web export in Godot 4; whole team needs the .NET build
- The library takes `double` parameters so models don't need `0.4f` suffixes

**GDScript**

```gdscript
@tool
extends ShapeModel

func build():
	return smooth_union(0.05, [
		torus(0.40, 0.06).rotate_y(90),
		cylinder(0.05, 0.08).rotate_z(90),
		capsule(0.03, 0.90).move(0, 0.45, 0),
		ellipsoid(0.12, 0.04, 0.20).move(0, 0.95, 0),
	])
```

- ➕ Updates live as soon as the file is saved, no extra tooling, web export OK
- ➖ No operator overloading; slow for SDF meshing

Switching the Godot build later is easy, rewriting the model library isn't.

### Other options without a parser

| Approach | How | Pros | Cons |
|---|---|---|---|
| **Custom resources (`.tres`)** | `class_name ShapeSphere extends Resource` with `@export` vars; Godot serializes | Zero parsing code, Inspector editing | Generated IDs / `ExtResource` refs; no loops or expressions |
| **`ConfigFile` / `JSON`** | INI-style data read by Godot's built-in classes (`Vector3(…)` understood) | Simple, readable | Static data only, no reuse |
| **Godot CSG nodes** | `CSGSphere3D`, `CSGTorus3D`… nested with union / subtract / intersect in `.tscn` | Built in, live editing, auto collision | Transform matrices aren't very readable; slow while changing; bake when finished |
| **OpenSCAD** | External POV-like CSG language → OBJ | Mature, very readable | External tool + generated mesh files; no smooth blends |
| **build123d / CadQuery, fogleman/sdf, libfive** | Python / Scheme CAD and SDF libraries → STL / glTF | Mature, nothing to maintain | External toolchain + build step |

### Rendering the shapes

| Technique | Pros | Cons |
|---|---|---|
| **SDF → mesh** (marching cubes / surface nets, smooth union `smin`) | Smooth clay-like toon shapes (Rayman feel), normal mesh at runtime | Meshing cost (do once, cache) |
| **Primitive meshes + CSG** (chosen) | Simple, exact | Hard edges where parts meet |
| **SDF raymarching shader** | No triangles, perfectly smooth, morphs/squashes in the shader | Costly at large screen sizes; shadows/outlines extra work; physics doesn't see it. Keep for special effects |

Notes:
- Collision shapes are always simple primitives (sphere/cylinder/capsule),
  so they can be declared in the same text file.
- Godot's `.tscn` / `.tres` files are already text and diffable, just less readable;
  keep scenes small and prefer exported properties with readable values.
- This could make Blender unnecessary.
