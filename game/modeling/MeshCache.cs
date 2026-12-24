using Godot;

namespace Uni3D.Modeling;

/// <summary>
/// Built meshes, kept on the player's disk (user://mesh_cache) so that only the first launch has to build them.
///
/// They are stamped with the version of the code that built them: any other version drops them all.
/// Without a stamp they are incomplete, so they are dropped too.
/// </summary>
public static class MeshCache
{
    // The code is compiled differently for the editor, debug exports and release exports: sharing a folder, they would keep
    // dropping each other's meshes.
    private static readonly string _folder =
        $"user://mesh_cache/{(OS.HasFeature("editor") ? "editor" : OS.IsDebugBuild() ? "debug" : "release")}";
    private static readonly string _stampPath = $"{_folder}/stamp.txt";

    /// <summary>
    /// The compiler derives this id from the code, so it changes with any edit, and only then.
    /// Another version of Godot may build or store meshes differently.
    /// </summary>
    private static readonly string _stamp =
        $"{typeof(MeshCache).Module.ModuleVersionId} {Engine.GetVersionInfo()["string"]}";

    /// <summary>Call it before anything else: drops the meshes of any other version.</summary>
    public static void Open()
    {
        if (FileAccess.FileExists(_stampPath) && FileAccess.GetFileAsString(_stampPath) == _stamp)
        {
            return;
        }

        DirAccess.MakeDirRecursiveAbsolute(_folder);
        foreach (string file in DirAccess.GetFilesAt(_folder))
        {
            DirAccess.RemoveAbsolute($"{_folder}/{file}");
        }
    }

    /// <summary>Null if it has to be built.</summary>
    public static Mesh? Load(string name)
    {
        string path = PathOf(name);
        return FileAccess.FileExists(path) ? ResourceLoader.Load(path) as Mesh : null;
    }

    /// <summary>Call it before the first <see cref="Save"/>: if the game closes before <see cref="EndSaving"/>, the next launch starts over.</summary>
    public static void BeginSaving() => DirAccess.RemoveAbsolute(_stampPath);

    public static void Save(string name, Mesh mesh)
    {
        Error error = ResourceSaver.Save(mesh, PathOf(name), ResourceSaver.SaverFlags.Compress);
        if (error != Error.Ok)
        {
            // Not a problem for this launch, and the next one will build it again.
            GD.PushWarning($"Can't save the mesh {name}: {error}");
            DirAccess.RemoveAbsolute(PathOf(name));
        }
    }

    public static void EndSaving()
    {
        using FileAccess? file = FileAccess.Open(_stampPath, FileAccess.ModeFlags.Write);
        file?.StoreString(_stamp);
    }

    private static string PathOf(string name) => $"{_folder}/{name}.res";
}
