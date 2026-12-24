# Uni3D — Notes

Working notes: ideas, todos, decisions, open questions.
Put newest entries at the top of each section and date decisions (YYYY-MM-DD).

---

## Vision

A 3D game that also includes portions in 2D.

Style inspiration:
- Rayman (Ubisoft)
- Donkey Kong Country Returns (Nintendo)
- Donkey Kong Bananza (Nintendo)

Principle: **everything is text.** Objects, scenes, materials and music should be
text files that diff cleanly in git and, ideally, that a human can read and edit
(like a POV-Ray scene).

---

## Potential approaches

### Text-based modeling (instead of triangle meshes)

Goal: describe shapes as readable text (primitives + CSG / SDF), not exported meshes.
Constraint: **no custom parser to maintain.** An existing language or format does the parsing.

#### Option 1 (preferred): code as the description language

The model *is* a script. We maintain only a small library of building functions
(`sphere`, `torus`, `union`, `move`…), not a grammar. Variables, loops and macros
come for free, like POV-Ray's `#declare` / `#while`. A `[Tool]` / `@tool` script
rebuilds the mesh in the editor. Collision shapes are declared in the same file.

**Variant A: C#** (needs the Godot .NET build + .NET SDK)

```csharp
[Tool]
public partial class Unicycle : ShapeModel
{
    protected override Shape Build() =>
        SmoothUnion(0.05,
            Torus(0.40, 0.06).RotateY(90),
            Cylinder(0.05, 0.08).RotateZ(90),
            Capsule(0.03, 0.90).Move(0, 0.45, 0),
            Ellipsoid(0.12, 0.04, 0.20).Move(0, 0.95, 0));
}
// CSG operators: a + b (union), a - b (difference), a & b (intersection)
```

- ➕ Operator overloading for CSG, fluent chains, strong typing + IDE support
- ➕ ~10–50× faster than GDScript for SDF meshing; same language as the FM synth DSP
- ➕ Model library usable outside Godot (unit tests, CLI)
- ➖ Compile step before the editor updates; C# tool-script reload is occasionally flaky (editor restart)
- ➖ No web export in Godot 4; whole team needs the .NET build
- Tip: library takes `double` parameters so models don't need `0.4f` suffixes

**Variant B: GDScript**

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

Choose between A and B early: switching the Godot build later is easy, rewriting the model library isn't.

#### Other no-parser options

| Approach | How | Pros | Cons |
|---|---|---|---|
| **Custom resources (`.tres`)** | `class_name ShapeSphere extends Resource` with `@export` vars; Godot serializes | Zero parsing code, Inspector editing | Generated IDs / `ExtResource` refs; no loops or expressions |
| **`ConfigFile` / `JSON`** | INI-style data read by Godot's built-in classes (`Vector3(…)` understood) | Simple, readable | Static data only, no reuse |
| **Godot CSG nodes** | `CSGSphere3D`, `CSGTorus3D`… nested with union / subtract / intersect in `.tscn` | Built in, live editing, auto collision | Transform matrices aren't very readable; slow while changing; bake when finished |
| **OpenSCAD** | External POV-like CSG language → OBJ | Mature, very readable | External tool + generated mesh files; no smooth blends |
| **build123d / CadQuery, fogleman/sdf, libfive** | Python / Scheme CAD and SDF libraries → STL / glTF | Mature, nothing to maintain | External toolchain + build step |

#### Rendering the shapes

| Technique | Pros | Cons |
|---|---|---|
| **SDF → mesh** (marching cubes / surface nets, smooth union `smin`) | Smooth clay-like toon shapes (Rayman feel), normal mesh at runtime | Meshing cost (do once, cache) |
| **Primitive meshes + CSG** | Simple, exact | Hard edges where parts meet |
| **SDF raymarching shader** | No triangles, perfectly smooth, morphs/squashes in the shader | Costly at large screen sizes; shadows/outlines extra work; physics doesn't see it. Keep for special effects |

Notes:
- Collision shapes are always simple primitives (sphere/cylinder/capsule),
  so they can be declared in the same text file.
- Godot's `.tscn` / `.tres` files are already text and diffable, just less readable;
  keep scenes small and prefer exported properties with readable values.
- This could make Blender unnecessary.

---

## TODO

### Now
- [ ] First commit of the repo layout
- [x] Open `game/project.godot` in Godot, check it imports cleanly, commit the generated `.uid` / `.import` files

### Unicycle (main character)
- [x] First unicycle model as code: `game/scenes/unicycle/Unicycle.cs`
- [x] Open in Godot 4.8 .NET and check the model renders (34 CSG nodes, 1.09 m tall, all parts in place)
- [x] Modeling library: `Loft` (smooth skin over successive rings, instead of chains of `hull()`)
- [ ] Modeling library: `Mirror`, `Hull`, 2D shapes + `LinearExtrude` / `RotateExtrude`, bake to mesh, SDF `SmoothUnion`
- [ ] Physics rig: wheel `RigidBody3D` + frame body joined with `HingeJoint3D`
- [ ] Balance / control model (lean to accelerate? pedal torque? auto-balance assist?)
- [x] Idle trick (I key): waits for vertical cranks, then flows into and out of the ride (`Rider.cs`, `Idle.cs`)
- [x] Hop trick (H key): brakes to stop on horizontal cranks, two small hops, a big one (`Hop.cs`)
- [x] Moods, on the spot like the hop: sad (S key, `Sad.cs`), excited (E key, `Excited.cs`), puzzled (P key, `Puzzled.cs`). The saddle acts as the head (`SaddlePose`)
- [x] Squash & stretch of the wheel and frame, volume preserving (`Unicycle.Stretch`), written as curves in the hop
- [ ] Camera follow

