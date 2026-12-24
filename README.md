# Uni3D

A 3D physics game starring a toon-ish unicycle, made with Godot 4 and C#.

Everything in it is made by code: no image, sound or 3D model files. Textures come from shaders, music and
sounds are synthesized while you play, and models are written in C#.

## Getting started on Windows

**1. Install Godot 4.8 (.NET build) and the .NET SDK 10**

```powershell
winget install --id GodotEngine.GodotEngine.Mono -e --version 4.8
winget install --id Microsoft.DotNet.SDK.10 -e
```

`Mono` is winget's name for the .NET build. Don't install `GodotEngine.GodotEngine`: it can't run C#.

**2. Get the code**, from a new terminal:

```powershell
git clone https://github.com/association-rouletabille/uni3d.git
cd uni3d
```

**3. Open the project**, then press **F5** to compile the C# code and run the game:

```powershell
Godot_v4.8-stable_mono_win64 --editor --path game
```

**4. Build a standalone game** (optional), after installing
[a few more tools](CONTRIBUTING.md#building-a-windows-release):

```powershell
./build.ps1   # creates build/Uni3D.exe
```

The first launch takes a few seconds longer: it builds the models and saves them for the next ones.

## Learn more

- [CONTRIBUTING.md](CONTRIBUTING.md): ground rules, conventions, release builds, updating Godot and .NET
- [docs/architecture.md](docs/architecture.md): how the project is organized, how it works, and why
- [docs/video.md](docs/video.md): how to make the video of all the tricks
- [notes.md](notes.md): vision, todos, ideas, open questions and references
