# Contributing to Uni3D

To install the tools and run the game, start with the [README](README.md).
To find your way around the code, see [docs/architecture.md](docs/architecture.md).

## Ground rules

- **All textures are procedural.** They come from shaders, `NoiseTexture2D`, `GradientTexture`, or code. Don't commit bitmap textures.
- **All music and sound is procedural / FM-synthesized** at runtime. Don't commit audio files.
- **All 3D models are C# code.** Don't commit mesh files (`.blend`, `.glb`, `.fbx`) or any other large binary file.

## Conventions

- `snake_case` for every file and folder. Windows ignores letter case, but exports and Linux don't.
  Exception: C# files use `PascalCase`, matching their class name (Godot requirement).
- Models are `ShapeModel` subclasses, written like OpenSCAD: Z up, meters.
  See [Models](docs/architecture.md#models).
- If you add an `[Export]` value that changes the shape of a model, add it to the mesh's name in
  `ShapeModel.Rebuild`, or the game may keep showing the old shape. See [Mesh cache](docs/architecture.md#mesh-cache).
- Collision shapes stay rigid. Squash and stretch deforms only visual child nodes.
- Keep scenes small and instanced to limit merge conflicts in `.tscn` files.
- Commit `*.import` and `*.uid` files. Never commit `.godot/`.

## Tools

- [Godot 4.8, **.NET build**](https://godotengine.org/) (C# scripting; Jolt Physics is built in)
- [.NET SDK 10](https://dotnet.microsoft.com/), at least the version in `global.json`
- [Visual Studio C++ build tools](https://visualstudio.microsoft.com/visual-cpp-build-tools/), only to export a release

To check the installation, in a new terminal:

```powershell
Godot_v4.8-stable_mono_win64_console --version   # 4.8.stable.mono...
dotnet --list-sdks                               # should list a 10.0 SDK
```

Winget only creates the shorter `godot` and `godot_console` commands when it runs as administrator.
Without them, use the full names: `Godot_v4.8-stable_mono_win64` (editor) and
`Godot_v4.8-stable_mono_win64_console` (same, with output in the terminal).

## Tests

```powershell
dotnet test --project tests/Uni3D.Tests.csproj
```

The tests in `tests/` use [xUnit v3](https://xunit.net/) and run without Godot. They can use its math types, such as
`Vector3`, but not nodes, meshes or anything else that needs the engine.

The versions of the NuGet packages are all in `Directory.Packages.props`.

## Building a Windows release

### 1. Install the C++ build tools (once)

Release exports use Native AOT: the C# code is compiled to machine code, which needs the
Visual Studio C++ linker.
You don't need it to run the game from the editor. The download is several GB:

```powershell
winget install --id Microsoft.VisualStudio.2022.BuildTools -e --override "--wait --passive --add Microsoft.VisualStudio.Workload.VCTools --includeRecommended"
```

If the Build Tools or Visual Studio 2022 are already installed, add the "Desktop development with C++"
workload in the Visual Studio Installer instead.

### 2. Install the export templates (once per Godot version)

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

### 3. Export the game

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

### On Linux and macOS

`build.ps1` also runs there, in [PowerShell 7](https://learn.microsoft.com/powershell/), and exports the game for the
system it runs on: Native AOT can't compile for another one. It needs the same Godot version and export templates, plus:

| | C++ tools | Godot command in the `PATH` | Result in `build/` |
|---|---|---|---|
| Linux | `clang` and `zlib1g-dev` | `Godot_v4.8-stable_mono_linux.x86_64` | `Uni3D.x86_64` and the files next to it |
| macOS | Xcode command line tools | `Godot`, in `Godot_mono.app/Contents/MacOS` | `Uni3D.app`, for Apple Silicon and Intel |

## Builds on GitHub

`.github/workflows/build.yml` runs the tests, then `build.ps1` in release mode, on every push to `main` and every
pull request. It does so on Windows, Linux and macOS, then checks that each game starts. You can also start it by hand
from the **Actions** tab. To get the game, open a run and use the download links in its summary (you must be signed in
to GitHub, and the links expire).

- **Linux**: the game needs glibc 2.38 or later (Ubuntu 24.04, Debian 13...), as it is built on Ubuntu 24.04.
- **macOS**: the game isn't notarized, which takes a paid Apple developer account, so macOS blocks it once downloaded.
  To allow it: `xattr -dr com.apple.quarantine Uni3D.app`

The bottom right corner of the game shows its build: UTC build date and commit, such as
`v2026-12-22+8e3185c1`. Builds made outside GitHub end in `+dev`.
The frame rate is shown below it.

## Updating Godot and .NET

When upgrading Godot, change the version in `build.yml`, `build.ps1`, `video/film.ps1`, `game/Uni3D.csproj`,
`README.md` and this file.

Every month, Dependabot (`.github/dependabot.yml`) opens pull requests for new .NET 10 SDKs, which bring the
matching runtime, and for new versions of the GitHub actions and NuGet packages. After merging an SDK update, install
that SDK locally too: `global.json` sets the minimum version. Dependabot does not update Godot or move to .NET 11.
