# Uni3D — Notes

Working notes: vision, todos, ideas, open questions, references.
Put newest entries at the top of each section. Decisions go to [docs/architecture.md](docs/architecture.md#decisions).

---

## Vision

A 3D game that also includes portions in 2D.

Style inspiration:
- Rayman (Ubisoft)
- Donkey Kong Country Returns (Nintendo)
- Donkey Kong Bananza (Nintendo)

---

## TODO

### Unicycle (main character)
- [ ] Modeling library: `Mirror`, `Hull`, 2D shapes + `RotateExtrude`, SDF `SmoothUnion`
- [ ] Physics rig: wheel `RigidBody3D` + frame body joined with `HingeJoint3D`
- [ ] Balance / control model (lean to accelerate? pedal torque? auto-balance assist?)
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

---

## Ideas & thoughts

- Start tricks without waiting for the cranks: a quick low hop with a partial crank flip that lands them where the trick
  needs them. Today the ride slows down first (0.3 s, 1 s when racing), then rolls until the cranks line up (up to half a turn, 0.7 s).
  - Half a turn is the most it ever has to flip, as the two cranks are interchangeable. Skip the hop when they are nearly
    lined up already.
  - Aim for the crank angle at landing, minus what the wheel still turns while braking. Slow down during the hop too.
  - The wheel has to spin in the air independently of the distance covered, which `Unicycle.Roll` ties together.
  - Unlike a hop on request (below), it has to work from any crank angle, even vertical: keep it low, and cartoonish.
  - Dizzy and the hard brake don't need it: they already start anywhere.
  - The hop trick already opens with two small hops: one more may look repetitive, so the flip could replace the first.
- Hopping while riding, depending on the crank angle: full height within about 25° of level pedals, fading to a tiny hop
  near vertical (dead spot: the lower leg is almost straight, and the feet can't control the wheel). Buffer the key press
  briefly so the hop fires at the next level-pedal moment, as real riders time it. Land close to level too. The angles are
  rough estimates, to tune by feel.
- Squash amount could also drive the sound (pitch bend or FM index on impacts).
- The wheel's rotation speed could set the music tempo or filter.

---

## Open questions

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
