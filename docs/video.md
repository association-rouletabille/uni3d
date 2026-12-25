# The video of all the tricks

`video/film.ps1` films every trick with the current code of the game. The result only depends on the code and on
the settings below, so run it again whenever a trick is added or changed.

## Making it

You need the tools of the [README](../README.md), plus PowerShell 7 and ffmpeg:

```powershell
winget install --id Microsoft.PowerShell -e
winget install --id Gyan.FFmpeg -e
```

Then, from a new PowerShell 7 terminal (`pwsh`), at the root of the repo:

```powershell
./video/film.ps1 -Preview              # about a minute: only pictures, one every 0.5 s of video
./video/film.ps1 -Preview -Every 0.1   # more of them, to check the fades
./video/film.ps1                       # a few minutes: the video
```

| Command | Creates, replacing the previous one |
|---|---|
| `-Preview` | `screenshots/tricks_preview.png` |
| no option | `screenshots/tricks.mp4` |

Git ignores `screenshots/`. Look at the preview first: it goes through the same steps as the video.

Godot windows open while it films. They ignore the keyboard, so you can keep working, but don't minimize or close them.

## What it shows

For each trick, in the order of the list in `film.ps1`:

1. Its name, white on black, for 1.5 s.
2. The scene, from three angles at once. It fades in from black as the unicycle rides into the **top right** view.
3. The trick, in the middle of the views.
4. The unicycle rides off. The scene fades to black as it leaves the **top right** view, then the next name shows.

The fades have no duration of their own: they follow how much of the unicycle is inside that view (about 0.4 s).

| Area | Angle | Camera position | Looks at | Zoom (`Fov`) |
|---|---|---|---|---|
| Top left | front | 25, 3, 0 | 0, 0.771, 0 | 5.1° |
| Top right | diagonal: front and right side | 12.73, 3, 12.73 (18 m away) | 0, 0.79, 0 | 6.9° |
| Bottom half | right side | 0, 2.9, 10.5 | 0, 0.906, 0 | 10.3° |

Positions are X, Y, Z in meters: the unicycle rides towards +X, Y is up, and each trick is centered on X = 0.
`Fov` is the height of the view in degrees: smaller is closer.

Rules to keep:

- **Each area has one camera and one zoom, the same for all tricks.** Areas can have different zooms.
- The two top cameras are 3 m above the ground, to see the unicycle from the front or the side rather than from the top.
- The light comes from behind and above the camera in every view, so that highlights and shadows look the same.
- No panel in the picture (version, frame rate, commands), and no sound.
- 1920x1080, 60 frames per second, H.264.

## Adding a trick

1. Add the trick to the game, with its key in the commands panel (`game/scenes/ui/commands.tscn`).
2. Add its key and name to `$tricks`, at the top of `video/film.ps1`. The script warns about keys of the panel that
   aren't in this list. If a key isn't a trick, such as the one that switches between riding and racing, add it to
   `$notTricks` instead.
3. Run `./video/film.ps1 -Preview`, look at the pictures, then film.

There is nothing else to set for a trick: the script finds by itself where it happens, and centers it.

## When a trick doesn't fit

Before filming, the script prints the room left on each side of every trick, in % of the height of the view:

```
View      Trick     Left  Right   Top Bottom
top right Dizzy     7.70   5.70 11.90   3.60
```

It stops if a number is negative: something would be cut off. It counts the unicycle and what floats around its head,
but neither its shadow nor its skid marks. To make room, change the view in `_views`, in `video/Video.cs`:

- **Not enough room on one side, too much on the other:** move what the camera looks at. A higher Y leaves more room at the top
  and less at the bottom.
- **Not enough room anywhere:** increase `Fov`. All the tricks then look smaller in this view, which is what we want:
  never change it for a single trick.

Then update the table above. If all the tricks have room to spare, do the opposite to get closer.

## Settings

| Setting | Where |
|---|---|
| Tricks and their order, frames per second, tricks filmed at the same time | top of `video/film.ps1` |
| Cameras and zooms, view that drives the fades, title duration and size, length of the ride in | top of `video/Video.cs` |
| Size of the picture, quality of the shadows | `video/override.cfg` (the size is also in `Video.cs` and `film.ps1`) |
| Video quality (`-crf`: lower is better and larger) | end of `video/film.ps1` |

## How it works

`film.ps1` copies `game/` to a temporary folder (`%TEMP%/uni3d_video`), adds the files of `video/` and builds that copy.
The game itself never contains the recorder.

`Video.cs` then opens the main scene without its camera and panels, makes the figure eight so big that its start is a
straight line, and presses the key of the trick. Each trick runs in its own Godot process, in several passes:

| Pass | What for |
|---|---|
| `rehearse` | finds where the trick happens, to center it |
| `measure` | checks that it fits in the views, and finds when the unicycle comes in, right after the title |
| `film` or `preview` | saves the video, or pictures of it |

All passes advance by exactly 1/60 s per frame, whatever the speed of the computer, so they all play the same movements.
At the end, ffmpeg joins the tricks and compresses the video.

If a pass fails, its logs are in the latest `takes_...` folder of the temporary folder.

Each view has its own copy of the main scene, playing the same thing at the same time:

- The sun can be behind each camera, as it is in the game. With a single sun, each view would see it from another side.
- What always faces the camera, such as Puzzled's question marks, faces the one of its view.

The recorder relies on a few names of the game: the nodes `Rider`, `Unicycle`, `Ground` and `Sun` of
`main.tscn`, and the private field `_trick` of `Rider`, which tells when a trick is playing.
