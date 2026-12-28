using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

// Starts PIE Access without changing any file that belongs to Plague Inc.
//
// Unity Doorstop (winhttp.dll beside the game's exe) calls Doorstop.Entrypoint.Start() before
// the game's own code is loaded. Up to 1.14.2 the mod was started by a call injected into
// Assembly-CSharp.dll, so every Steam update that replaced that file silently removed the mod.
//
// There are two independent ways to the mod's bootstrap, and whichever comes first wins:
//   1. a Harmony prefix on Main.Awake, where the injected call used to be;
//   2. Unity's own SceneManager.sceneLoaded, which depends on nothing in the game's code.
// If neither happens the player is told in a message box, which every screen reader reads.
namespace Doorstop
{
	public static class Entrypoint
	{
		public static void Start()
		{
			PlagueIncAccess.Loader.PieLoader.Start();
		}
	}
}

namespace PlagueIncAccess.Loader
{
	public static class PieLoader
	{
		private const int WatchdogSeconds = 90;

		private static string s_dir;
		private static string s_log;
		private static string s_guard;
		private static bool s_creator;
		private static int s_started;
		private static bool s_patchTried;
		private static bool s_sceneHooked;
		private static readonly object s_logLock = new object();

		public static void Start()
		{
			try
			{
				s_dir = FindModFolder(Path.GetDirectoryName(Path.GetFullPath(Assembly.GetExecutingAssembly().Location)));
				string exe = Environment.GetEnvironmentVariable("DOORSTOP_PROCESS_PATH") ?? "";
				s_creator = Path.GetFileName(exe).IndexOf("SC", StringComparison.Ordinal) >= 0;
				s_log = Path.Combine(s_dir, s_creator ? "loader-SC.log" : "loader.log");
				s_guard = Path.Combine(s_dir, s_creator ? "starting-SC.tmp" : "starting.tmp");
				try { File.WriteAllText(s_log, ""); } catch { }
				Log("PIE Access loader, process " + exe);

				ClearMarkers();
				// Mod libraries come from the mod's folder, never from copies an old version
				// left in the game's Managed folder.
				PreloadNatives();
				AppDomain.CurrentDomain.AssemblyResolve += Resolve;
				Assembly.LoadFrom(Path.Combine(s_dir, "0Harmony.dll"));
				Assembly.LoadFrom(Path.Combine(s_dir, "Accessibility.dll"));

				AppDomain.CurrentDomain.AssemblyLoad += (s, e) => OnAssembly(e.LoadedAssembly);
				foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
				{
					OnAssembly(a);
				}
				var watchdog = new Thread(Watchdog) { IsBackground = true, Name = "PIE Access watchdog" };
				watchdog.Start();
				Log("waiting for the game");
			}
			catch (Exception ex)
			{
				Log("FAILED: " + ex);
				Tell();
			}
		}

		// The Scenario Creator has a second copy of this loader in ScenarioCreator\PIE-Access. Doorstop
		// resolves its target from the current directory, which is the game's folder when the game
		// opens the Creator and the Creator's own when it is started directly. The mod itself is
		// only ever in the game's PIE-Access folder.
		private static string FindModFolder(string dir)
		{
			if (!File.Exists(Path.Combine(dir, "Accessibility.dll")))
			{
				string main = Path.GetFullPath(Path.Combine(dir, "..\\..\\PIE-Access"));
				if (File.Exists(Path.Combine(main, "Accessibility.dll")))
				{
					return main;
				}
			}
			return dir;
		}

		// The game starts the Scenario Creator as a child process, which inherits these; Doorstop
		// would see them there and not load.
		private static void ClearMarkers()
		{
			SetEnvironmentVariableW("DOORSTOP_INITIALIZED", null);
			SetEnvironmentVariableW("DOORSTOP_DISABLE", null);
		}

