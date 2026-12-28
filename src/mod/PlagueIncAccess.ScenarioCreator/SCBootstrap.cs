using System;
using System.Collections;
using System.IO;
using System.Reflection;
using Accessibility;
using PlagueIncAccess.Config;
using PlagueIncAccess.HarmonyPatches;
using PlagueIncAccess.Input;
using PlagueIncAccess.Plugin;
using PlagueIncAccess.ScreenReader;
using UnityEngine;

namespace PlagueIncAccess.ScenarioCreator;

public static class SCBootstrap
{
	private static bool s_initialised;

	private static AccessibilityCore s_core;

	private static GameObject s_host;

	private static object s_harmony;

	public static AccessibilityCore Core => s_core;

	public static bool Ready => s_core != null;

	public static void Initialize()
	{
		if (s_initialised)
		{
			return;
		}
		s_initialised = true;
		try
		{
			PIALog.Init(ResolveLogDirectory(), "PIE-access-SC.log");
		}
		catch
		{
		}
		PIALog.Info("=== PIE access " + PlagueIncAccessConstants.PIA_VERSION + " loading (Scenario Creator) ===");
		PIALog.Info("CWD: " + SafeCwd());
		try
		{
			AccessibilityUtils.DebugSink = delegate(string m)
			{
				PIALog.Info(m);
			};
			AccessibilityUtils.ErrorSink = delegate(string m)
			{
				PIALog.Error(m);
			};
			AccessibilityUtils.EnableLogs(enabled: true);
			Loc.Init();
			AccessibilityConfig config = new AccessibilityConfig();
			IScreenReaderBackend[] backends = new IScreenReaderBackend[4]
			{
				new NvdaBackend(),
				new TolkBackend(),
				new SapiBackend(),
				new NullBackend()
			};
			s_core = new AccessibilityCore(config, backends);
			AccessibilityMgr.AdoptCore(s_core);
			PIALog.Info("AccessibilityCore ready. Speech backend: " + s_core.Reader.Name);
			s_host = new GameObject("PIE access SC");
			UnityEngine.Object.DontDestroyOnLoad(s_host);
			s_host.AddComponent<AccessibilityHost>();
			s_host.AddComponent<AccessibleInputMgr>().Init(delegate(string m)
			{
				PIALog.Info(m);
			});
			InputContext inputContext = new InputContext("SC global");
			inputContext.Bind(291, LogicalAction.OpenAppMenu);
			s_core.Input.Push(inputContext);
			SCAppMenu.Attach(s_core);
			s_core.Input.OnAction += delegate(LogicalAction action)
			{
				try
				{
					if (action == LogicalAction.OpenAppMenu)
					{
						SCAppMenu.Toggle();
					}
					else
					{
						s_core.DispatchAction(action);
					}
				}
				catch (Exception e)
				{
					AccessibilityUtils.LogFatalError(e);
				}
			};
			BootstrapHarmony();
			SCScreenRouter.Attach(s_core);
			PIALog.Info("=== Scenario Creator init complete ===");
			s_core.Output("Plague Inc scenario creator, with accessibility " + PlagueIncAccessConstants.PIA_VERSION + ". Up and Down arrows move through a screen, Enter activates, Space reads the current item. F10 opens the scenario creator menu, for the editors and for saving.");
			SCScreenRouter.OnScreenChanged("startup");
			AccessibilityMgr.RunAfterDelay(0.5f, delegate
			{
				SCScreenRouter.OnScreenChanged("startup sweep");
			});
			AccessibilityMgr.RunAfterDelay(1.5f, delegate
			{
				SCScreenRouter.OnScreenChanged("startup sweep");
			});
		}
		catch (Exception ex)
		{
			PIALog.Error("SCBootstrap.Initialize failed: " + ex);
		}
	}

	private static void BootstrapHarmony()
	{
		try
		{
			Type type = Type.GetType("HarmonyLib.Harmony, 0Harmony", throwOnError: false);
			if (type == null)
			{
				PIALog.Warn("0Harmony not found next to the Scenario Creator; screen announcements will not work.");
				return;
			}
			s_harmony = Activator.CreateInstance(type, "pie.access.scenariocreator");
			MethodInfo method = type.GetMethod("CreateClassProcessor", new Type[1] { typeof(Type) });
			if (method == null)
			{
				PIALog.Warn("Harmony.CreateClassProcessor(Type) not available; screen announcements will not work.");
				return;
			}
			Type[] array = new Type[2]
			{
				typeof(SCUIManagerPatches),
				typeof(SCModalPatches)
			};
			foreach (Type type2 in array)
			{
				object obj = method.Invoke(s_harmony, new object[1] { type2 });
				if (obj == null)
				{
					PIALog.Warn("Harmony returned no class processor for " + type2.Name + ".");
					continue;
				}
				int num = ((obj.GetType().GetMethod("Patch", Type.EmptyTypes)?.Invoke(obj, null) is ICollection collection) ? collection.Count : (-1));
				PIALog.Info("Harmony ready: " + type2.Name + " applied (" + ((num >= 0) ? (num + " method(s)") : "count unknown") + ").");
			}
		}
		catch (Exception ex)
		{
			PIALog.Error("BootstrapHarmony failed: " + ex.Message);
		}
	}

	private static string ResolveLogDirectory()
	{
		string app = ModHealth.AppFolder();
		if (!string.IsNullOrEmpty(app))
		{
			return app;
		}
		try
		{
			string directoryName = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
			for (int i = 0; i < 4; i++)
			{
				if (string.IsNullOrEmpty(directoryName))
				{
					break;
				}
				if (File.Exists(Path.Combine(directoryName, "PlagueIncSC.exe")))
				{
					return directoryName;
				}
				directoryName = Path.GetDirectoryName(directoryName);
			}
		}
		catch
		{
		}
		return SafeCwd();
	}

	private static string SafeCwd()
	{
		try
		{
			return Directory.GetCurrentDirectory();
		}
		catch
		{
			return ".";
		}
	}
}
