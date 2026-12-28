using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;

/// <summary>
/// Copied into HellHeist.dll by the installer (global namespace, same name) and called
/// once from UI._Ready. Loads DarkestUnderworlds.dll from the mod folder into the
/// game's own AssemblyLoadContext, so the mod shares the game's single copy of
/// GodotSharp, then hands it the UI node.
/// </summary>
public static class DarkestUnderworldsBootstrap
{
    /// <summary>Bumped when this code changes, so the installer knows to re-patch.</summary>
    public const int Version = 2; // 2: renamed from ThousandHellsAccessBootstrap

    public static void Start(Godot.Node node)
    {
        try
        {
            Assembly game = typeof(DarkestUnderworldsBootstrap).Assembly;
            string dataDir = Path.GetDirectoryName(game.Location);
            string modPath = Path.GetFullPath(Path.Combine(dataDir, "..", "DarkestUnderworlds", "DarkestUnderworlds.dll"));
            if (!File.Exists(modPath))
            {
                Godot.GD.Print("Darkest Underworlds is not installed (no " + modPath + ")");
                return;
            }
            AssemblyLoadContext context = AssemblyLoadContext.GetLoadContext(game);
            Assembly mod = context.LoadFromAssemblyPath(modPath);
            Type entry = mod.GetType("DarkestUnderworlds.Entry", true);
            entry.GetMethod("Start").Invoke(null, new object[] { node });
        }
        catch (Exception ex)
        {
            Godot.GD.PrintErr("Darkest Underworlds failed to start: " + ex);
        }
    }
}