		private static void OnAssembly(Assembly a)
		{
			try
			{
				string name = a.GetName().Name;
				if (name == "UnityEngine.CoreModule" && !s_sceneHooked)
				{
					s_sceneHooked = true;
					HookSceneLoaded();
				}
				else if (name == "Assembly-CSharp" && !s_patchTried)
				{
					s_patchTried = true;
					HookMainAwake(a);
				}
			}
			catch (Exception ex)
			{
				Log("hook failed, using the other one: " + ex);
			}
		}

		[MethodImpl(MethodImplOptions.NoInlining)]
		private static void HookSceneLoaded()
		{
			UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => Bootstrap("scene loaded");
			Log("listening for the first scene");
		}

		// If the last start died between the patch and the mod starting, the patch is the likely
		// cause, so this start goes without it.
		[MethodImpl(MethodImplOptions.NoInlining)]
		private static void HookMainAwake(Assembly game)
		{
			if (File.Exists(s_guard))
			{
				File.Delete(s_guard);
				Log("the last start did not finish; skipping Main.Awake this time");
				return;
			}
			if (Environment.GetEnvironmentVariable("PIE_NO_AWAKE_HOOK") == "1")
			{
				Log("Main.Awake hook switched off");
				return;
			}
			Type main = game.GetType("Main", false);
			MethodInfo awake = main == null ? null : main.GetMethod("Awake",
				BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
				null, Type.EmptyTypes, null);
			if (awake == null)
			{
				Log("Main.Awake not found in this game version; the first scene will start the mod");
				return;
			}
			File.WriteAllText(s_guard, "");
			var prefix = new HarmonyLib.HarmonyMethod(typeof(PieLoader).GetMethod("AwakePrefix", BindingFlags.Static | BindingFlags.NonPublic));
			new HarmonyLib.Harmony("pie.access.loader").Patch(awake, prefix);
			Log("hooked Main.Awake");
		}

		private static void AwakePrefix()
		{
			Bootstrap("Main.Awake");
		}

		private static void Bootstrap(string from)
		{
			if (Interlocked.Exchange(ref s_started, 1) != 0)
			{
				return;
			}
			try { File.Delete(s_guard); } catch { }
			ClearMarkers();
			try
			{
				Log("starting the mod from " + from);
				string type = s_creator ? "PlagueIncAccess.ScenarioCreator.SCBootstrap" : "PlagueIncAccess.PIEBootstrap";
				Assembly mod = Assembly.LoadFrom(Path.Combine(s_dir, "Accessibility.dll"));
				mod.GetType(type, true).GetMethod("Initialize", Type.EmptyTypes).Invoke(null, null);
				Log("mod started");
#if DEV
				DevDriver.Attach(s_dir, mod, s_creator);
#endif
			}
			catch (Exception ex)
			{
				Log("FAILED: " + ex);
				var t = new Thread(Tell) { IsBackground = true };
				t.Start();
			}
		}

		private static void Watchdog()
		{
			Thread.Sleep(WatchdogSeconds * 1000);
			if (Thread.VolatileRead(ref s_started) == 0)
			{
				Log("FAILED: neither hook ran in " + WatchdogSeconds + " seconds");
				Tell();
			}
		}

		private static void Tell()
		{
			try
			{
				MessageBoxW(IntPtr.Zero,
					"PIE Access could not start, so the game will not speak. A Plague Inc update may need a newer version of PIE Access.\n\nDetails are in " + s_log,
					"PIE Access", 0x10 | 0x10000);
			}
			catch
			{
			}
		}

		private static Assembly Resolve(object sender, ResolveEventArgs e)
		{
			string name = new AssemblyName(e.Name).Name;
			string file = Path.Combine(s_dir, name + ".dll");
			return File.Exists(file) ? Assembly.LoadFrom(file) : null;
		}

		private static void PreloadNatives()
		{
			foreach (string f in new[] { "nvdaControllerClient64.dll", "SAAPI64.dll", "Tolk.dll" })
			{
				if (LoadLibraryW(Path.Combine(s_dir, f)) == IntPtr.Zero)
				{
					Log("could not load " + f + ", error " + Marshal.GetLastWin32Error());
				}
			}
		}

