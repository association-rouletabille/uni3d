# Uni3D

A 3D physics game starring a toon-ish unicycle, made with Godot 4.

Ground rules:
- **All textures are procedural.** They come from shaders, `NoiseTexture2D`, `GradientTexture`, or code. Don't commit bitmap textures.
- **All music and sound is procedural / FM-synthesized** at runtime. Don't commit audio files.
- Only 3D models (`.blend`, `.glb`) are binary. They're stored with Git LFS.

## Requirements

- [Godot 4.8, **.NET build**](https://godotengine.org/) (C# scripting; Jolt Physics is built in)
- [.NET SDK 10](https://dotnet.microsoft.com/), at least the version in `global.json`
- [Visual Studio C++ build tools](https://visualstudio.microsoft.com/visual-cpp-build-tools/), only to export a release

### Installing on Windows with winget

```powershell
winget install --id GodotEngine.GodotEngine.Mono -e --version 4.8
winget install --id Microsoft.DotNet.SDK.10 -e
```

`Mono` is winget's name for the .NET build. Don't install `GodotEngine.GodotEngine`: it can't run C#.

Open a new terminal, then check the installation:

```powershell
Godot_v4.8-stable_mono_win64_console --version   # 4.8.stable.mono...
dotnet --list-sdks                               # should list a 10.0 SDK
```

Winget only creates the shorter `godot` and `godot_console` commands when it runs as administrator.
Without them, use the full names: `Godot_v4.8-stable_mono_win64` (editor) and
`Godot_v4.8-stable_mono_win64_console` (same, with output in the terminal).

#### C++ build tools (only to export a release)

Release exports use Native AOT: the C# code is compiled to machine code, which needs the
Visual Studio C++ linker.
You don't need it to run the game from the editor. The download is several GB:

```powershell
winget install --id Microsoft.VisualStudio.2022.BuildTools -e --override "--wait --passive --add Microsoft.VisualStudio.Workload.VCTools --includeRecommended"
```

If the Build Tools or Visual Studio 2022 are already installed, add the "Desktop development with C++"
workload in the Visual Studio Installer instead.

## Getting started

```sh
git clone <repo-url>
cd uni3d
```

Then open the project in the Godot editor:

```powershell
Godot_v4.8-stable_mono_win64 --editor --path game
```

Press **F5** to compile the C# code and run the game.

## Building a Windows release

### 1. Install the export templates (once per Godot version)

The templates must match the editor exactly: same version, and the `mono` (.NET) variant.
Run this in PowerShell 7. It downloads 1.1 GB and keeps only the 64-bit Windows templates:

```powershell
$url  = "https://github.com/godotengine/godot/releases/download/4.8-stable"
$file = "Godot_v4.8-stable_mono_export_templates.tpz"
$dest = "$env:APPDATA\Godot\export_templates\4.8.stable.mono"

curl.exe -L --fail -o "$env:TEMP\$file" "$url/$file"

$expected = ((curl.exe -sL "$url/SHA512-SUMS.txt" | Select-String -SimpleMatch $file).Line -split '\s+')[0]
if ((Get-FileHash "$env:TEMP\$file" -Algorithm SHA512).Hash -eq $expected) {
    New-Item -ItemType Directory -Force $dest | Out-Null
    & "$env:SystemRoot\System32\tar.exe" -xf "$env:TEMP\$file" -C $dest --strip-components=1 "templates/version.txt" "templates/windows_*_x86_64*"
    Remove-Item "$env:TEMP\$file"
} else {
    Write-Error "Checksum mismatch: delete $env:TEMP\$file and download it again."
}
```

### 2. Export the game

```powershell
./build.ps1            # release
./build.ps1 --debug    # debug: regular .NET, debug symbols, and Uni3D.console.exe to see the log
```

The script deletes the previous `build/` folder, exports the game to `build/Uni3D.exe`, and fails if
the C# build failed (Godot alone reports success in that case).

Only release builds use Native AOT. The editor, **F5** and debug builds use regular .NET.
AOT can break code that relies on reflection, so test the exported game, not just the editor.

To share the game, send the whole `build/` folder: the `.exe` needs the files next to it.
Players don't need Godot or .NET installed.

### Builds on GitHub

`.github/workflows/build.yml` runs `build.ps1` in release mode on every push to `main` and every pull
request. You can also start it by hand from the **Actions** tab. To get the game, open a run and use
the download link in its summary (you must be signed in to GitHub, and the link expires).

The bottom right corner of the game shows its build: UTC build date and commit, such as
`v2026-12-22+8e3185c1`. Builds made outside GitHub end in `+dev`.
The frame rate is shown below it.

When upgrading Godot, change the version in `build.yml`, `build.ps1`, `game/Uni3D.csproj` and this file.

Every month, Dependabot (`.github/dependabot.yml`) opens pull requests for new .NET 10 SDKs, which bring the
matching runtime, and for new versions of the GitHub actions. After merging an SDK update, install that SDK
locally too: `global.json` sets the minimum version. Dependabot does not update Godot or move to .NET 11.

## Layout

```
uni3d/
├── .github/               GitHub build workflow and Dependabot updates
├── build.ps1              exports the game to build/
├── game/                  Godot project (res://)
│   ├── project.godot
│   ├── Uni3D.csproj, .sln  C# project (the .sln is required to export)
│   ├── export_presets.cfg Windows export settings
│   ├── modeling/          OpenSCAD-style C# modeling library (Scad, Shape, ShapeModel)
│   ├── scenes/            .tscn scenes, with their scripts alongside
│   │   ├── main.tscn      entry scene
│   │   ├── ui/            2D overlays (build version and FPS, loaded in every scene)
│   │   └── unicycle/      the main character (Unicycle.cs = the model)
│   ├── shaders/           toon shading, outlines, procedural texture shaders
│   ├── materials/         .tres materials and procedural texture resources
│   ├── audio/             FM synth and procedural music code
│   ├── scripts/           shared scripts and autoloads
│   └── models/            .blend / .glb meshes (Git LFS)
└── source_art/            working files Godot shouldn't import (Git LFS)
```

## Conventions

- `snake_case` for every file and folder. Windows ignores letter case, but exports and Linux don't.
  Exception: C# files use `PascalCase`, matching their class name (Godot requirement).
- Models are C# code (`ShapeModel` subclasses), written like OpenSCAD: Z up, meters.
  Generated CSG nodes are never saved into `.tscn` files.
- Commit `*.import` and `*.uid` files. Never commit `.godot/`.
- Collision shapes stay rigid. Squash and stretch deforms only visual child nodes.
- Keep scenes small and instanced to limit merge conflicts in `.tscn` files.
