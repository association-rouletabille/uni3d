using System.Reflection;
using Godot;

namespace Uni3D;

/// <summary>Shows which build is running. The text is set at build time by InformationalVersion in Uni3D.csproj.</summary>
public partial class BuildVersion : Label
{
    public override void _Ready()
    {
        Text = typeof(BuildVersion).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
    }
}