		internal static void Log(string s)
		{
			try
			{
				lock (s_logLock)
				{
					File.AppendAllText(s_log, DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + Environment.NewLine);
				}
			}
			catch
			{
			}
		}

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
		private static extern IntPtr LoadLibraryW(string path);

		[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
		private static extern bool SetEnvironmentVariableW(string name, string value);

		[DllImport("user32.dll", CharSet = CharSet.Unicode)]
		private static extern int MessageBoxW(IntPtr owner, string text, string caption, uint type);
	}

#if DEV
	// Test builds only: runs LogicalAction names from dev.cmd, one a line, on the game thread.
	public class DevDriver : UnityEngine.MonoBehaviour
	{
		private static string s_file;
		private static Assembly s_mod;
		private static bool s_guarded;
		private float _next;

		[MethodImpl(MethodImplOptions.NoInlining)]
		public static void Attach(string dir, Assembly mod, bool creator)
		{
			s_file = Path.Combine(dir, creator ? "dev-SC.cmd" : "dev.cmd");
			s_mod = mod;
			var go = new UnityEngine.GameObject("PIE dev driver");
			DontDestroyOnLoad(go);
			UnityEngine.Application.runInBackground = true;
			go.AddComponent<DevDriver>();
			if (File.Exists(Path.Combine(dir, "mute.flag")))
			{
				Mute();
			}
		}

		private static bool Yes(ref bool __result)
		{
			__result = true;
			return false;
		}

		private static bool Skip()
		{
			return false;
		}

		private static void Mute()
		{
			const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
			object core = s_mod.GetType("Accessibility.AccessibilityMgr").GetField("s_core", any).GetValue(null);
			object reader = core.GetType().GetProperty("Reader", any).GetValue(core, null);
			object silent = Activator.CreateInstance(s_mod.GetType("PlagueIncAccess.ScreenReader.NullBackend"));
			reader.GetType().GetMethod("SetBackend", any).Invoke(reader, new[] { silent });
			PieLoader.Log("muted");
		}

		private void OnApplicationFocus(bool focus)
		{
			UnityEngine.Application.runInBackground = true;
		}

		private void LateUpdate()
		{
			UnityEngine.Application.runInBackground = true;
		}

		private static void Tree(UnityEngine.Transform t, int depth, System.Text.StringBuilder text)
		{
			text.Append(' ', depth).Append(t.name).Append(t.gameObject.activeSelf ? "" : " (off)");
			foreach (UnityEngine.Component c in t.GetComponents<UnityEngine.Component>())
			{
				string kind = c == null ? "null" : c.GetType().Name;
				if (kind == "UILabel" || kind == "UIInput")
				{
					object said = c.GetType().GetProperty(kind == "UILabel" ? "text" : "value").GetValue(c, null);
					text.Append(" ").Append(kind).Append("=\"").Append(("" + said).Replace("\n", "\\n")).Append("\"");
				}
				else if (kind != "Transform" && kind != "UISprite" && kind != "BoxCollider" && kind != "UIWidget" && kind != "UIAnchor" && kind != "UIPanel" && kind != "UIStretch")
				{
					text.Append(" ").Append(kind);
				}
			}
			text.Append("\n");
			for (int i = 0; i < t.childCount; i++)
			{
				Tree(t.GetChild(i), depth + 1, text);
			}
		}