### Look (procedural only)
- [ ] Toon shader: `light()` with a `GradientTexture1D` light ramp
- [ ] Outline: inverted-hull next pass (or screen-space edges)
- [ ] First procedural patterns: ground, wheel tire, seat

### Audio (procedural / FM)
- [ ] FM synth voice on `AudioStreamGenerator` (carrier + modulator, ADSR)
- [ ] Sequencer / pattern format for music
- [ ] Procedural SFX: wheel rolling, bounce, crash, squeak

### Later
- [ ] Level / world concept
- [ ] Game goal and loop
- [ ] Export presets (Windows first)

---

## Ideas & thoughts

- Squash amount could also drive the sound (pitch bend or FM index on impacts).
- The wheel's rotation speed could set the music tempo or filter.

---

## Decisions

| Date | Decision | Why |
|---|---|---|
| 2026-12-23 | No large binary files in the repo, 3D models included | Models are C# code, textures and audio are procedural |
| 2026-12-23 | Only the wheel and frame squash; the saddle and pedals keep their shape and follow | Contrast between rubbery and solid; they float, so no joint gives it away |
| 2026-12-23 | Tricks are written curves (from the 2D animations of rouletabille.fr), only the saddle is on springs: soft when the frame tips (1.8 Hz), stiff for hops (9 Hz) | Exact timing, crank position and joins with the ride |
| 2026-12-21 | **Trying:** C# models with an OpenSCAD-style API (`game/modeling/`), Godot CSG nodes compute the booleans | Text-only, readable, no parser; smooth SDF blends to add later |
| 2026-12-21 | Godot 4.8 .NET build, .NET 10 (GodotSharp 4.8 requires net10.0) | C# for modeling and synth DSP |
| 2026-12-21 | Godot 4.4+, Jolt Physics, Forward+ | Stable 3D physics; Jolt is built in since 4.4 |
| 2026-12-21 | All textures procedural, all audio synthesized | Project identity; tiny repo |
| 2026-12-21 | Audio renders ignored | Music is generated, never stored |
| 2026-12-21 | Collision shapes stay rigid; only visuals deform | Scaling physics bodies breaks the simulation |

---

## Open questions

- Scripting language: GDScript only, or C# / godot-rust for the synth DSP?
  (Audio generation per sample can be heavy in GDScript.)
  Linked to the text-modeling choice (C# vs GDScript as description language). Decide both together.
- Single-player only? Target platforms?
- Art direction: flat colors vs. patterned procedural surfaces?

---

## References

- Godot physics: https://docs.godotengine.org/en/stable/tutorials/physics/
- Godot shading language: https://docs.godotengine.org/en/stable/tutorials/shaders/
- `AudioStreamGenerator`: https://docs.godotengine.org/en/stable/classes/class_audiostreamgenerator.html

### Unicycle dimensions: QU-AX QX #rgb Disc Muni 27.5"

| Dimension | Value | Source |
|---|---|---|
| Tire | 80-584 (27.5 x 3.0") | [QU-AX product page](https://qu-ax.de/catalog/custom-QX-rgb-Disc-Muni-584-mm-275) |
| Rim | 45 mm outer width | same |
| Frame | 378 mm axle to crown, 94 mm wide at the tire, 34.9 mm seat tube | same |
| Rotor | 160 mm (180 mm optional) | same |
| Cranks | 125/145 mm dual-hole (125 mm single-hole isn't offered) | same |
| Seat post | 31.6 x 350 mm | [QU-AX seat post](https://qu-ax.de/catalog/QX-rgb-seatpost-316-mm-black) |
| Hub | 100 mm bearing spacing, 42 x 24 x 12 mm bearings, 36 holes | [unicycle.kr](https://unicycle.kr/product/qx-q-axle-unicycle-hub-100mm-36holes/1326/) (not confirmed by QU-AX) |
| Seat tube length, leg taper, crank offset, disc side | about 190 mm, 30 → 22 mm, 86 mm, inboard left | measured on the product photos |
| Tire outer diameter, saddle, pedal, crank thickness, hub flanges | 740 mm, 370 x 140 mm, 100 mm, 18 mm, 60 mm | estimates: **measure on a real one** |

The model departs from these on purpose, to look toon-ish: no spokes, cranks or seat post, so the pedals (still circling
at 125 mm) and the saddle float, a solid 190 mm disc centered on the hub, a 130 mm wide donut tire with chunky treads,
a fork made of thick tubes that end in teardrops, a wide saddle with a fat yellow bumper at the back and a thin one at the front, pedals made of two rubber blocks, and a green seat clamp and hub
with no bearings or axle. The fork, saddle and bumper come from `docs/monocycle_toon_goutte_v3.scad`.
Bumper shape: [QU-AX handles and bumpers](https://qu-ax.de/en/?p=3055),
[Kris Holm Street saddle](https://unicycle.com/kris-holm-street-saddle),
[Nimbus Stadium saddle](https://unicycle.com/nimbus-stadium-saddle-black).
