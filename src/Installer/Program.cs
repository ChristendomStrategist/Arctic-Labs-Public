using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Mono.Cecil;
using Mono.Cecil.Cil;

namespace DarkestUnderworldsInstaller
{
    /// <summary>
    /// Installs, repairs and removes the one hook Darkest Underworlds needs in the game:
    /// a call from UI._Ready (in data_HellHeist_windows_x86_64\HellHeist.dll) to a small
    /// loader that starts DarkestUnderworlds\DarkestUnderworlds.dll. The original DLL is
    /// kept as HellHeist.dll.access-backup and every install patches a fresh copy of it,
    /// so running the installer twice never stacks hooks. Run it again after a game update.
    ///
    /// It also writes override.cfg next to the game to switch off Godot's own screen reader
    /// bridge, so the screen reader does not talk over the mod or take the arrow keys.
    /// </summary>
    internal static class Program
    {
        private const string GameExe = "ThousandHells.exe";
        private const string DataDirName = "data_HellHeist_windows_x86_64";
        private const string GameDll = "HellHeist.dll";
        private const string BackupSuffix = ".access-backup";
        private const string BootstrapType = "DarkestUnderworldsBootstrap";
        private const string OverrideFile = "override.cfg";
        private const string OverrideBegin = "; >>> Darkest Underworlds";
        private const string OverrideEnd = "; <<< Darkest Underworlds";

        // Before 0.3.0 the mod was called Thousand Hells Access; an install of it is upgraded.
        private const string LegacyBootstrapType = "ThousandHellsAccessBootstrap";
        private const string LegacyModFolder = "ThousandHellsAccess";
        private const string LegacyOverrideBegin = "; >>> Thousand Hells Access";
        private const string LegacyOverrideEnd = "; <<< Thousand Hells Access";

        private static bool _quiet;