		// items and details list the screen, go moves to the first item whose label starts so, press activates it.
		private static void Items(object screen, string line)
		{
			if (screen == null)
			{
				PieLoader.Log("no screen");
				return;
			}
			Type type = screen.GetType();
			int count = (int)type.GetProperty("ItemCount").GetValue(screen, null);
			int focus = (int)type.GetProperty("FocusedIndex").GetValue(screen, null);
			PieLoader.Log("screen " + type.GetProperty("Name").GetValue(screen, null) + ", " + count + " items, focus " + focus);
			int space = line.IndexOf(' ');
			for (int i = 0; i < count; i++)
			{
				object item = type.GetMethod("GetItemAt").Invoke(screen, new object[] { i });
				Func<string, object> read = n => item.GetType().GetProperty(n)?.GetValue(item, null);
				string label = read("Label") as string ?? "";
				if (space < 0)
				{
					string value = read("Value") as string ?? (read("ValueProvider") as Func<string>)?.Invoke();
					string text = "  " + i + " [" + read("Role") + "] " + label + (value == null ? "" : " = " + value);
					PieLoader.Log(line == "details" ? text + " :: " + read("CurrentDescription") : text);
				}
				else if (label.StartsWith(line.Substring(space + 1), StringComparison.OrdinalIgnoreCase))
				{
					bool moved = (bool)type.GetMethod("TryFocusIndex").Invoke(screen, new object[] { i });
					PieLoader.Log("at " + i + " " + label + " " + moved);
					(read("OnFocus") as Action)?.Invoke();
					if (line.StartsWith("press "))
					{
						(read("OnActivate") as Action)?.Invoke();
					}
					return;
				}
			}
		}

