using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;

/// <summary>Chargé par le moteur .NET dans le jeu déjà lancé (mod.ps1 le demande). Ne touche à rien : il charge le menu à côté du jeu.</summary>
internal class StartupHook
{
    public static void Initialize()
    {
        string here = Path.GetDirectoryName(typeof(StartupHook).Assembly.Location), log = Path.Combine(here, "mod.log");
        try
        {
            if (AppDomain.CurrentDomain.GetData("MarlowMod") != null) return;
            var game = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "MarlowBay") ?? throw new Exception("Marlow Bay is not loaded in this process.");
            // Le menu doit vivre dans le même contexte que le jeu, sinon il en verrait une seconde copie, vide.
            var room = AssemblyLoadContext.GetLoadContext(game);
            room.Resolving += (_, name) => AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == name.Name);
            var menu = room.LoadFromAssemblyPath(Path.Combine(here, "MarlowMod.Menu.dll"));
            menu.GetType("MarlowMod.Menu").GetMethod("Start", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { log });
            AppDomain.CurrentDomain.SetData("MarlowMod", true);
        }
        catch (Exception e) { File.AppendAllText(log, e + Environment.NewLine); }
    }
}