        private static int Main(string[] args)
        {
            bool uninstall = args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase));
            bool check = args.Any(a => a.Equals("--check", StringComparison.OrdinalIgnoreCase));
            _quiet = args.Any(a => a.Equals("--quiet", StringComparison.OrdinalIgnoreCase));
            string gameDir = null;
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i].Equals("--game", StringComparison.OrdinalIgnoreCase)) gameDir = args[i + 1];

            int code;
            try
            {
                gameDir = FindGameDir(gameDir);
                if (gameDir == null)
                {
                    Say("Could not find Thousand Hells. Put the DarkestUnderworlds folder inside the game folder " +
                        "(the one with " + GameExe + ") and run the installer from there.");
                    code = 2;
                }
                else if (check) code = Check(gameDir);
                else if (uninstall) code = Uninstall(gameDir);
                else code = Install(gameDir);
            }
            catch (Exception ex)
            {
                Say("Something went wrong: " + ex.Message);
                Log(ex.ToString());
                code = 1;
            }
            if (!_quiet)
            {
                Console.WriteLine();
                Console.WriteLine("Press Enter to close.");
                Console.ReadLine();
            }
            return code;
        }

        private static void Say(string line) => Console.WriteLine(line);

        private static void Log(string line)
        {
            try
            {
                File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "installer.log"),
                    DateTime.Now.ToString("s") + " " + line + Environment.NewLine);
            }
            catch { }
        }

        private static string InstallerDir => AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');

        private static string FindGameDir(string given)
        {
            var candidates = new List<string>();
            if (given != null) candidates.Add(given);
            string here = InstallerDir;
            string parent = Path.GetDirectoryName(here);
            candidates.Add(parent);
            candidates.Add(here);
            if (parent != null) candidates.Add(Path.GetDirectoryName(parent));
            candidates.AddRange(SteamGameDirs());
            candidates.Add(@"C:\Program Files (x86)\Steam\steamapps\common\Thousand Hells");
            foreach (string c in candidates)
            {
                if (string.IsNullOrEmpty(c)) continue;
                if (File.Exists(Path.Combine(c, GameExe)) && File.Exists(Path.Combine(c, DataDirName, GameDll)))
                    return Path.GetFullPath(c);
            }
            return null;
        }

        /// <summary>Thousand Hells in each Steam library (games can live on any drive).</summary>
        private static IEnumerable<string> SteamGameDirs()
        {
            var dirs = new List<string>();
            try
            {
                string steam = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                if (string.IsNullOrEmpty(steam)) return dirs;
                steam = steam.Replace('/', '\\');
                dirs.Add(Path.Combine(steam, "steamapps", "common", "Thousand Hells"));
                string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                if (!File.Exists(vdf)) return dirs;
                foreach (string line in File.ReadAllLines(vdf))
                {
                    // "path"		"D:\\SteamLibrary"
                    string t = line.Trim();
                    if (!t.StartsWith("\"path\"", StringComparison.OrdinalIgnoreCase)) continue;
                    int a = t.IndexOf('"', 6), b = t.LastIndexOf('"');
                    if (a < 0 || b <= a) continue;
                    string lib = t.Substring(a + 1, b - a - 1).Replace("\\\\", "\\");
                    dirs.Add(Path.Combine(lib, "steamapps", "common", "Thousand Hells"));
                }
            }
            catch (Exception ex) { Log("Steam libraries: " + ex.Message); }
            return dirs;
        }

        /// <summary>
        /// Run from wherever the ZIP was extracted: put the mod's files where the game loads them,
        /// the DarkestUnderworlds folder inside the game folder.
        /// </summary>
        private static void CopyModInto(string gameDir)
        {
            string here = InstallerDir;
            string modDir = Path.Combine(gameDir, "DarkestUnderworlds");
            if (string.Equals(Path.GetFullPath(here).TrimEnd('\\'), Path.GetFullPath(modDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                return;
            if (!File.Exists(Path.Combine(here, "DarkestUnderworlds.dll"))) return;
            Directory.CreateDirectory(modDir);
            foreach (string file in Directory.GetFiles(here))
            {
                string name = Path.GetFileName(file);
                if (name.Equals("installer.log", StringComparison.OrdinalIgnoreCase)) continue;
                // Keep the player's own settings when updating.
                if (name.Equals("DarkestUnderworlds.ini", StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(modDir, name))) continue;
                File.Copy(file, Path.Combine(modDir, name), true);
            }
            Say("Copied the mod into " + modDir + ".");
            Log("copied mod files from " + here + " to " + modDir);
        }

        /// <summary>
        /// Before 0.3.0 the mod was Thousand Hells Access, in a ThousandHellsAccess folder that the
        /// game no longer loads. Keep the player's settings from it, then remove it.
        /// </summary>
        private static void RemoveOldName(string gameDir)
        {
            string old = Path.Combine(gameDir, LegacyModFolder);
            if (!File.Exists(Path.Combine(old, LegacyModFolder + ".dll"))) return;
            // Never the folder the installer itself runs from.
            string oldFull = Path.GetFullPath(old).TrimEnd('\\') + "\\";
            if ((Path.GetFullPath(InstallerDir).TrimEnd('\\') + "\\").StartsWith(oldFull, StringComparison.OrdinalIgnoreCase)) return;
            try
            {
                string oldIni = Path.Combine(old, LegacyModFolder + ".ini");
                string newIni = Path.Combine(gameDir, "DarkestUnderworlds", "DarkestUnderworlds.ini");
                if (File.Exists(oldIni) && !File.Exists(newIni)) File.Copy(oldIni, newIni);
                Directory.Delete(old, true);
                Say("Thousand Hells Access is now called Darkest Underworlds; removed its old " + LegacyModFolder + " folder.");
                Log("removed " + old);
            }
            catch (Exception ex)
            {
                Say("Thousand Hells Access is now called Darkest Underworlds. Its old " + LegacyModFolder +
                    " folder could not be removed (" + ex.Message + "); you can delete it.");
                Log("removing " + old + ": " + ex);
            }
        }

        private static bool GameRunning()
        {
            try { return Process.GetProcessesByName(Path.GetFileNameWithoutExtension(GameExe)).Length > 0; }
            catch { return false; }
        }

        /// <summary>The bootstrap version in the DLL, 0 if it is not patched.</summary>
        private static int PatchedVersion(string dllPath)
        {
            using (var module = ModuleDefinition.ReadModule(dllPath, new ReaderParameters { ReadingMode = ReadingMode.Deferred }))
            {
                TypeDefinition t = module.GetType(BootstrapType) ?? module.GetType(LegacyBootstrapType);
                if (t == null) return 0;
                FieldDefinition f = t.Fields.FirstOrDefault(x => x.Name == "Version" && x.HasConstant);
                return f != null ? Convert.ToInt32(f.Constant) : -1;
            }
        }

        private static int TemplateVersion()
        {
            using (var module = ModuleDefinition.ReadModule(new MemoryStream(BootstrapBytes())))
            {
                FieldDefinition f = module.GetType(BootstrapType).Fields.First(x => x.Name == "Version");
                return Convert.ToInt32(f.Constant);
            }
        }

        private static byte[] BootstrapBytes()
        {
            using (Stream s = typeof(Program).Assembly.GetManifestResourceStream("Bootstrap.dll"))
            {
                if (s == null) throw new InvalidOperationException("the installer is missing its bootstrap resource");
                var ms = new MemoryStream();
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }

        private static int Check(string gameDir)
        {
            string dll = Path.Combine(gameDir, DataDirName, GameDll);
            int v = PatchedVersion(dll);
            Say(v > 0 ? "Darkest Underworlds is installed (loader version " + v + ")." : "Darkest Underworlds is not installed.");
            return v > 0 ? 0 : 3;
        }

        private static int Install(string gameDir)
        {
            string dataDir = Path.Combine(gameDir, DataDirName);
            string dll = Path.Combine(dataDir, GameDll);
            string backup = dll + BackupSuffix;
            Say("Installing Darkest Underworlds into " + gameDir);

            if (GameRunning())
            {
                Say("Thousand Hells is running. Quit the game and run the installer again.");
                return 4;
            }

            CopyModInto(gameDir);
            string modDll = Path.Combine(gameDir, "DarkestUnderworlds", "DarkestUnderworlds.dll");
            if (!File.Exists(modDll))
                Say("Warning: " + modDll + " is missing. Extract the whole DarkestUnderworlds folder into the game folder.");
            else
                RemoveOldName(gameDir);

            int current = PatchedVersion(dll);
            if (current == 0)
            {
                // Unpatched: this is the game's own DLL (fresh install or after a game update),
                // so it becomes the backup that every patch starts from.
                File.Copy(dll, backup, true);
                Log("backed up " + dll);
            }
            else if (!File.Exists(backup))
            {
                Say("The game's DLL is already patched but the backup of the original is missing. " +
                    "Use Steam's Verify integrity of game files for Thousand Hells, then run the installer again.");
                return 5;
            }

            byte[] patched = Patch(backup, dataDir);
            string temp = dll + ".access-new";
            File.WriteAllBytes(temp, patched);
            File.Copy(temp, dll, true);
            File.Delete(temp);
            Log("patched " + dll + " (loader version " + TemplateVersion() + ")");

            WriteOverride(gameDir);
            Say(current == 0
                ? "Done. Start Thousand Hells; you should hear \"Darkest Underworlds loaded\"."
                : "Done. The mod was already installed; its loader has been refreshed.");
            Say("After a game update, if the mod is silent, run this installer again.");
            return 0;
        }

        private static int Uninstall(string gameDir)
        {
            string dll = Path.Combine(gameDir, DataDirName, GameDll);
            string backup = dll + BackupSuffix;
            if (GameRunning())
            {
                Say("Thousand Hells is running. Quit the game and run the uninstaller again.");
                return 4;
            }
            if (PatchedVersion(dll) != 0)
            {
                if (!File.Exists(backup))
                {
                    Say("The backup of the original game DLL is missing. Use Steam's Verify integrity of game files to restore it.");
                    return 5;
                }
                File.Copy(backup, dll, true);
                Say("Restored the game's original " + GameDll + ".");
            }
            else
            {
                Say("The game's DLL was not patched.");
            }
            if (File.Exists(backup)) File.Delete(backup);
            RemoveOverride(gameDir);
            Say("Darkest Underworlds is uninstalled. You can delete the DarkestUnderworlds folder.");
            return 0;
        }

        // ----- patching -----

        private static byte[] Patch(string vanillaPath, string dataDir)
        {
            var resolver = new DefaultAssemblyResolver();
            resolver.AddSearchDirectory(dataDir);
            var readerParams = new ReaderParameters { AssemblyResolver = resolver, ReadingMode = ReadingMode.Immediate };
            using (var vanillaStream = new MemoryStream(File.ReadAllBytes(vanillaPath)))
            using (var module = ModuleDefinition.ReadModule(vanillaStream, readerParams))
            using (var template = ModuleDefinition.ReadModule(new MemoryStream(BootstrapBytes()), readerParams))
            {
                if (module.GetType(BootstrapType) != null || module.GetType(LegacyBootstrapType) != null)
                    throw new InvalidOperationException("the backup copy of " + GameDll + " is itself patched; verify the game files in Steam");

                TypeDefinition boot = CloneType(template.GetType(BootstrapType), module);
                MethodDefinition start = boot.Methods.First(m => m.Name == "Start");

                TypeDefinition ui = module.GetType("UI");
                MethodDefinition ready = ui?.Methods.FirstOrDefault(m => m.Name == "_Ready" && !m.HasParameters && m.HasBody);
                if (ready == null)
                    throw new InvalidOperationException("UI._Ready was not found; this game version is not supported yet");

                ILProcessor il = ready.Body.GetILProcessor();
                Instruction first = ready.Body.Instructions[0];
                il.InsertBefore(first, il.Create(OpCodes.Ldarg_0));
                il.InsertBefore(first, il.Create(OpCodes.Call, start));

                var output = new MemoryStream();
                module.Write(output);
                return output.ToArray();
            }
        }

        /// <summary>Copies a static class with its constants and method bodies into another module.</summary>
        private static TypeDefinition CloneType(TypeDefinition src, ModuleDefinition target)
        {
            var dst = new TypeDefinition(src.Namespace, src.Name, src.Attributes, target.ImportReference(src.BaseType));
            target.Types.Add(dst);

            foreach (FieldDefinition f in src.Fields)
            {
                var nf = new FieldDefinition(f.Name, f.Attributes, target.ImportReference(f.FieldType));
                if (f.HasConstant) nf.Constant = f.Constant;
                dst.Fields.Add(nf);
            }

            var methodMap = new Dictionary<MethodDefinition, MethodDefinition>();
            foreach (MethodDefinition m in src.Methods)
            {
                var nm = new MethodDefinition(m.Name, m.Attributes, target.ImportReference(m.ReturnType))
                {
                    ImplAttributes = m.ImplAttributes
                };
                foreach (ParameterDefinition p in m.Parameters)
                    nm.Parameters.Add(new ParameterDefinition(p.Name, p.Attributes, target.ImportReference(p.ParameterType)));
                dst.Methods.Add(nm);
                methodMap[m] = nm;
            }

            foreach (KeyValuePair<MethodDefinition, MethodDefinition> pair in methodMap)
            {
                MethodDefinition m = pair.Key, nm = pair.Value;
                if (!m.HasBody) continue;
                MethodBody body = nm.Body;
                body.InitLocals = m.Body.InitLocals;
                body.MaxStackSize = m.Body.MaxStackSize;
                foreach (VariableDefinition v in m.Body.Variables)
                    body.Variables.Add(new VariableDefinition(target.ImportReference(v.VariableType)));

                var map = new Dictionary<Instruction, Instruction>();
                foreach (Instruction ins in m.Body.Instructions)
                {
                    Instruction ni = Instruction.Create(OpCodes.Nop);
                    ni.OpCode = ins.OpCode;
                    ni.Operand = MapOperand(ins.Operand, src, dst, target, m, nm, methodMap);
                    body.Instructions.Add(ni);
                    map[ins] = ni;
                }
                foreach (Instruction ni in body.Instructions)
                {
                    if (ni.Operand is Instruction t) ni.Operand = map[t];
                    else if (ni.Operand is Instruction[] ts) ni.Operand = ts.Select(x => map[x]).ToArray();
                }
                foreach (ExceptionHandler h in m.Body.ExceptionHandlers)
                {
                    body.ExceptionHandlers.Add(new ExceptionHandler(h.HandlerType)
                    {
                        TryStart = Map(map, h.TryStart),
                        TryEnd = Map(map, h.TryEnd),
                        HandlerStart = Map(map, h.HandlerStart),
                        HandlerEnd = Map(map, h.HandlerEnd),
                        FilterStart = Map(map, h.FilterStart),
                        CatchType = h.CatchType == null ? null : target.ImportReference(h.CatchType),
                    });
                }
            }
            return dst;
        }

        private static Instruction Map(Dictionary<Instruction, Instruction> map, Instruction i) =>
            i == null ? null : map[i];

        private static object MapOperand(object operand, TypeDefinition src, TypeDefinition dst, ModuleDefinition target,
            MethodDefinition m, MethodDefinition nm, Dictionary<MethodDefinition, MethodDefinition> methodMap)
        {
            switch (operand)
            {
                case null:
                    return null;
                case TypeReference t:
                    return t.FullName == src.FullName ? (object)dst : target.ImportReference(t);
                case MethodReference mr:
                    if (mr.DeclaringType.FullName == src.FullName)
                        return methodMap.First(p => p.Key.Name == mr.Name && p.Key.Parameters.Count == mr.Parameters.Count).Value;
                    return target.ImportReference(mr);
                case FieldReference fr:
                    if (fr.DeclaringType.FullName == src.FullName)
                        return dst.Fields.First(f => f.Name == fr.Name);
                    return target.ImportReference(fr);
                case VariableDefinition v:
                    return nm.Body.Variables[v.Index];
                case ParameterDefinition p:
                    return nm.Parameters[p.Index];
                case CallSite _:
                    throw new NotSupportedException("calli is not supported in the bootstrap");
                default:
                    return operand; // constants, strings, instructions (remapped later)
            }
        }

        // ----- override.cfg -----

        /// <summary>
        /// Godot 4.5+ has its own screen reader bridge (AccessKit). With a screen reader running
        /// it would speak alongside the mod and can put the reader into browse mode, which takes
        /// the arrow keys away from the game. The mod does all the speaking, so switch it off.
        /// </summary>
        private static void WriteOverride(string gameDir)
        {
            string path = Path.Combine(gameDir, OverrideFile);
            string section = OverrideBegin + Environment.NewLine +
                             "[accessibility]" + Environment.NewLine +
                             "general/accessibility_support=2" + Environment.NewLine +
                             OverrideEnd + Environment.NewLine;
            RemoveSection(path, LegacyOverrideBegin, LegacyOverrideEnd); // the same setting under the old name
            string existing = File.Exists(path) ? File.ReadAllText(path) : "";
            if (existing.Contains(OverrideBegin)) return;
            File.WriteAllText(path, existing.Length == 0 ? section : existing.TrimEnd() + Environment.NewLine + section);
            Log("wrote " + path);
        }

        private static void RemoveOverride(string gameDir)
        {
            string path = Path.Combine(gameDir, OverrideFile);
            RemoveSection(path, OverrideBegin, OverrideEnd);
            RemoveSection(path, LegacyOverrideBegin, LegacyOverrideEnd);
        }

        private static void RemoveSection(string path, string begin, string end)
        {
            if (!File.Exists(path)) return;
            string text = File.ReadAllText(path);
            int a = text.IndexOf(begin, StringComparison.Ordinal);
            int b = text.IndexOf(end, StringComparison.Ordinal);
            if (a < 0 || b < a) return;
            string rest = (text.Substring(0, a) + text.Substring(b + end.Length)).Trim();
            if (rest.Length == 0) File.Delete(path);
            else File.WriteAllText(path, rest + Environment.NewLine);
        }
    }
}