		private void Update()
		{
			if (UnityEngine.Time.unscaledTime < _next)
			{
				return;
			}
			_next = UnityEngine.Time.unscaledTime + 0.1f;
			if (!File.Exists(s_file))
			{
				return;
			}
			string[] lines;
			try { lines = File.ReadAllLines(s_file); File.Delete(s_file); } catch { return; }
			const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
			foreach (string raw in lines)
			{
				string line = raw.Trim();
				if (line.Length == 0)
				{
					continue;
				}
				PieLoader.Log("dev: " + line);
				try
				{
					if (!s_guarded)
					{
						// Test games must not earn the player anything.
						s_guarded = true;
						var skip = new HarmonyLib.HarmonyMethod(typeof(DevDriver).GetMethod("Skip", BindingFlags.Static | BindingFlags.NonPublic));
						int guarded = 0;
						foreach (Assembly one in AppDomain.CurrentDomain.GetAssemblies())
						{
							foreach (string name in new[] { "Steamworks.SteamUserStats", "CPlayerInfoSteam", "CScoresSteam" })
							{
								Type steam = one.GetType(name);
								foreach (MethodInfo m in (steam == null) ? new MethodInfo[0] : steam.GetMethods(any))
								{
									if (m.DeclaringType == steam && (m.Name == "SetStat" || m.Name == "SetAchievement" || m.Name == "StoreStats" || m.Name == "UploadLeaderboardScore" || m.Name == "AddScore" || m.Name == "AddLocalScore" || m.Name == "SaveMyScores" || m.Name == "SaveMyScenarioCompletion" || m.Name == "SaveMyCheatCompletion"))
									{
										new HarmonyLib.Harmony("pie.access.dev").Patch(m, skip);
										guarded++;
									}
								}
							}
						}
						PieLoader.Log("guarded " + guarded);
					}
					if (line == "all-diseases")
					{
						// In memory only: what the game asks, not what it saves.
						Type steam = Type.GetType("CPlayerInfoSteam, Assembly-CSharp");
						foreach (MethodInfo m in steam.GetMethods(any))
						{
							if (m.ReturnType == typeof(bool) && m.Name.StartsWith("GetDiseaseUnlocked"))
							{
								new HarmonyLib.Harmony("pie.access.dev").Patch(m, new HarmonyLib.HarmonyMethod(typeof(DevDriver).GetMethod("Yes", BindingFlags.Static | BindingFlags.NonPublic)));
							}
						}
						continue;
					}
					if (line.StartsWith("dna "))
					{
						object player = Type.GetType("CGameManager, Assembly-CSharp").GetField("localPlayerInfo", any)?.GetValue(null) ?? Type.GetType("CGameManager, Assembly-CSharp").GetProperty("localPlayerInfo", any).GetValue(null, null);
						object disease = player.GetType().GetField("disease", any)?.GetValue(player) ?? player.GetType().GetProperty("disease", any).GetValue(player, null);
						disease.GetType().GetProperty("evoPoints", any).SetValue(disease, int.Parse(line.Substring(4)), null);
						continue;
					}
					if (line == "creator")
					{
						string exe = Path.Combine(Path.GetDirectoryName(s_file), "..\\ScenarioCreator\\PlagueIncSC.exe");
						System.Diagnostics.Process.Start(Path.GetFullPath(exe));
						continue;
					}
					if (line == "quit")
					{
						UnityEngine.Application.Quit();
						continue;
					}
					if (line.StartsWith("tree "))
					{
						// tree <type> [file]: the active objects under every active object of that type
						string[] p = line.Split(' ');
						Type root = null;
						foreach (Assembly one in AppDomain.CurrentDomain.GetAssemblies())
						{
							root = root ?? one.GetType(p[1]);
						}
						var text = new System.Text.StringBuilder();
						foreach (UnityEngine.Object found in UnityEngine.Object.FindObjectsOfType(root))
						{
							Tree(((UnityEngine.Component)found).transform, 0, text);
						}
						File.WriteAllText(p.Length > 2 ? p[2] : s_file + ".tree.txt", text.ToString());
						continue;
					}
					if (line.StartsWith("type "))
					{
						// type <text>: into the field being edited, then Enter
						Type input2 = null;
						foreach (Assembly one in AppDomain.CurrentDomain.GetAssemblies())
						{
							input2 = input2 ?? one.GetType("UIInput");
						}
						object edited = input2.GetField("selection").GetValue(null);
						if (edited == null)
						{
							PieLoader.Log("nothing is being edited");
							continue;
						}
						input2.GetProperty("value").SetValue(edited, line.Substring(5), null);
						// what the mod does on a real Enter
						foreach (Assembly one in AppDomain.CurrentDomain.GetAssemblies())
						{
							Type host = one.GetType("Accessibility.AccessibilityHost");
							if (host != null) host.GetMethod("CloseTextEntry", any).Invoke(null, new object[] { "Saved" });
						}
						continue;
					}
					if (line == "terms")
					{
						// every word the game swaps, by disease and by official scenario
						Type gm = null, res = null;
						foreach (Assembly one in AppDomain.CurrentDomain.GetAssemblies())
						{
							gm = gm ?? one.GetType("CGameManager");
							res = res ?? one.GetType("EncodedResources");
						}
						MethodInfo load = null;
						foreach (MethodInfo m in res.GetMethods(any))
						{
							if (m.Name == "Load" && m.GetParameters().Length == 2) load = m;
						}
						var paths = new System.Collections.Generic.List<string>();
						foreach (object d in Enum.GetValues(gm.Assembly.GetType("Disease").GetNestedType("EDiseaseType"))) paths.Add("Data/DiseaseStrings/" + d.ToString().ToLowerInvariant() + ".strings.txt");
						foreach (object s in (System.Collections.IEnumerable)gm.GetProperty("OfficialScenarios", any).GetValue(null, null))
						{
							string id = (string)s.GetType().GetField("id", any).GetValue(s);
							paths.Add("Data/OfficialScenarios/" + id + ".scenario/" + id + ".strings.txt");
						}
						var sb = new System.Text.StringBuilder();
						foreach (string path in paths)
						{
							object asset = null;
							try { asset = load.Invoke(null, new object[] { path, null }); } catch { }
							sb.Append("##### ").Append(path).Append('\n').Append(asset == null ? "" : (string)asset.GetType().GetProperty("text").GetValue(asset, null)).Append('\n');
						}
						File.WriteAllText(s_file + ".tree.txt", sb.ToString());
						continue;
					}
					if (line.StartsWith("foe "))
					{
						// foe <method> [args]: in a practice match, does what the network does when a person called Tester moves
						string[] f = line.Split(new[] { ' ' }, 4);
						Type gm = Type.GetType("CGameManager, Assembly-CSharp");
						object game = gm.GetField("game", any).GetValue(null);
						object theirs = game.GetType().GetMethod("GetTheirDisease", any).Invoke(game, null);
						Type infoType = Type.GetType("CPlayerInfoSteam, Assembly-CSharp");
						object info = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(infoType);
						infoType.GetField("name", any).SetValue(info, "Tester");
						infoType.GetField("disease", any).SetValue(info, theirs);
						theirs.GetType().GetProperty("evoPoints", any).SetValue(theirs, 200, null);
						object network = Type.GetType("CNetworkManager, Assembly-CSharp").GetField("network", any) != null ? Type.GetType("CNetworkManager, Assembly-CSharp").GetField("network", any).GetValue(null) : Type.GetType("CNetworkManager, Assembly-CSharp").GetProperty("network", any).GetValue(null, null);
						var players = (System.Collections.IList)network.GetType().GetProperty("PlayerInfos", any).GetValue(network, null);
						FieldInfo ai = game.GetType().GetField("IsAIGame", any);
						players.Insert(0, info);
						ai.SetValue(game, false);
						try
						{
							MethodInfo rpc = game.GetType().GetMethod(f[1], any);
							ParameterInfo[] pars = rpc.GetParameters();
							var args = new object[pars.Length];
							int text = 2;
							for (int i = 0; i < args.Length; i++)
							{
								Type t = pars[i].ParameterType;
								args[i] = t.Name == "IPlayerInfo" ? info : t == typeof(bool) ? f[text++] == "1" : t == typeof(string) ? f[text++] : t == typeof(int) && pars[i].Name.ToLower().EndsWith("id") ? int.Parse(f[text++]) : t == typeof(int) ? 1 : Activator.CreateInstance(t);
							}
							rpc.Invoke(game, args);
						}
						finally
						{
							ai.SetValue(game, true);
							players.Remove(info);
						}
						continue;
					}
					if (line.StartsWith("call "))
					{
						// call <game type> <method> [numbers]: on the first active object of that type
						string[] p = line.Split(' ');
						Type target = null;
						foreach (Assembly one in AppDomain.CurrentDomain.GetAssemblies())
						{
							target = target ?? one.GetType(p[1]);
						}
						object self = typeof(UnityEngine.MonoBehaviour).IsAssignableFrom(target) ? UnityEngine.Object.FindObjectOfType(target) : null;
						foreach (MethodInfo m in target.GetMethods(any))
						{
							ParameterInfo[] pars = m.GetParameters();
							if (m.Name == p[2] && pars.Length == p.Length - 3 && (pars.Length == 0 || pars[0].ParameterType.IsPrimitive || pars[0].ParameterType.IsEnum || pars[0].ParameterType == typeof(string)))
							{
								var args = new object[pars.Length];
								for (int i = 0; i < args.Length; i++)
								{
									Type t = pars[i].ParameterType;
									args[i] = t.IsEnum ? Enum.ToObject(t, int.Parse(p[i + 3])) : t == typeof(bool) ? p[i + 3] == "1" : Convert.ChangeType(p[i + 3], t);
								}
								PieLoader.Log("= " + m.Invoke(self, args));
								break;
							}
						}
						continue;
					}
					object core = s_mod.GetType("Accessibility.AccessibilityMgr").GetField("s_core", any).GetValue(null);
					if (line == "items" || line == "details" || line.StartsWith("go ") || line.StartsWith("press "))
					{
						Items(core.GetType().GetProperty("ActiveScreen", any).GetValue(core, null), line);
						continue;
					}
					object action = Enum.Parse(s_mod.GetType("PlagueIncAccess.Input.LogicalAction"), line);
					object input = core.GetType().GetProperty("Input", any).GetValue(core, null);
					var handlers = (Delegate)input.GetType().GetField("OnAction", any).GetValue(input);
					handlers.DynamicInvoke(action);
				}
				catch (Exception ex)
				{
					PieLoader.Log("dev failed: " + ex);
				}
			}
		}
	}
#endif
}
