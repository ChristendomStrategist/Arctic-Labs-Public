using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using PlagueIncAccess;
using PlagueIncAccess.Config;
using PlagueIncAccess.HarmonyPatches;
using PlagueIncAccess.Input;
using PlagueIncAccess.Menu;
using PlagueIncAccess.Plugin;
using PlagueIncAccess.Plugin.Binders;
using PlagueIncAccess.ScreenReader;
using PlagueIncAccess.Speech;
using UnityEngine;

namespace Accessibility;

public static class AccessibilityMgr
{
	public sealed class NewsEntry
	{
		public string Text;

		public int Day;

		public DateTime WallClock;
	}

	private static AccessibilityCore s_core;

	private static bool s_scenarioCreatorMode;

	private static GameObject s_host;

	private static bool s_initialized;

	private static bool s_gameReady;

	private static string s_lastScreenName;

	private static readonly Dictionary<string, IScreenBinder> s_binders = new Dictionary<string, IScreenBinder>(StringComparer.Ordinal);

	private static readonly HashSet<string> s_silentParentScreens = new HashSet<string>(StringComparer.Ordinal)
	{
		"CMainMenuScreen", "CGSScreen", "CPauseScreen", "CHUDAbilitySubScreen", "CHUDContextSubScreen", "CHUDCureContextSubScreen", "CHUDSimianContextSubScreen", "CHUDXenolithContextSubScreen", "CHUDNecroaSubScreen", "CHUDGemSubScreen",
		"CHUDAbilitiesHelpSubScreen", "CHUDGemsHelpSubScreen", "CDiseaseBodySubScreen", "CDiseaseControlSubScreen", "CDiseaseGraphSubScreen", "CDiseaseTechOverviewSubScreen", "CDiseaseCureCountrySubScreen", "CCountryGraphSubScreen", "CMiniMapControllerSubScreen", "CMultiplayerScreen",
		"CGraphScreen", "CEvolutionHistorySubScreen", "CMPEvolutionHistorySubScreen", "CTechTreeSubScreen", "CUpgradeSubScreen",
		// Panels that sit beside the game in a multiplayer match. They are read as events, never focused.
		"CChatOverlay", "MultiplayerData_Overlay", "CPopupOverlay", "MultiplayerEventsPopup", "LobbyPlagueEditorMenuItem", "LobbyPlayerPlagueDetailsUI"
	};

	private static IScreenBinder s_activeBinder;

	private static MonoBehaviour s_activeInstance;

	private static IScreenBinder s_backgroundBinder;

	private static MonoBehaviour s_backgroundInstance;

	private static readonly HashSet<string> s_overlayScreens = new HashSet<string>(StringComparer.Ordinal) { "CPauseMainSubScreen", "CPauseMPSubScreen", "CCountryScreen", "CCountryScreenCure", "CCountryScreenApe", "CCountryScreenMP", "CCountryGraphSubScreen", "CDiseaseScreen", "CTechTreeSubScreen", "CUpgradeSubScreen" };

	private static readonly HashSet<string> s_backgroundScreens = new HashSet<string>(StringComparer.Ordinal) { "CWorldScreen", "CWorldScreenCure", "CWorldScreenApe", "CWorldScreenMP", "CCountrySelect", "CCountrySelectCure", "CHUDScreen" };

	private static HudInfoHotkeys s_hudHotkeys;

	private static AccessibleInputMgr s_inputMgr;

	private static object s_unityExplorer;

	internal static PropertyInfo s_ueShowMenuProp;

	internal static bool s_ueLastShownState;

	public static object s_harmony;

	private static float s_lastStaleRebindAt;

	private static MonoBehaviour s_lastSetActiveScreen;

	private static bool s_lastSetActiveState;

	private static DateTime s_lastSetActiveAt = DateTime.MinValue;

	private static readonly List<KeyValuePair<IScreenBinder, MonoBehaviour>> s_overlayBinderStack = new List<KeyValuePair<IScreenBinder, MonoBehaviour>>();

	private static readonly HashSet<string> s_semanticOverlayTypes = new HashSet<string>(StringComparer.Ordinal) { "CConfirmOverlay" };

	private static readonly HashSet<string> s_unboundAnnounced = new HashSet<string>(StringComparer.Ordinal);

	private static int s_lastDay = int.MinValue;

	private static int s_lastDna = int.MinValue;

	private static TutorialPopupUI s_tutorialUi;

	private static MonoBehaviour s_tutorialOverlay;

	private static int s_tutorialSeq;

	public static readonly NotificationBuffer Notifications = new NotificationBuffer();

	private static readonly List<(float when, Action act)> s_delayedActions = new List<(float, Action)>();

	private static readonly string[] s_dismissMethodNames = new string[14]
	{
		"OnMessageAction", "OnMessageClose", "APressed", "OnClickContinue", "OnClickConfirm", "OnClickOK", "OnClickYes", "OnClickClose", "OnClickDismiss", "Continue",
		"Confirm", "Dismiss", "Close", "Hide"
	};

	private static object s_lastPreviewedTech;

	private static object s_lastUpgradeTech;

	private static object s_lastContextCountry;

	private const int NEWS_BUFFER_MAX = 200;

	private static readonly LinkedList<NewsEntry> s_newsBuffer = new LinkedList<NewsEntry>();

	private static readonly Dictionary<string, string> s_locCache = new Dictionary<string, string>(StringComparer.Ordinal);

	private static readonly Dictionary<string, Type> s_findTypeCache = new Dictionary<string, Type>(StringComparer.Ordinal);

	private static bool s_autoPopBubbles = false;

	private static bool s_autoPopPending = false;

	private static DateTime s_lastBubbleAnnounceAt = DateTime.MinValue;

	private static readonly HashSet<int> s_announcedBubbleIds = new HashSet<int>();

	internal static bool OverlayStackEnabled
	{
		get
		{
			if (s_core != null && s_core.Config != null)
			{
				return s_core.Config.ExperimentalOverlayStack;
			}
			return false;
		}
	}

	internal static IScreenBinder CurrentBinder => s_activeBinder;

	public static bool AutoPopEnabled => s_autoPopBubbles;

	public static AccessibilityCore Core => s_core;

	internal static bool ScenarioCreatorMode => s_scenarioCreatorMode;

	public static event Action<MonoBehaviour> OnWorldCountryListReady;

	internal static void AdoptCore(AccessibilityCore core)
	{
		if (core != null && s_core == null)
		{
			s_core = core;
			s_initialized = true;
			s_scenarioCreatorMode = true;
		}
	}

	private static bool IsMultiplayerGameNow()
	{
		try
		{
			Type type = FindType("CGameManager");
			PropertyInfo propertyInfo = type?.GetProperty("IsMultiplayerGame", BindingFlags.Static | BindingFlags.Public);
			if (propertyInfo != null)
			{
				return Convert.ToBoolean(propertyInfo.GetValue(null, null));
			}
			FieldInfo fieldInfo = type?.GetField("IsMultiplayerGame", BindingFlags.Static | BindingFlags.Public);
			if (fieldInfo != null)
			{
				return Convert.ToBoolean(fieldInfo.GetValue(null));
			}
		}
		catch
		{
		}
		return false;
	}

	public static void DumpScreenTreeNow()
	{
		try
		{
			s_hudHotkeys?.DumpScreenTree();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static void Initialize()
	{
		if (s_initialized)
		{
			return;
		}
		s_initialized = true;
		try
		{
			string text = null;
			string text2 = null;
			try
			{
				List<string> list = new List<string>();
				list.Add(ModHealth.AppFolder());
				try
				{
					list.Add(Directory.GetCurrentDirectory());
				}
				catch
				{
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
						list.Add(directoryName);
						directoryName = Path.GetDirectoryName(directoryName);
					}
				}
				catch
				{
				}
				foreach (string item in list)
				{
					try
					{
						if (!string.IsNullOrEmpty(item))
						{
							if (text == null && File.Exists(Path.Combine(item, "pia-debug.txt")))
							{
								text = item;
							}
							if (text2 == null && File.Exists(Path.Combine(item, "PlagueIncEvolved.exe")))
							{
								text2 = item;
							}
						}
					}
					catch
					{
					}
				}
			}
			catch
			{
			}
			PIALog.Init(text ?? text2);
		}
		catch
		{
		}
		PIALog.Info("=== PIE access " + PlagueIncAccessConstants.PIA_VERSION + " loading ===");
		PIALog.Info("CWD: " + Directory.GetCurrentDirectory());
		PIALog.Info("Game version: " + Application.version + ", Unity " + Application.unityVersion + ", mod folder: " + ModHealth.ModFolder());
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
			PIALog.Info("Config loaded. Building screen-reader backend chain...");
			IScreenReaderBackend[] array = new IScreenReaderBackend[4]
			{
				new NvdaBackend(),
				new TolkBackend(),
				new SapiBackend(),
				new NullBackend()
			};
			PIALog.Info($"Backends constructed ({array.Length}). Selecting one that initialises...");
			s_core = new AccessibilityCore(config, array);
			PIALog.Info("AccessibilityCore ready. Speech backend: " + s_core.Reader.Name);
			s_host = new GameObject("PIE access");
			UnityEngine.Object.DontDestroyOnLoad(s_host);
			s_host.AddComponent<AccessibilityHost>();
			s_inputMgr = s_host.AddComponent<AccessibleInputMgr>();
			s_host.AddComponent<GameStatePoller>();
			s_inputMgr.Init(delegate(string m)
			{
				PIALog.Info(m);
			});
			PIALog.Info("Host MonoBehaviour + AccessibleInputMgr attached.");
			s_hudHotkeys = new HudInfoHotkeys(s_core);
			PIALog.Info("HudInfoHotkeys F2-F7 wired.");
			s_core.Input.OnAction += delegate(LogicalAction action)
			{
				try
				{
					s_core.DispatchAction(action);
				}
				catch (Exception e)
				{
					AccessibilityUtils.LogFatalError(e);
				}
			};
			TryBootstrapHarmony();
			PIALog.Info("UnityExplorer bootstrap skipped (RELEASE_MODE).");
			RegisterBinders();
			PIALog.Info($"{s_binders.Count} binders registered.");
			PIALog.Info("=== Init complete ===");
			if (OverlayStackEnabled)
			{
				PIALog.Info("EXPERIMENTAL overlay stack is ON (config.json → ExperimentalOverlayStack).");
				try
				{
					s_core.Output("Experimental overlay mode is on.");
					return;
				}
				catch
				{
					return;
				}
			}
		}
		catch (Exception e2)
		{
			PIALog.Error("FATAL Initialize", e2);
			AccessibilityUtils.LogFatalError(e2);
		}
	}

	private static void RegisterBinders()
	{
		IScreenBinder[] array = new IScreenBinder[]
		{
			new MainMenuBinder(),
			new DiseaseSelectBinder(),
			new DifficultyBinder(),
			new WorldMapBinder(),
			new CountrySelectBinder(),
			new CountryScreenBinder(),
			new DiseaseScreenBinder(),
			new HUDScreenBinder(),
			new EndGameScreenBinder(),
			new PauseMainBinder(),
			new MultiplayerPauseBinder(),
			new OptionsBinder(),
			new SettingsOverlayBinder(),
			new HelpBinder(),
			new HowToPlayBinder(),
			new MultiplayerGameModeBinder(),
			new MultiplayerLobbyBinder(),
			new PlagueEditorBinder(),
			new DiseaseStatsBinder(),
			new AchievementsBinder(),
			new CreditsBinder(),
			new ScoresBinder(),
			new StatsBinder(),
			new NewGameBinder(),
			new LoadGameBinder(),
			new CustomScenariosBinder(),
			new GeneScreenBinder(),
			new NameScreenBinder(),
			new OutbreakLoadoutBinder(),
			new OutbreakBinder(),
			new PauseSaveBinder(),
			new GenericButtonBinder("CMainMultiSubScreen", "Multiplayer"),
			new LicensesBinder("CMainPrivacySubScreen"),
			new GenericButtonBinder("CScenarioReportSubScreen", "Scenario Report"),
			new OutbreakRewardsBinder(),
			new OutbreakRewardsListBinder(),
			new DiseaseXBinder(),
			new GenericButtonBinder("CMainAboutSubScreen", "About"),
			new GenericButtonBinder("CMainReportSubScreen", "Report a Problem"),
			new SpeedRunBinder(),
			new MultiplayerResultBinder(),
			new MultiplayerEndBinder(),
			new HowToPlayBinder("MultiplayerHowToPlaySubScreen", "How to play multiplayer"),
			new GenericButtonBinder("MultiplayerPrototypeScreen", "Multiplayer Prototype"),
			new GenericButtonBinder("SinglePlayerGraphScreen", "Single-player Graph"),
			new GenericButtonBinder("MultiPlayerGraphScreen", "Multiplayer Graph"),
			new GenericButtonBinder("StatsLeaderboardsSelectScreen", "Leaderboards Select"),
			new GenericButtonBinder("MerchandiseScreen", "Merchandise"),
			new ConfirmOverlayBinder("CConfirmImageOverlay"),
			new GenericButtonBinder("CConfirmLocalisationOverlay", "Language Confirmation"),
			new GenericButtonBinder("XenolithDLCPopup", "Xenolith DLC"),
			new GenericButtonBinder("DynamicPopupItem", "Dynamic News"),
			new ConfirmOverlayBinder(),
			new ResultScreenBinder(),
			new OfficialScenariosBinder(),
			new GraphScreenBinder(),
			new GraphScreenBinder("SinglePlayerGraphScreen"),
			new GraphScreenBinder("MultiPlayerGraphScreen", "Multiplayer graphs"),
			new CheatOverlayBinder(),
			new LicensesBinder()
		};
		foreach (IScreenBinder screenBinder in array)
		{
			if (!string.IsNullOrEmpty(screenBinder.TargetTypeName))
			{
				s_binders[screenBinder.TargetTypeName] = screenBinder;
			}
		}
	}

	public static void OnUiShown(MonoBehaviour screen)
	{
		OnScreenSetActive(screen, active: true);
	}

	public static void OnUiHidden(MonoBehaviour screen)
	{
		OnScreenSetActive(screen, active: false);
	}

	private static void TryBootstrapUnityExplorer()
	{
		try
		{
			Type type = Type.GetType("UnityExplorer.ExplorerStandalone, UnityExplorer.STANDALONE.Mono", throwOnError: false) ?? FindLoadedType("ExplorerStandalone");
			if (type == null)
			{
				PIALog.Info("UnityExplorer not installed — skipping (drop UnityExplorer.STANDALONE.Mono.dll + UniverseLib.Mono.dll in Managed/ to enable).");
				return;
			}
			MethodInfo method = type.GetMethod("CreateInstance", BindingFlags.Static | BindingFlags.Public, null, Type.EmptyTypes, null);
			if (method == null)
			{
				PIALog.Warn("UnityExplorer: CreateInstance() (no-arg) method not found — incompatible build?");
				return;
			}
			NeutraliseUnityCrashPrevention();
			NeutraliseExtraUnityExplorerSixArgCalls();
			s_unityExplorer = method.Invoke(null, null);
			PIALog.Info("UnityExplorer bootstrap OK.");
			TryRebindUnityExplorerToggle();
			CacheUnityExplorerVisibilityProbe();
			try
			{
				EventInfo @event = type.GetEvent("OnLog", BindingFlags.Static | BindingFlags.Public);
				if (@event != null && @event.EventHandlerType != null)
				{
					MethodInfo method2 = typeof(AccessibilityMgr).GetMethod("UnityExplorerLogBridge", BindingFlags.Static | BindingFlags.NonPublic);
					Delegate handler = Delegate.CreateDelegate(@event.EventHandlerType, method2);
					@event.AddEventHandler(null, handler);
					PIALog.Info("UnityExplorer log bridge wired — UE messages now appear in PIE-access.log.");
				}
			}
			catch (Exception ex)
			{
				PIALog.Info("UnityExplorer log bridge skipped: " + ex.Message);
			}
		}
		catch (Exception innerException)
		{
			int num = 0;
			while (innerException != null && num < 10)
			{
				PIALog.Error("UnityExplorer bootstrap failed [depth " + num + ", " + innerException.GetType().Name + "]: " + innerException.Message);
				if (!string.IsNullOrEmpty(innerException.StackTrace))
				{
					string text = innerException.StackTrace.Split('\n')[0];
					PIALog.Error("  Stack[" + num + "]: " + text);
				}
				innerException = innerException.InnerException;
				num++;
			}
			s_unityExplorer = null;
		}
	}

	private static void UnityExplorerLogBridge(string message, object logType)
	{
		try
		{
			PIALog.Info("[UE] " + message);
		}
		catch
		{
		}
	}

	public static bool UnityCrashPreventionSkipPrefix()
	{
		return false;
	}

	public static Exception SwallowExceptionFinalizer(Exception __exception)
	{
		return null;
	}

	private static void NeutraliseUnityCrashPrevention()
	{
		try
		{
			if (s_harmony == null)
			{
				PIALog.Info("UE pre-patch skipped: HarmonyX not bootstrapped.");
				return;
			}
			Type type = Type.GetType("UnityExplorer.Runtime.UnityCrashPrevention, UnityExplorer.STANDALONE.Mono", throwOnError: false) ?? FindLoadedType("UnityCrashPrevention");
			if (type == null)
			{
				PIALog.Info("UE pre-patch skipped: UnityCrashPrevention type not found.");
				return;
			}
			MethodInfo method = type.GetMethod("Init", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (method == null)
			{
				PIALog.Info("UE pre-patch skipped: UnityCrashPrevention.Init method not found.");
				return;
			}
			Type type2 = Type.GetType("HarmonyLib.HarmonyMethod, 0Harmony", throwOnError: false);
			if (type2 == null)
			{
				PIALog.Info("UE pre-patch skipped: HarmonyMethod type not resolvable.");
				return;
			}
			MethodInfo method2 = typeof(AccessibilityMgr).GetMethod("UnityCrashPreventionSkipPrefix", BindingFlags.Static | BindingFlags.Public);
			ConstructorInfo constructor = type2.GetConstructor(new Type[1] { typeof(MethodInfo) });
			if (constructor == null)
			{
				PIALog.Info("UE pre-patch skipped: HarmonyMethod(MethodInfo) ctor not found.");
				return;
			}
			object obj = constructor.Invoke(new object[1] { method2 });
			Type type3 = s_harmony.GetType();
			MethodInfo methodInfo = null;
			MethodInfo[] methods = type3.GetMethods(BindingFlags.Instance | BindingFlags.Public);
			foreach (MethodInfo methodInfo2 in methods)
			{
				if (!(methodInfo2.Name != "Patch"))
				{
					ParameterInfo[] parameters = methodInfo2.GetParameters();
					if (parameters.Length >= 2 && typeof(MethodBase).IsAssignableFrom(parameters[0].ParameterType) && !(parameters[1].ParameterType != type2))
					{
						methodInfo = methodInfo2;
						break;
					}
				}
			}
			if (methodInfo == null)
			{
				PIALog.Info("UE pre-patch skipped: Harmony.Patch(MethodBase, HarmonyMethod, ...) not found.");
				return;
			}
			ParameterInfo[] parameters2 = methodInfo.GetParameters();
			object[] array = new object[parameters2.Length];
			array[0] = method;
			array[1] = obj;
			for (int j = 2; j < parameters2.Length; j++)
			{
				array[j] = null;
			}
			methodInfo.Invoke(s_harmony, array);
			PIALog.Info("UE pre-patch OK: UnityCrashPrevention.Init now no-ops.");
		}
		catch (Exception e)
		{
			PIALog.Error("UE pre-patch failed", e);
		}
	}

	private static void NeutraliseExtraUnityExplorerSixArgCalls()
	{
		try
		{
			if (s_harmony != null)
			{
				PatchUETargetWithSkipPrefix("UnityExplorer.UI.Widgets.TimeScaleWidget", ctor: true, null);
				PatchUETargetWithSwallowFinalizer("UnityExplorer.UI.UIManager", "Update");
			}
		}
		catch (Exception e)
		{
			PIALog.Error("Extra UE neutralise", e);
		}
	}

	private static void PatchUETargetWithSkipPrefix(string typeName, bool ctor, string methodName)
	{
		try
		{
			Type type = Type.GetType(typeName + ", UnityExplorer.STANDALONE.Mono", throwOnError: false) ?? FindLoadedType(typeName.Substring(typeName.LastIndexOf('.') + 1));
			if (type == null)
			{
				PIALog.Info("UE extra patch: type not found, " + typeName);
				return;
			}
			MethodBase methodBase = (ctor ? ((MethodBase)type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault()) : ((MethodBase)type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)));
			if (methodBase == null)
			{
				PIALog.Info("UE extra patch: " + (ctor ? "ctor" : methodName) + " not found on " + typeName);
				return;
			}
			MethodInfo method = typeof(AccessibilityMgr).GetMethod("UnityCrashPreventionSkipPrefix", BindingFlags.Static | BindingFlags.Public);
			InvokeHarmonyPatch(methodBase, method, null);
			PIALog.Info("UE extra patch OK: " + typeName + " " + (ctor ? "ctor" : methodName) + " → skip-prefix.");
		}
		catch (Exception e)
		{
			PIALog.Error("UE extra patch (skip)", e);
		}
	}

	private static void PatchUETargetWithSwallowFinalizer(string typeName, string methodName)
	{
		try
		{
			Type type = Type.GetType(typeName + ", UnityExplorer.STANDALONE.Mono", throwOnError: false) ?? FindLoadedType(typeName.Substring(typeName.LastIndexOf('.') + 1));
			if (type == null)
			{
				PIALog.Info("UE extra patch: type not found, " + typeName);
				return;
			}
			MethodInfo method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (method == null)
			{
				PIALog.Info("UE extra patch: " + methodName + " not on " + typeName);
				return;
			}
			MethodInfo method2 = typeof(AccessibilityMgr).GetMethod("SwallowExceptionFinalizer", BindingFlags.Static | BindingFlags.Public);
			InvokeHarmonyPatch(method, null, method2);
			PIALog.Info("UE extra patch OK: " + typeName + "." + methodName + " → swallow-finalizer.");
		}
		catch (Exception e)
		{
			PIALog.Error("UE extra patch (swallow)", e);
		}
	}

	private static void InvokeHarmonyPatch(MethodBase target, MethodInfo prefix, MethodInfo finalizer)
	{
		try
		{
			if (s_harmony == null || target == null || (prefix == null && finalizer == null))
			{
				return;
			}
			Type type = Type.GetType("HarmonyLib.HarmonyMethod, 0Harmony", throwOnError: false);
			if (type == null)
			{
				return;
			}
			ConstructorInfo constructor = type.GetConstructor(new Type[1] { typeof(MethodInfo) });
			object obj = ((prefix != null) ? constructor.Invoke(new object[1] { prefix }) : null);
			object obj2 = ((finalizer != null) ? constructor.Invoke(new object[1] { finalizer }) : null);
			MethodInfo methodInfo = null;
			MethodInfo[] methods = s_harmony.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public);
			foreach (MethodInfo methodInfo2 in methods)
			{
				if (!(methodInfo2.Name != "Patch"))
				{
					ParameterInfo[] parameters = methodInfo2.GetParameters();
					if (parameters.Length >= 2 && typeof(MethodBase).IsAssignableFrom(parameters[0].ParameterType) && !(parameters[1].ParameterType != type))
					{
						methodInfo = methodInfo2;
						break;
					}
				}
			}
			if (methodInfo == null)
			{
				PIALog.Info("UE extra patch: Patch(...) overload not found");
				return;
			}
			ParameterInfo[] parameters2 = methodInfo.GetParameters();
			object[] array = new object[parameters2.Length];
			array[0] = target;
			array[1] = obj;
			for (int j = 2; j < parameters2.Length; j++)
			{
				array[j] = null;
			}
			if (obj2 != null && parameters2.Length >= 5)
			{
				array[4] = obj2;
			}
			methodInfo.Invoke(s_harmony, array);
		}
		catch (Exception e)
		{
			PIALog.Error("InvokeHarmonyPatch", e);
		}
	}

	public static void PollUnityExplorerVisibility()
	{
		if (s_ueShowMenuProp == null || s_core == null)
		{
			return;
		}
		try
		{
			if (s_ueShowMenuProp.GetValue(null, null) is bool flag && flag != s_ueLastShownState)
			{
				s_ueLastShownState = flag;
				s_core.Output(flag ? "Unity Explorer overlay shown." : "Unity Explorer overlay hidden.", SpeechPriority.UI, null, interrupt: true);
				PIALog.Info("UE overlay state changed: shown=" + flag);
			}
		}
		catch
		{
		}
	}

	private static void CacheUnityExplorerVisibilityProbe()
	{
		try
		{
			Type type = Type.GetType("UnityExplorer.UI.UIManager, UnityExplorer.STANDALONE.Mono", throwOnError: false) ?? FindLoadedType("UIManager");
			if (type == null)
			{
				PIALog.Info("UE visibility probe: UIManager type not found.");
				return;
			}
			s_ueShowMenuProp = type.GetProperty("ShowMenu", BindingFlags.Static | BindingFlags.Public);
			if (s_ueShowMenuProp == null)
			{
				if (type.GetField("ShowMenu", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) != null)
				{
					PIALog.Info("UE visibility probe: ShowMenu is a field, not property — falling back.");
				}
				else
				{
					PIALog.Info("UE visibility probe: ShowMenu accessor not found.");
				}
			}
			else
			{
				PIALog.Info("UE visibility probe wired — overlay open/close will be announced.");
			}
		}
		catch (Exception ex)
		{
			PIALog.Info("UE visibility probe failed: " + ex.Message);
		}
	}

	private static void TryRebindUnityExplorerToggle()
	{
		try
		{
			Type type = Type.GetType("UnityExplorer.Config.ConfigManager, UnityExplorer.STANDALONE.Mono", throwOnError: false) ?? FindLoadedType("ConfigManager");
			if (type == null)
			{
				PIALog.Info("UE config rebind skipped: ConfigManager type not found.");
				return;
			}
			FieldInfo fieldInfo = null;
			FieldInfo[] fields = type.GetFields(BindingFlags.Static | BindingFlags.Public);
			foreach (FieldInfo fieldInfo2 in fields)
			{
				string text = fieldInfo2.Name.ToLowerInvariant();
				if (text.Contains("master") && text.Contains("toggle"))
				{
					fieldInfo = fieldInfo2;
					break;
				}
			}
			if (fieldInfo == null)
			{
				PIALog.Info("UE config rebind skipped: Master_Toggle field not found.");
				return;
			}
			object value = fieldInfo.GetValue(null);
			if (value == null)
			{
				PIALog.Info("UE config rebind skipped: ConfigElement is null (init not run?).");
				return;
			}
			PropertyInfo property = value.GetType().GetProperty("Value");
			if (property == null || !property.CanWrite)
			{
				PIALog.Info("UE config rebind skipped: Value property not writable.");
				return;
			}
			property.SetValue(value, KeyCode.BackQuote, null);
			PIALog.Info("UnityExplorer master-toggle bound to BackQuote (the ` key).");
		}
		catch (Exception e)
		{
			PIALog.Error("UE config rebind failed", e);
		}
	}

	private static Type FindLoadedType(string simpleName)
	{
		Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
		foreach (Assembly assembly in assemblies)
		{
			Type[] types;
			try
			{
				types = assembly.GetTypes();
			}
			catch (ReflectionTypeLoadException ex)
			{
				types = ex.Types;
			}
			catch
			{
				continue;
			}
			if (types == null)
			{
				continue;
			}
			Type[] array = types;
			foreach (Type type in array)
			{
				if (!(type == null) && type.Name == simpleName)
				{
					return type;
				}
			}
		}
		return null;
	}

	private static bool HasAnyTarget(Type patchClass)
	{
		try
		{
			MethodInfo method = patchClass.GetMethod("TargetMethods", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
			if (method == null || method.GetParameters().Length != 0)
			{
				return true;
			}
			if (!(method.Invoke(null, null) is IEnumerable enumerable))
			{
				return true;
			}
			foreach (object item in enumerable)
			{
				if (item != null)
				{
					return true;
				}
			}
			return false;
		}
		catch
		{
			return true;
		}
	}

	private static void TryBootstrapHarmony()
	{
		try
		{
			Type type = Type.GetType("HarmonyLib.Harmony, 0Harmony", throwOnError: false);
			if (type == null)
			{
				PIALog.Error("0Harmony.dll not loaded, so the mod cannot hook the game.");
				ModHealth.Report("HARMONY NOT LOADED");
				return;
			}
			s_harmony = type.GetConstructor(new Type[1] { typeof(string) })?.Invoke(new object[1] { "plague-inc-access" });
			if (s_harmony == null)
			{
				PIALog.Info("Harmony ctor returned null.");
				return;
			}
			int num = 0;
			int num2 = 0;
			try
			{
				MethodInfo method = type.GetMethod("CreateClassProcessor", new Type[1] { typeof(Type) });
				MethodInfo methodInfo = (method?.ReturnType)?.GetMethod("Patch");
				if (method == null || methodInfo == null)
				{
					type.GetMethod("PatchAll", new Type[1] { typeof(Assembly) })?.Invoke(s_harmony, new object[1] { typeof(AccessibilityMgr).Assembly });
					num = -1;
				}
				else
				{
					Type[] types = typeof(AccessibilityMgr).Assembly.GetTypes();
					foreach (Type type2 in types)
					{
						try
						{
							bool flag = false;
							object[] customAttributes = type2.GetCustomAttributes(inherit: false);
							foreach (object obj in customAttributes)
							{
								if (obj != null && obj.GetType().Name == "HarmonyPatch")
								{
									flag = true;
									break;
								}
							}
							if (flag && !HasAnyTarget(type2))
							{
								PIALog.Info("Harmony patch '" + type2.Name + "' has no targets on this build — not applicable.");
							}
							else if (flag)
							{
								object obj2 = method.Invoke(s_harmony, new object[1] { type2 });
								methodInfo.Invoke(obj2, null);
								num++;
							}
						}
						catch (Exception ex)
						{
							num2++;
							Exception ex2 = ex.InnerException ?? ex;
							PIALog.Warn("Harmony patch '" + type2.Name + "' skipped: " + ex2.Message);
							ModHealth.Report("PATCH FAILED: " + type2.Name + ": " + ex2.Message);
						}
					}
				}
			}
			catch (Exception e)
			{
				PIALog.Error("Harmony per-class enumeration failed", e);
			}
			PIALog.Info($"HarmonyX bootstrap OK. {num} patches applied" + ((num2 > 0) ? (", " + num2 + " skipped.") : "."));
			try
			{
				HarmonyProbe.RunProbe();
			}
			catch (Exception e2)
			{
				PIALog.Error("Harmony probe", e2);
			}
		}
		catch (Exception innerException)
		{
			int num3 = 0;
			while (innerException != null && num3 < 10)
			{
				PIALog.Error($"HarmonyX bootstrap failed [depth {num3}, {innerException.GetType().Name}]: {innerException.Message}");
				if (!string.IsNullOrEmpty(innerException.StackTrace))
				{
					PIALog.Error($"  Stack[{num3}]: " + innerException.StackTrace.Split('\n')[0]);
				}
				innerException = innerException.InnerException;
				num3++;
			}
			s_harmony = null;
		}
	}

	public static bool HasHealthyActiveScreen()
	{
		try
		{
			if (s_core == null || s_activeBinder == null || s_activeInstance == null)
			{
				return false;
			}
			return (bool)s_activeInstance && s_activeInstance.isActiveAndEnabled;
		}
		catch
		{
			return false;
		}
	}

	public static void ForceRebindActiveScreen()
	{
		if (s_scenarioCreatorMode || s_core == null)
		{
			return;
		}
		try
		{
			if (s_backgroundBinder != null && s_backgroundInstance != null)
			{
				bool flag = false;
				try
				{
					flag = (bool)s_backgroundInstance && s_backgroundInstance.isActiveAndEnabled;
				}
				catch
				{
				}
				if (flag)
				{
					try
					{
						s_activeBinder?.Unbind();
					}
					catch (Exception e)
					{
						AccessibilityUtils.LogFatalError(e);
					}
					s_activeBinder = s_backgroundBinder;
					s_activeInstance = s_backgroundInstance;
					PIALog.Info("ForceRebindActiveScreen: re-bound background " + s_backgroundInstance.GetType().Name);
					try
					{
						s_backgroundBinder.Bind(s_core, s_backgroundInstance);
						return;
					}
					catch (Exception e2)
					{
						AccessibilityUtils.LogFatalError(e2);
						return;
					}
				}
			}
			List<KeyValuePair<string, IScreenBinder>> list = new List<KeyValuePair<string, IScreenBinder>>(s_binders.Count);
			foreach (KeyValuePair<string, IScreenBinder> s_binder in s_binders)
			{
				list.Add(s_binder);
			}
			PIALog.Info("ForceRebindActiveScreen: scanning " + list.Count + " registered binders.");
			Dictionary<string, MonoBehaviour> dictionary = new Dictionary<string, MonoBehaviour>(StringComparer.Ordinal);
			try
			{
				MonoBehaviour[] array = PlagueIncAccess.SceneFind.All<MonoBehaviour>();
				if (array != null)
				{
					MonoBehaviour[] array2 = array;
					foreach (MonoBehaviour monoBehaviour in array2)
					{
						if (monoBehaviour == null)
						{
							continue;
						}
						bool isActiveAndEnabled;
						try
						{
							isActiveAndEnabled = monoBehaviour.isActiveAndEnabled;
						}
						catch
						{
							continue;
						}
						if (isActiveAndEnabled)
						{
							string name = monoBehaviour.GetType().Name;
							if (!dictionary.ContainsKey(name))
							{
								dictionary[name] = monoBehaviour;
							}
						}
					}
				}
			}
			catch (Exception e3)
			{
				AccessibilityUtils.LogFatalError(e3);
			}
			foreach (KeyValuePair<string, IScreenBinder> item in list)
			{
				string key = item.Key;
				IScreenBinder value = item.Value;
				if (string.IsNullOrEmpty(key) || value == null || key == "CConfirmOverlay" || key == "CChatOverlay" || IsOverlayBinder(value) || !dictionary.TryGetValue(key, out var value2) || value2 == null)
				{
					continue;
				}
				UnityEngine.Object[] array3 = new UnityEngine.Object[1] { value2 };
				foreach (UnityEngine.Object @object in array3)
				{
					try
					{
						if (@object == null)
						{
							continue;
						}
						MonoBehaviour monoBehaviour2 = (MonoBehaviour)((@object is MonoBehaviour) ? @object : null);
						if (monoBehaviour2 == null)
						{
							continue;
						}
						bool isActiveAndEnabled2;
						try
						{
							isActiveAndEnabled2 = monoBehaviour2.isActiveAndEnabled;
						}
						catch
						{
							goto end_IL_0248;
						}
						if (!isActiveAndEnabled2)
						{
							continue;
						}
						try
						{
							s_activeBinder?.Unbind();
						}
						catch (Exception e4)
						{
							AccessibilityUtils.LogFatalError(e4);
						}
						s_activeBinder = value;
						s_activeInstance = monoBehaviour2;
						string name2 = value.GetType().Name;
						PIALog.Info("ForceRebindActiveScreen: re-bound " + key + " via " + name2);
						try
						{
							value.Bind(s_core, monoBehaviour2);
							return;
						}
						catch (Exception e5)
						{
							AccessibilityUtils.LogFatalError(e5);
							return;
						}
						end_IL_0248:;
					}
					catch (Exception ex)
					{
						PIALog.Warn("ForceRebindActiveScreen: inner '" + key + "': " + ex.Message);
					}
				}
			}
			PIALog.Info("ForceRebindActiveScreen: no known active screen found");
		}
		catch (Exception e6)
		{
			AccessibilityUtils.LogFatalError(e6);
		}
	}

	public static void PollRebindIfStale()
	{
		if (s_scenarioCreatorMode || s_core == null || !s_core.Enabled)
		{
			return;
		}
		try
		{
			if (!HasHealthyActiveScreen())
			{
				float unscaledTime = Time.unscaledTime;
				if (!(unscaledTime - s_lastStaleRebindAt < 1f))
				{
					s_lastStaleRebindAt = unscaledTime;
					ForceRebindActiveScreen();
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static void ResetInputGateNow()
	{
		try
		{
			s_core?.ResetInputGate();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static bool IsOverlayBinder(IScreenBinder binder)
	{
		if (binder is IOverlayBinder overlayBinder)
		{
			return overlayBinder.BindsAsOverlay;
		}
		return false;
	}

	public static void OnSemanticOverlayShown(MonoBehaviour overlay)
	{
		if (s_core == null || overlay == null || !OverlayStackEnabled || !s_gameReady)
		{
			return;
		}
		try
		{
			string name = overlay.GetType().Name;
			IScreenBinder value = null;
			Type type = overlay.GetType();
			while (type != null && value == null && type != typeof(MonoBehaviour))
			{
				s_binders.TryGetValue(type.Name, out value);
				type = type.BaseType;
			}
			if (value == null)
			{
				return;
			}
			foreach (KeyValuePair<IScreenBinder, MonoBehaviour> item in s_overlayBinderStack)
			{
				if (item.Value == overlay)
				{
					return;
				}
			}
			for (int num = s_overlayBinderStack.Count - 1; num >= 0; num--)
			{
				if (s_overlayBinderStack[num].Key == value)
				{
					try
					{
						s_overlayBinderStack[num].Key.Unbind();
					}
					catch (Exception e)
					{
						AccessibilityUtils.LogFatalError(e);
					}
					s_overlayBinderStack.RemoveAt(num);
				}
			}
			PIALog.Info("Semantic overlay SHOW " + name + " via " + value.GetType().Name);
			try
			{
				s_core.Speech.FlushBelow(SpeechPriority.Critical);
			}
			catch (Exception e2)
			{
				AccessibilityUtils.LogFatalError(e2);
			}
			s_overlayBinderStack.Add(new KeyValuePair<IScreenBinder, MonoBehaviour>(value, overlay));
			try
			{
				value.Bind(s_core, overlay);
			}
			catch (Exception e3)
			{
				AccessibilityUtils.LogFatalError(e3);
				s_overlayBinderStack.RemoveAll((KeyValuePair<IScreenBinder, MonoBehaviour> kv) => kv.Value == overlay);
			}
			try
			{
				Input.ResetInputAxes();
			}
			catch
			{
			}
		}
		catch (Exception e4)
		{
			AccessibilityUtils.LogFatalError(e4);
		}
	}

	public static void OnSemanticOverlayHidden(MonoBehaviour overlay)
	{
		if (s_core == null || overlay == null || !OverlayStackEnabled)
		{
			return;
		}
		try
		{
			for (int num = s_overlayBinderStack.Count - 1; num >= 0; num--)
			{
				if (s_overlayBinderStack[num].Value == overlay)
				{
					IScreenBinder key = s_overlayBinderStack[num].Key;
					s_overlayBinderStack.RemoveAt(num);
					PIALog.Info("Semantic overlay HIDE " + overlay.GetType().Name + ": popping " + key.GetType().Name);
					try
					{
						key.Unbind();
						break;
					}
					catch (Exception e)
					{
						AccessibilityUtils.LogFatalError(e);
						break;
					}
				}
			}
		}
		catch (Exception e2)
		{
			AccessibilityUtils.LogFatalError(e2);
		}
	}

	internal static void SweepZombieOverlays()
	{
		if (s_overlayBinderStack.Count == 0)
		{
			return;
		}
		for (int num = s_overlayBinderStack.Count - 1; num >= 0; num--)
		{
			MonoBehaviour value = s_overlayBinderStack[num].Value;
			bool flag;
			try
			{
				flag = value == null || !value || !value.gameObject.activeInHierarchy;
			}
			catch
			{
				flag = true;
			}
			if (flag)
			{
				IScreenBinder key = s_overlayBinderStack[num].Key;
				s_overlayBinderStack.RemoveAt(num);
				PIALog.Warn("SweepZombieOverlays: popping dead overlay via " + key.GetType().Name);
				try
				{
					key.Unbind();
				}
				catch (Exception e)
				{
					AccessibilityUtils.LogFatalError(e);
				}
			}
		}
	}

	public static void OnSubScreenRequested(MonoBehaviour subScreen)
	{
		if (!s_initialized)
		{
			Initialize();
		}
		if (s_core == null || subScreen == null)
		{
			return;
		}
		try
		{
			string typeName = subScreen.GetType().Name;
			IScreenBinder screenBinder = ResolveBinderForInstance(subScreen);
			if (screenBinder == null)
			{
				PIALog.Info("OnSubScreenRequested " + typeName + ": no binder registered; leaving it to the lifecycle path.");
				return;
			}
			PIALog.Info("OnSubScreenRequested " + typeName + " via " + screenBinder.GetType().Name + " (semantic hook; binding next frame)");
			RunAfterDelay(0f, delegate
			{
				try
				{
					if (!(subScreen == null))
					{
						bool activeSelf;
						try
						{
							activeSelf = subScreen.gameObject.activeSelf;
						}
						catch
						{
							return;
						}
						if (!activeSelf)
						{
							PIALog.Info("OnSubScreenRequested " + typeName + ": still inactive a frame later; skipping (the game changed its mind).");
						}
						else
						{
							IScreenBinder screenBinder2 = s_activeBinder;
							MonoBehaviour monoBehaviour = s_activeInstance;
							if (HasHealthyActiveScreen() && s_activeInstance != subScreen)
							{
								string text = "unknown";
								try
								{
									text = s_activeInstance.GetType().Name;
								}
								catch
								{
								}
								PIALog.Info("SEMANTIC SUPERSEDED " + typeName + ": '" + text + "' is bound and healthy a frame later; not stealing focus.");
							}
							else
							{
								OnScreenSetActive(subScreen, active: true);
								if (s_activeInstance != monoBehaviour || s_activeBinder != screenBinder2)
								{
									PIALog.Info("SEMANTIC BIND " + typeName + " via " + ((s_activeBinder != null) ? s_activeBinder.GetType().Name : "?") + " (CUIManager.SetSubScreen)");
								}
								else
								{
									PIALog.Info("SEMANTIC NO-OP " + typeName + ": already bound by the SetActive lifecycle path.");
								}
							}
						}
					}
				}
				catch (Exception e)
				{
					AccessibilityUtils.LogFatalError(e);
				}
			});
		}
		catch (Exception e2)
		{
			AccessibilityUtils.LogFatalError(e2);
		}
	}

	private static IScreenBinder ResolveBinderForInstance(MonoBehaviour screen)
	{
		try
		{
			if (screen == null)
			{
				return null;
			}
			IScreenBinder value = null;
			Type type = screen.GetType();
			while (type != null && value == null && type != typeof(MonoBehaviour))
			{
				s_binders.TryGetValue(type.Name, out value);
				type = type.BaseType;
			}
			return value;
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return null;
		}
	}

	private static bool s_menuSeen;

	public static void OnScreenSetActive(MonoBehaviour screen, bool active)
	{
		if (!s_initialized)
		{
			Initialize();
		}
		if (s_core == null || screen == null)
		{
			return;
		}
		try
		{
			DateTime utcNow = DateTime.UtcNow;
			if (s_lastSetActiveScreen == screen && s_lastSetActiveState == active && (utcNow - s_lastSetActiveAt).TotalMilliseconds < 50.0)
			{
				return;
			}
			s_lastSetActiveScreen = screen;
			s_lastSetActiveState = active;
			s_lastSetActiveAt = utcNow;
			string name = screen.GetType().Name;
			if (!s_menuSeen)
			{
				// The game switches these two panels on for a moment as it loads. Nobody sees them.
				s_menuSeen = name == "CMainStartSubScreen" || name == "CMainMenuScreen";
				if (name == "CMainStatsSubScreen" || name == "XenolithDLCPopup")
				{
					return;
				}
			}
			if (name == "TutorialPopupOverlay")
			{
				if (!active)
				{
					OnTutorialPopupDismissed(screen);
				}
			}
			else
			{
				if (OverlayStackEnabled && s_semanticOverlayTypes.Contains(name))
				{
					return;
				}
				if (active || s_activeInstance == screen)
				{
					PIALog.Info($"OnScreenSetActive {name} active={active}");
				}
				if (!active)
				{
					for (int num = s_overlayBinderStack.Count - 1; num >= 0; num--)
					{
						if (s_overlayBinderStack[num].Value == screen)
						{
							IScreenBinder key = s_overlayBinderStack[num].Key;
							s_overlayBinderStack.RemoveAt(num);
							PIALog.Info("OnScreenSetActive overlay closed " + name + ": popping " + key.GetType().Name);
							try
							{
								key.Unbind();
								return;
							}
							catch (Exception e)
							{
								AccessibilityUtils.LogFatalError(e);
								return;
							}
						}
					}
					if (s_activeInstance != screen)
					{
						return;
					}
					PIALog.Info("OnScreenSetActive deactivate " + name + ": unbinding and clearing AccessibleScreen");
					try
					{
						s_activeBinder?.Unbind();
					}
					catch (Exception e2)
					{
						AccessibilityUtils.LogFatalError(e2);
					}
					s_activeBinder = null;
					s_activeInstance = null;
					try
					{
						s_core?.TransitioningScreens();
					}
					catch (Exception e3)
					{
						AccessibilityUtils.LogFatalError(e3);
					}
					if (!s_overlayScreens.Contains(name) || s_backgroundBinder == null || !(s_backgroundInstance != null))
					{
						return;
					}
					try
					{
						if ((bool)s_backgroundInstance && s_backgroundInstance.isActiveAndEnabled)
						{
							PIALog.Info("Rebinding background " + s_backgroundInstance.GetType().Name + " after overlay " + name + " closed");
							s_activeBinder = s_backgroundBinder;
							s_activeInstance = s_backgroundInstance;
							s_backgroundBinder.Bind(s_core, s_backgroundInstance);
						}
						return;
					}
					catch (Exception e4)
					{
						AccessibilityUtils.LogFatalError(e4);
						return;
					}
				}
				if (name != s_lastScreenName)
				{
					s_lastScreenName = name;
				}
				IScreenBinder binder = null;
				Type type = screen.GetType();
				while (type != null && binder == null && type != typeof(MonoBehaviour))
				{
					s_binders.TryGetValue(type.Name, out binder);
					type = type.BaseType;
				}
				if (binder == null)
				{
					switch (name)
					{
					case "CSplashLoadingScreen":
					case "CSplashScreen":
					{
						string text2 = ReadVisibleLabels(screen.transform);
						if (!string.IsNullOrEmpty(text2))
						{
							s_core.Output(text2, SpeechPriority.UI, "splash");
						}
						return;
					}
					case "CMultiplayerLoadingSubScreen":
					{
						string text = ReadVisibleLabels(screen.transform);
						s_core.Output(string.IsNullOrEmpty(text) ? "Multiplayer loading." : ("Multiplayer loading. " + text), SpeechPriority.UI, "mploading");
						return;
					}
					}
					for (Type kind = screen.GetType(); kind != null && kind != typeof(MonoBehaviour); kind = kind.BaseType)
					{
						// The panels each disease has of its own are kinds of the common ones.
						if (s_silentParentScreens.Contains(kind.Name))
						{
							return;
						}
					}
					if (!s_gameReady)
					{
						string text3 = ReadVisibleLabels(screen.transform);
						if (!string.IsNullOrEmpty(text3))
						{
							s_core.Output(text3, SpeechPriority.UI, "splash");
						}
						return;
					}
					bool num2 = name == "IGameScreen" || name == "IGameSubScreen" || name == "CGameOverlay";
					PIALog.Warn("UNBOUND SCREEN: " + name + " activated with no binder.");
					if (!num2)
					{
						if (s_unboundAnnounced.Add(name))
						{
							s_core.Output(HumanizeScreenName(name) + ". This screen is not fully accessible yet. Press Backspace or Escape to leave it, and please report it.", SpeechPriority.UI, null, interrupt: true);
						}
						else
						{
							s_core.Output(HumanizeScreenName(name) + ".", SpeechPriority.UI, null, interrupt: true);
						}
					}
					return;
				}
				if (!s_gameReady)
				{
					s_gameReady = true;
				}
				if (s_activeBinder == binder && s_activeInstance == screen)
				{
					return;
				}
				if (s_backgroundScreens.Contains(name))
				{
					s_backgroundBinder = binder;
					s_backgroundInstance = screen;
					PIALog.Info("Snapshotted background: " + name);
				}
				if (name == "CMainStartSubScreen")
				{
					lock (s_newsBuffer)
					{
						s_newsBuffer.Clear();
					}
					s_lastDay = int.MinValue;
					s_lastDna = int.MinValue;
				}
				if (IsOverlayBinder(binder))
				{
					foreach (KeyValuePair<IScreenBinder, MonoBehaviour> item in s_overlayBinderStack)
					{
						if (item.Key == binder && item.Value == screen)
						{
							return;
						}
					}
					PIALog.Info("OnScreenSetActive overlay bind " + name + " via " + binder.GetType().Name);
					try
					{
						s_core.Speech.FlushBelow(SpeechPriority.Critical);
					}
					catch (Exception e5)
					{
						AccessibilityUtils.LogFatalError(e5);
					}
					s_overlayBinderStack.Add(new KeyValuePair<IScreenBinder, MonoBehaviour>(binder, screen));
					try
					{
						binder.Bind(s_core, screen);
					}
					catch (Exception e6)
					{
						AccessibilityUtils.LogFatalError(e6);
						s_overlayBinderStack.RemoveAll((KeyValuePair<IScreenBinder, MonoBehaviour> kv) => kv.Key == binder && kv.Value == screen);
					}
					try
					{
						Input.ResetInputAxes();
						return;
					}
					catch
					{
						return;
					}
				}
				try
				{
					s_core.Speech.FlushBelow(SpeechPriority.Critical);
				}
				catch (Exception e7)
				{
					AccessibilityUtils.LogFatalError(e7);
				}
				if (s_overlayBinderStack.Count > 0)
				{
					PIALog.Info($"Screen switch: draining {s_overlayBinderStack.Count} stale overlay binder(s)");
					for (int num3 = s_overlayBinderStack.Count - 1; num3 >= 0; num3--)
					{
						try
						{
							s_overlayBinderStack[num3].Key.Unbind();
						}
						catch (Exception e8)
						{
							AccessibilityUtils.LogFatalError(e8);
						}
					}
					s_overlayBinderStack.Clear();
				}
				if (!(name == "CChatOverlay") || IsMultiplayerGameNow())
				{
					try
					{
						s_activeBinder?.Unbind();
					}
					catch (Exception e9)
					{
						AccessibilityUtils.LogFatalError(e9);
					}
					s_activeBinder = binder;
					s_activeInstance = screen;
					PIALog.Info("OnScreenSetActive bind " + name + " via " + binder.GetType().Name);
					try
					{
						Input.ResetInputAxes();
					}
					catch (Exception e10)
					{
						AccessibilityUtils.LogFatalError(e10);
					}
					try
					{
						Type type2 = null;
						Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
						foreach (Assembly assembly in assemblies)
						{
							try
							{
								type2 = assembly.GetType("UIInput");
							}
							catch
							{
								continue;
							}
							if (type2 != null)
							{
								break;
							}
						}
						(type2?.GetField("selection", BindingFlags.Static | BindingFlags.Public))?.SetValue(null, null);
					}
					catch (Exception e11)
					{
						AccessibilityUtils.LogFatalError(e11);
					}
					try
					{
						binder.Bind(s_core, screen);
						return;
					}
					catch (Exception e12)
					{
						AccessibilityUtils.LogFatalError(e12);
						PIALog.Error("Binder " + binder.GetType().Name + ".Bind threw for " + name, e12);
						try
						{
							AccessibleScreen accessibleScreen = new AccessibleScreen("Screen unavailable: " + name, s_core.Speech, s_core.Input);
							DefaultKeyMap.Apply(accessibleScreen, screen);
							accessibleScreen.AddItem(new AccessibleItem("This screen's binder failed to load. Press Backspace to go back.", ItemRole.StaticText));
							s_core.SetActiveScreen(accessibleScreen);
							return;
						}
						catch (Exception e13)
						{
							AccessibilityUtils.LogFatalError(e13);
							return;
						}
					}
				}
				PIALog.Info("OnScreenSetActive: ignoring CChatOverlay — not a multiplayer game, so this is the boot-time activation storm, not real chat.");
			}
		}
		catch (Exception e14)
		{
			AccessibilityUtils.LogFatalError(e14);
		}
	}

	// The end screen plays the whole game back on the map by itself. That is only read out once
	// the player has asked for the replay.
	public static bool ReplayWanted;

	public static bool QuietReplay => !ReplayWanted && GameRef.Bool(GameRef.Static("CGameManager", "game"), "IsReplayActive");

	public static void OnDayChanged(MonoBehaviour hudScreen, int day)
	{
		if (QuietReplay)
		{
			return;
		}
		if (s_core == null || day == s_lastDay)
		{
			return;
		}
		s_lastDay = day;
		if (day != 1 && day % 30 != 0)
		{
			return;
		}
		try
		{
			s_core.Output("Day " + day, SpeechPriority.Ambient, "day");
		}
		catch
		{
		}
	}

	public static void OnDnaChanged(MonoBehaviour hudScreen, int dna)
	{
		if (QuietReplay)
		{
			return;
		}
		if (s_core == null)
		{
			return;
		}
		int num = s_lastDna;
		s_lastDna = dna;
		if (num == int.MinValue || dna <= num)
		{
			return;
		}
		int num2 = dna - num;
		try
		{
			s_core.Output("Plus " + num2 + " DNA, total " + dna, SpeechPriority.Gameplay, "dna");
		}
		catch
		{
		}
	}

	public static void OnDiseaseSelected(MonoBehaviour screen, MonoBehaviour button)
	{
		if (s_core == null || button == null)
		{
			return;
		}
		try
		{
			string text = ReadLabel(button) ?? button.GetType().Name;
			string text2 = (ReadBoolField(button, "locked") ? ", locked" : "");
			s_core.Output(text + ", selected" + text2 + ".", SpeechPriority.UI, "select", interrupt: true);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static void OnDifficultySelected(MonoBehaviour screen, MonoBehaviour button)
	{
		// The game also sets every difficulty button up as it starts, before there is a screen to be on.
		if (s_core == null || button == null || screen == null || !screen.isActiveAndEnabled)
		{
			return;
		}
		try
		{
			string text = ReadLabel(button) ?? "Difficulty";
			s_core.Output(text + ", selected.", SpeechPriority.UI, "select", interrupt: true);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static void OnCountryListReady(MonoBehaviour worldScreen)
	{
		if (s_core == null || worldScreen == null)
		{
			return;
		}
		try
		{
			PIALog.Info("OnCountryListReady fired");
			AccessibilityMgr.OnWorldCountryListReady?.Invoke(worldScreen);
			if (s_activeBinder is WorldMapBinder worldMapBinder)
			{
				try
				{
					worldMapBinder.Refresh();
					return;
				}
				catch
				{
					return;
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static void OnCountryClicked(MonoBehaviour hud, MonoBehaviour countryView)
	{
		if (s_core == null || countryView == null)
		{
			return;
		}
		try
		{
			object obj = countryView.GetType().GetField("country", BindingFlags.Instance | BindingFlags.Public)?.GetValue(countryView);
			string text = ((obj == null) ? null : (obj.GetType().GetField("name", BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj) as string));
			if (!string.IsNullOrEmpty(text))
			{
				s_core.Output("Selected " + text + ".", SpeechPriority.UI, "country-click", interrupt: true);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static void OnTutorialPopupShown(MonoBehaviour overlay, string messageText)
	{
		if (s_core != null && !(overlay == null))
		{
			s_tutorialOverlay = overlay;
			s_tutorialSeq++;
			int seq = s_tutorialSeq;
			string pending = messageText;
			AccessibilityHost.RunNextFrame(delegate
			{
				ShowTutorialPopupNow(overlay, pending, seq);
			});
		}
	}

	private static void ShowTutorialPopupNow(MonoBehaviour overlay, string messageText, int seq)
	{
		try
		{
			if (s_core != null && !(overlay == null) && seq == s_tutorialSeq)
			{
				string text = ReadStringFieldOnComponent(overlay, "popupTitle");
				string text2 = ReadStringFieldOnComponent(overlay, "okButtonTitle");
				string text3 = JoinNonEmpty(text, messageText);
				if (string.IsNullOrEmpty(text3))
				{
					text3 = "Tutorial popup.";
				}
				if (s_tutorialUi != null)
				{
					s_core.HideUI(s_tutorialUi);
				}
				s_tutorialUi = new TutorialPopupUI(text3, text2 ?? "OK", DismissTutorialPopup);
				s_core.ShowUI(s_tutorialUi);
				Notifications.Add(BufferKind.Popups, text3);
				PIALog.Info("OnTutorialPopupShown: " + text3);
				ScheduleTutorialAutoDismiss(overlay, text3, seq);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static void ScheduleTutorialAutoDismiss(MonoBehaviour overlay, string body, int seq)
	{
		if (!HasTutorialButton(overlay))
		{
			return;
		}
		int num = 1;
		if (!string.IsNullOrEmpty(body))
		{
			for (int i = 0; i < body.Length; i++)
			{
				if (body[i] == ' ')
				{
					num++;
				}
			}
		}
		float num2 = Mathf.Clamp(2.5f + (float)num * 0.35f, 5f, 25f);
		PIALog.Info($"Tutorial popup auto-dismiss scheduled in {num2:0.0}s ({num} words)");
		RunAfterDelay(num2, delegate
		{
			if (seq == s_tutorialSeq && s_tutorialOverlay != null)
			{
				PIALog.Info("Tutorial popup auto-dismissed.");
				DismissTutorialPopup();
			}
		});
	}

	private static bool HasTutorialButton(MonoBehaviour overlay)
	{
		try
		{
			object obj = overlay.GetType().GetProperty("hasButton", BindingFlags.Instance | BindingFlags.Public)?.GetValue(overlay, null);
			if (obj is bool)
			{
				return (bool)obj;
			}
		}
		catch
		{
		}
		return true;
	}

	public static void OnTutorialHighlight(string moduleName, bool isActive)
	{
		if (s_core == null || !isActive || string.IsNullOrEmpty(moduleName))
		{
			return;
		}
		try
		{
			s_core.Output("Tutorial highlight: " + HumaniseModule(moduleName) + ".", SpeechPriority.Gameplay, "tutorial-highlight");
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static string HumaniseModule(string moduleName)
	{
		string text = moduleName;
		if (text.StartsWith("module_"))
		{
			text = text.Substring("module_".Length);
		}
		return text.Replace('_', ' ');
	}

	public static void OnTutorialPopupDismissed(MonoBehaviour overlay)
	{
		if (s_core == null)
		{
			return;
		}
		try
		{
			if (s_tutorialUi != null)
			{
				s_core.HideUI(s_tutorialUi);
				s_tutorialUi = null;
			}
			s_tutorialSeq++;
			s_tutorialOverlay = null;
			PIALog.Info("OnTutorialPopupDismissed");
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static void DismissTutorialPopup()
	{
		try
		{
			MonoBehaviour monoBehaviour = s_tutorialOverlay;
			if (!(monoBehaviour == null))
			{
				MethodInfo method = monoBehaviour.GetType().GetMethod("DoClick", BindingFlags.Instance | BindingFlags.Public);
				if (method != null)
				{
					method.Invoke(monoBehaviour, null);
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static string ReadStringFieldOnComponent(MonoBehaviour owner, string fieldName)
	{
		if (owner == null)
		{
			return null;
		}
		try
		{
			FieldInfo field = owner.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (field == null)
			{
				return null;
			}
			object value = field.GetValue(owner);
			Component component = (Component)((value is Component) ? value : null);
			if (component == null)
			{
				return null;
			}
			return component.GetType().GetProperty("text")?.GetValue(component, null) as string;
		}
		catch
		{
			return null;
		}
	}

	private static readonly Dictionary<string, float> s_popupsHeard = new Dictionary<string, float>();

	public static void OnPopupMessage(MonoBehaviour overlay, string title, string body)
	{
		if (s_core == null)
		{
			return;
		}
		try
		{
			string text = JoinNonEmpty(title, body);
			if (string.IsNullOrEmpty(text))
			{
				return;
			}
			PIALog.Info("OnPopupMessage: " + text);
			BufferKind kind = ResolvePopupKind();
			Notifications.Add(kind, text);
			s_popupsHeard[LettersOf(text)] = Time.realtimeSinceStartup;
			s_core.Output("Popup. " + text, SpeechPriority.Gameplay, "popup");
			Action dismiss = ResolveDismissAction(overlay);
			if (dismiss == null)
			{
				return;
			}
			RunAfterDelay(2.5f, delegate
			{
				try
				{
					dismiss();
				}
				catch
				{
				}
			});
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static BufferKind ResolvePopupKind()
	{
		try
		{
			Type type = FindType("CHUDScreen");
			if (type == null)
			{
				return BufferKind.Popups;
			}
			object obj = type.GetField("instance", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (obj == null)
			{
				return BufferKind.Popups;
			}
			object obj2 = type.GetField("activePopup", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
			if (obj2 == null)
			{
				return BufferKind.Popups;
			}
			object obj3 = obj2.GetType().GetField("popupType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj2);
			if (obj3 == null)
			{
				return BufferKind.Popups;
			}
			if (string.Equals(obj3.ToString(), "Warning", StringComparison.OrdinalIgnoreCase))
			{
				return BufferKind.Warnings;
			}
			return BufferKind.Popups;
		}
		catch
		{
			return BufferKind.Popups;
		}
	}

	public static void OnMpEventReceived(object popupMessage)
	{
		if (s_core == null || popupMessage == null)
		{
			return;
		}
		try
		{
			string text = ExtractPopupMessageText(popupMessage);
			if (!string.IsNullOrEmpty(text))
			{
				// The opening popups are shown again as events once the match is running.
				if (s_popupsHeard.TryGetValue(LettersOf(text), out float heard) && Time.realtimeSinceStartup - heard < 120f)
				{
					PIALog.Info("OnMpEventReceived: already heard as a popup: " + text);
					return;
				}
				Notifications.Add(BufferKind.MP, text);
				PIALog.Info("OnMpEventReceived: " + text);
				s_core.Output(text, SpeechPriority.Gameplay);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static void OnMpAction(string text, bool speak)
	{
		if (s_core == null || string.IsNullOrEmpty(text))
		{
			return;
		}
		try
		{
			Notifications.Add(BufferKind.MP, text);
			PIALog.Info("OnMpAction: " + text);
			if (speak)
			{
				s_core.Output(text, SpeechPriority.Gameplay);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static string s_countryPickMessage;

	public static void ForgetCountryPickMessage()
	{
		s_countryPickMessage = null;
	}

	// The line above the map while both players choose where to start: waiting, same country picked,
	// time running out. The game repeats it, so only a change is spoken.
	public static void OnCountryPickMessage(string text)
	{
		if (string.IsNullOrEmpty(text) || text == s_countryPickMessage)
		{
			return;
		}
		s_countryPickMessage = text;
		PIALog.Info("OnCountryPickMessage: " + text);
		Notifications.Add(BufferKind.MP, text);
		s_core?.Output(text, SpeechPriority.Critical, "mp-country");
		if (CurrentBinder is CountrySelectBinder binder)
		{
			RunAfterDelay(0.2f, binder.Refresh);
		}
	}

	public static void OnChatMessageReceived(object chatEntry)
	{
		if (s_core == null || chatEntry == null)
		{
			return;
		}
		try
		{
			string message = AccessibilityUtils.CurateText(ReflCache.ReadMember(chatEntry, "message") as string);
			if (string.IsNullOrEmpty(message))
			{
				return;
			}
			// No player means the game itself, saying that someone left or the connection is lost. It
			// also says so of the computer at the start of every practice match.
			object player = ReflCache.ReadMember(chatEntry, "player");
			if (player == null && GameRef.Static("CGameManager", "IsAIGame") is bool ai && ai)
			{
				return;
			}
			string text4 = (player == null) ? message : (MpInfo.ActorName(player) + ": " + message);
			Notifications.Add(BufferKind.Chat, text4);
			s_core.Output((player == null) ? text4 : ("Chat. " + text4), SpeechPriority.Critical);
			PIALog.Info("OnChatMessageReceived: " + text4);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static string ExtractPopupMessageText(object popupMessage)
	{
		if (popupMessage == null)
		{
			return null;
		}
		try
		{
			Type type = popupMessage.GetType();
			string text = ParameterisedText(popupMessage, "title") ?? ReadAnyString(popupMessage, type, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, "title", "titleString", "titleText");
			string text2 = ParameterisedText(popupMessage, "message") ?? ParameterisedText(popupMessage, "body") ?? ReadAnyString(popupMessage, type, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, "body", "bodyString", "bodyText", "description");
			if (string.IsNullOrEmpty(text) && string.IsNullOrEmpty(text2))
			{
				return null;
			}
			if (string.IsNullOrEmpty(text))
			{
				return text2;
			}
			if (string.IsNullOrEmpty(text2))
			{
				return text;
			}
			return JoinNonEmpty(text, text2);
		}
		catch
		{
			return null;
		}
	}

	private static string LettersOf(string text)
	{
		return new string(Array.FindAll(text.ToCharArray(), char.IsLetterOrDigit));
	}

	private static string ParameterisedText(object popupMessage, string member)
	{
		try
		{
			object obj = ReflCache.ReadMember(popupMessage, member);
			if (obj == null || obj.GetType().Name != "ParameterisedString")
			{
				return null;
			}
			Type type = FindType("CLocalisationManager");
			object obj2 = ReflCache.ReadMember(popupMessage, "diseases");
			object obj3 = ReflCache.ReadMember(popupMessage, "countries");
			if (type != null)
			{
				MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public);
				foreach (MethodInfo methodInfo in methods)
				{
					if (methodInfo.Name != "GetParameterisedText")
					{
						continue;
					}
					ParameterInfo[] parameters = methodInfo.GetParameters();
					if (parameters.Length == 3 && parameters[1].ParameterType.IsArray)
					{
						string text = methodInfo.Invoke(null, new object[3] { obj, obj2, obj3 }) as string;
						if (!string.IsNullOrEmpty(text))
						{
							return text;
						}
					}
				}
			}
			return ReflCache.ReadMember(obj, "text") as string;
		}
		catch
		{
			return null;
		}
	}

	private static string ReadAnyString(object instance, Type t, BindingFlags bf, params string[] names)
	{
		foreach (string name in names)
		{
			try
			{
				object obj = t.GetField(name, bf)?.GetValue(instance);
				if (obj == null)
				{
					obj = t.GetProperty(name, bf)?.GetValue(instance, null);
				}
				if (obj != null)
				{
					string text = (obj as string) ?? obj.ToString();
					if (!string.IsNullOrEmpty(text))
					{
						return text;
					}
				}
			}
			catch
			{
			}
		}
		return null;
	}

	public static void OnDiseaseTechChanged(object disease, object tech, bool devolve)
	{
		if (QuietReplay)
		{
			return;
		}
		if (s_core == null || tech == null)
		{
			return;
		}
		try
		{
			string obj = (devolve ? "Devolved" : "Evolved");
			string text = ReadStringField(tech, "name") ?? "tech";
			string text2 = obj + " " + text + ".";
			Notifications.Add(BufferKind.Tech, text2);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static void OnRandomMutation(object tech)
	{
		if (QuietReplay)
		{
			return;
		}
		if (s_core == null || tech == null)
		{
			return;
		}
		try
		{
			string text = ReadStringField(tech, "name") ?? "Unknown";
			string text2 = text + " mutated.";
			Notifications.Add(BufferKind.Mutations, text2);
			if (s_core.Config.AnnounceMutations)
			{
				s_core.Output("Mutation: " + text2, SpeechPriority.Gameplay, "mutation:" + text);
			}
			PIALog.Info("OnRandomMutation: " + text2);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static void RunAfterDelay(float seconds, Action a)
	{
		if (a == null)
		{
			return;
		}
		lock (s_delayedActions)
		{
			s_delayedActions.Add((Time.unscaledTime + seconds, a));
		}
	}

	public static int RunBinderSelfTest(bool speakSummary)
	{
		try
		{
			List<KeyValuePair<string, IScreenBinder>> list = new List<KeyValuePair<string, IScreenBinder>>(s_binders.Count);
			foreach (KeyValuePair<string, IScreenBinder> s_binder in s_binders)
			{
				list.Add(s_binder);
			}
			return BinderSelfTest.Run(list, FindType, s_core, speakSummary);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			return -1;
		}
	}

	internal static void DrainDelayedActions()
	{
		float unscaledTime = Time.unscaledTime;
		List<Action> list = null;
		lock (s_delayedActions)
		{
			for (int num = s_delayedActions.Count - 1; num >= 0; num--)
			{
				if (s_delayedActions[num].when <= unscaledTime)
				{
					(list ?? (list = new List<Action>())).Add(s_delayedActions[num].act);
					s_delayedActions.RemoveAt(num);
				}
			}
		}
		if (list == null)
		{
			return;
		}
		foreach (Action item in list)
		{
			try
			{
				item();
			}
			catch (Exception e)
			{
				AccessibilityUtils.LogFatalError(e);
			}
		}
	}

	public static void OnConfirmDialog(MonoBehaviour overlay, string title, string body, string buttonA, string buttonB)
	{
		if (s_core == null)
		{
			return;
		}
		try
		{
			string text = JoinNonEmpty(title, body);
			string text2 = JoinNonEmpty(buttonA, buttonB);
			if (!string.IsNullOrEmpty(text2))
			{
				text2 = "Choices: " + text2 + ".";
			}
			string text3 = (string.IsNullOrEmpty(text) ? ("Confirmation dialog. " + text2) : ("Confirmation. " + text + ". " + text2));
			PIALog.Info("OnConfirmDialog: " + text3);
			s_core.Output(text3, SpeechPriority.Critical, null, interrupt: true);
			bool flag = false;
			try
			{
				flag = ResolveBinderForInstance(overlay) != null;
			}
			catch
			{
			}
			if (flag)
			{
				PIALog.Info("OnConfirmDialog: a dedicated binder owns this overlay; leaving Enter to the choice list instead of arming dismiss.");
				return;
			}
			Action action = ResolveDismissAction(overlay);
			if (action != null)
			{
				s_core.SetNotification(action);
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static Action ResolveDismissAction(MonoBehaviour overlay)
	{
		if (overlay == null)
		{
			return null;
		}
		try
		{
			Type type = overlay.GetType();
			string name = type.Name;
			MethodInfo methodInfo = null;
			Type type2 = type;
			while (type2 != null && methodInfo == null && type2 != typeof(MonoBehaviour))
			{
				string name2 = type2.Name;
				string text = null;
				switch (name2)
				{
				case "CPopupOverlay":
					text = "OnMessageAction";
					break;
				case "CConfirmOverlay":
					text = "APressed";
					break;
				case "CHUDPopupSubScreen":
					text = "OnMessageClose";
					break;
				case "CHUDMPPopupSubScreen":
					text = "OnMessageClose";
					break;
				}
				if (text != null)
				{
					methodInfo = type.GetMethod(text, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
					if (methodInfo != null)
					{
						break;
					}
				}
				type2 = type2.BaseType;
			}
			if (methodInfo != null)
			{
				MethodInfo captured = methodInfo;
				PIALog.Info("Dismiss action: " + name + "." + captured.Name + "()");
				return delegate
				{
					try
					{
						captured.Invoke(overlay, null);
					}
					catch (Exception e)
					{
						AccessibilityUtils.LogFatalError(e);
					}
				};
			}
			Component component = ResolveDismissButtonField(overlay, type);
			if (component != null)
			{
				GameObject go = component.gameObject;
				PIALog.Info("Dismiss action: SendMessage(OnClick) -> " + go.name);
				return delegate
				{
					try
					{
						go.SendMessage("OnClick", SendMessageOptions.DontRequireReceiver);
					}
					catch (Exception e2)
					{
						AccessibilityUtils.LogFatalError(e2);
					}
				};
			}
			string[] array = s_dismissMethodNames;
			foreach (string name3 in array)
			{
				MethodInfo method = type.GetMethod(name3, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
				if (!(method != null))
				{
					continue;
				}
				MethodInfo captured2 = method;
				PIALog.Info("Dismiss action (generic): " + name + "." + method.Name + "()");
				return delegate
				{
					try
					{
						captured2.Invoke(overlay, null);
					}
					catch (Exception e3)
					{
						AccessibilityUtils.LogFatalError(e3);
					}
				};
			}
			GameObject btnGo = FindDismissButton(overlay.transform);
			if (btnGo != null)
			{
				PIALog.Info("Dismiss action (button child): " + btnGo.name);
				return delegate
				{
					try
					{
						btnGo.SendMessage("OnClick", SendMessageOptions.DontRequireReceiver);
					}
					catch (Exception e4)
					{
						AccessibilityUtils.LogFatalError(e4);
					}
				};
			}
			PIALog.Warn("ResolveDismissAction: no dismiss path found for " + name);
		}
		catch (Exception e5)
		{
			AccessibilityUtils.LogFatalError(e5);
		}
		return null;
	}

	private static Component ResolveDismissButtonField(MonoBehaviour overlay, Type t)
	{
		string text = null;
		Type type = t;
		while (type != null && type != typeof(MonoBehaviour))
		{
			switch (type.Name)
			{
			case "CPopupOverlay":
				text = "close";
				break;
			case "CConfirmOverlay":
				text = "buttonA";
				break;
			case "CHUDPopupSubScreen":
				text = "close";
				break;
			case "CHUDMPPopupSubScreen":
				text = "close";
				break;
			}
			if (text != null)
			{
				break;
			}
			type = type.BaseType;
		}
		if (text == null)
		{
			return null;
		}
		try
		{
			object obj = t.GetField(text, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(overlay);
			return (Component)((obj is Component) ? obj : null);
		}
		catch
		{
			return null;
		}
	}

	private static GameObject FindDismissButton(Transform root)
	{
		if (root == null)
		{
			return null;
		}
		GameObject gameObject = null;
		Stack<Transform> stack = new Stack<Transform>();
		stack.Push(root);
		while (stack.Count > 0)
		{
			Transform transform = stack.Pop();
			if (!transform.gameObject.activeInHierarchy)
			{
				continue;
			}
			Component[] components = transform.GetComponents<Component>();
			foreach (Component component in components)
			{
				if (component == null)
				{
					continue;
				}
				string name = component.GetType().Name;
				if (name != "UIButton" && name != "UIImageButton")
				{
					continue;
				}
				if (gameObject == null)
				{
					gameObject = transform.gameObject;
				}
				string text = ReadLabel((MonoBehaviour)((component is MonoBehaviour) ? component : null));
				if (!string.IsNullOrEmpty(text))
				{
					switch (text.Trim().ToLowerInvariant())
					{
					case "confirm":
					case "dismiss":
					case "ok":
					case "continue":
					case "yes":
					case "close":
					case "got it":
						return transform.gameObject;
					}
				}
			}
			for (int j = 0; j < transform.childCount; j++)
			{
				stack.Push(transform.GetChild(j));
			}
		}
		return gameObject;
	}

	public static void OnTechEvolved(MonoBehaviour screen, MonoBehaviour hex, object tech, bool devolve, int cost)
	{
		if (s_core == null)
		{
			return;
		}
		try
		{
			string text = (devolve ? "Devolved" : "Evolved");
			string text2 = ReadStringField(tech, "name") ?? "tech";
			// The game's cost argument is the total spent so far, not this trait's price; the disease
			// screen speaks the real price.
			if (!(s_activeBinder is DiseaseScreenBinder))
			{
				s_core.Output(text + " " + text2 + ".", SpeechPriority.Critical, "evolve", interrupt: true);
			}
			string text3 = text + " " + text2 + ".";
			Notifications.Add(BufferKind.Tech, text3);
			try
			{
				IScreenBinder binderToRefresh = s_activeBinder;
				RunAfterDelay(0f, delegate
				{
					try
					{
						binderToRefresh?.Refresh();
					}
					catch (Exception e)
					{
						AccessibilityUtils.LogFatalError(e);
					}
				});
			}
			catch (Exception e2)
			{
				AccessibilityUtils.LogFatalError(e2);
			}
		}
		catch (Exception e3)
		{
			AccessibilityUtils.LogFatalError(e3);
		}
	}

	public static void OnAchievementUnlocked(int achievement)
	{
		if (s_core == null)
		{
			return;
		}
		try
		{
			Type type = FindType("CGameManager");
			if (type == null)
			{
				return;
			}
			Type type2 = FindType("EAchievement");
			object obj = ((type2 != null) ? Enum.ToObject(type2, achievement) : ((object)achievement));
			MethodInfo methodInfo = null;
			MethodInfo methodInfo2 = null;
			MethodInfo[] methods = type.GetMethods(BindingFlags.Static | BindingFlags.Public);
			foreach (MethodInfo methodInfo3 in methods)
			{
				if (methodInfo3.GetParameters().Length == 1)
				{
					if (methodInfo3.Name == "GetAchievementTitle")
					{
						methodInfo = methodInfo3;
					}
					else if (methodInfo3.Name == "GetAchievementDescription")
					{
						methodInfo2 = methodInfo3;
					}
				}
			}
			string text = null;
			string text2 = null;
			try
			{
				text = methodInfo?.Invoke(null, new object[1] { obj }) as string;
			}
			catch
			{
			}
			try
			{
				text2 = methodInfo2?.Invoke(null, new object[1] { obj }) as string;
			}
			catch
			{
			}
			string text3 = ResolveLocalisedText(FindType("CLocalisationManager"), text) ?? text ?? obj.ToString();
			string text4 = ResolveLocalisedText(FindType("CLocalisationManager"), text2) ?? text2 ?? "";
			string text5 = (string.IsNullOrEmpty(text4) ? ("Achievement unlocked. " + text3 + ".") : ("Achievement unlocked. " + text3 + ". " + text4));
			s_core.Output(text5, SpeechPriority.Critical, "ach-unlocked", interrupt: true);
			PIALog.Info("Achievement unlocked: " + text3);
			Notifications.Add(BufferKind.Achievements, text3 + (string.IsNullOrEmpty(text4) ? "" : (". " + text4)));
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static void OnTechPreviewed(MonoBehaviour screen, object tech)
	{
		if (s_core != null && tech != null)
		{
			s_lastPreviewedTech = tech;
		}
	}

	public static void OnAbilityAvailable(MonoBehaviour screen, int abilityType, object ability)
	{
		if (s_core == null)
		{
			return;
		}
		try
		{
			// The new button is on the bar a moment later, and its place there is its key.
			string text = AbilityTargeting.TitleOf(ability) ?? "a new one";
			RunAfterDelay(0.1f, delegate
			{
				s_core?.Output("New ability: " + text + AbilityTargeting.KeyFor(ability) + ".", SpeechPriority.Gameplay, "ability-available");
			});
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static void OnAbilityStarted(MonoBehaviour screen, MonoBehaviour button)
	{
		if (s_core == null || button == null || AbilityTargeting.SuppressStartHook)
		{
			return;
		}
		try
		{
			AbilityTargeting.AnnounceArmed(button);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static void OnGemUsed(MonoBehaviour screen)
	{
		if (s_core == null)
		{
			return;
		}
		try
		{
			s_core.Output("Gem ability used.", SpeechPriority.Critical, "gem-used", interrupt: true);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	internal static void Say(string text, bool interrupt = false)
	{
		try
		{
			s_core?.Output(text, SpeechPriority.UI, null, interrupt);
		}
		catch
		{
		}
	}

	public static void FireAbilityCancel()
	{
		try
		{
			AbilityTargeting.Cancel();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static void FireAbility(int slot)
	{
		try
		{
			AbilityTargeting.Fire(slot);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
			Say("That ability did not work.", interrupt: true);
		}
	}

	public static void OpenGemList()
	{
		if (s_core == null)
		{
			return;
		}
		try
		{
			Type type = FindType("CHUDGemSubScreen");
			MonoBehaviour monoBehaviour = (MonoBehaviour)((type != null) ? PlagueIncAccess.SceneFind.First(type) : null);
			if (monoBehaviour == null || !monoBehaviour.isActiveAndEnabled)
			{
				s_core.Output("No gem abilities in this game mode.", SpeechPriority.UI, null, interrupt: true);
			}
			else if (type.GetField("gemButtons", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(monoBehaviour) is IList { Count: not 0 } list)
			{
				AccessibleScreen accessibleScreen = new AccessibleScreen("Gems", s_core.Speech, s_core.Input);
				DefaultKeyMap.Apply(accessibleScreen, monoBehaviour);
				accessibleScreen.BackAction = delegate
				{
					try
					{
						ForceRebindActiveScreen();
					}
					catch (Exception e)
					{
						AccessibilityUtils.LogFatalError(e);
					}
				};
				for (int i = 0; i < list.Count; i++)
				{
					object obj = list[i];
					if (obj == null)
					{
						continue;
					}
					Type type2 = obj.GetType();
					string text = type2.GetField("gemType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) as string;
					text = (string.IsNullOrEmpty(text) ? ("Gem " + (i + 1)) : text.Replace('_', ' '));
					bool flag = true;
					try
					{
						object obj2 = type2.GetField("button", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj);
						Component component = (Component)((obj2 is Component) ? obj2 : null);
						PropertyInfo propertyInfo = component?.GetType().GetProperty("isEnabled");
						if (propertyInfo != null)
						{
							flag = Convert.ToBoolean(propertyInfo.GetValue(component, null));
						}
					}
					catch
					{
					}
					string label = i + 1 + ". " + text + (flag ? "" : ", not available");
					object captured = obj;
					MonoBehaviour capturedInst = monoBehaviour;
					Type capturedType = type;
					accessibleScreen.AddItem(new AccessibleItem(label, ItemRole.Button, delegate
					{
						try
						{
							(capturedType.GetMethod("StartAbility", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[1] { captured.GetType() }, null) ?? capturedType.GetMethod("StartAbility", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))?.Invoke(capturedInst, new object[1] { captured });
						}
						catch (Exception e2)
						{
							AccessibilityUtils.LogFatalError(e2);
						}
					}));
				}
				s_core.SetActiveScreen(accessibleScreen);
				s_core.Output("Gems. " + accessibleScreen.ItemCount + " loaded. Enter starts targeting; then arrow to a country and press Enter to deploy. Backspace returns.", SpeechPriority.UI, null, interrupt: true);
			}
			else
			{
				s_core.Output("No gems loaded yet.", SpeechPriority.UI, null, interrupt: true);
			}
		}
		catch (Exception e3)
		{
			AccessibilityUtils.LogFatalError(e3);
		}
	}

	public static void OnUpgradePanel(MonoBehaviour panel, MonoBehaviour hex, object tech, object disease)
	{
		if (s_core == null || tech == null || tech == s_lastUpgradeTech)
		{
			return;
		}
		s_lastUpgradeTech = tech;
		try
		{
			string value = ReadStringField(tech, "name") ?? "Tech";
			int num = ReadIntField(tech, "cost");
			string value2 = ReadStringField(tech, "description");
			bool num2 = ReadBoolField(hex, "padlocked");
			StringBuilder stringBuilder = new StringBuilder();
			stringBuilder.Append(value);
			if (num > 0)
			{
				stringBuilder.Append(", ");
				stringBuilder.Append(num);
				stringBuilder.Append(" DNA");
			}
			int num3 = ReadIntField(tech, "rewardLevel");
			if (num3 > 0)
			{
				stringBuilder.Append(", reward level ").Append(num3);
			}
			if (num2)
			{
				stringBuilder.Append(", locked");
			}
			if (!string.IsNullOrEmpty(value2))
			{
				stringBuilder.Append(". ");
				stringBuilder.Append(value2);
			}
			string value3 = ReadLabel(panel) ?? "";
			if (num2 && !string.IsNullOrEmpty(value3) && !stringBuilder.ToString().Contains(value3))
			{
				stringBuilder.Append(". ");
				stringBuilder.Append(value3);
			}
			s_core.Output(stringBuilder.ToString(), SpeechPriority.UI, "upgrade-panel", interrupt: true);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static IReadOnlyCollection<NewsEntry> GetRecentNews()
	{
		lock (s_newsBuffer)
		{
			return new List<NewsEntry>(s_newsBuffer);
		}
	}

	public static void OnNewsItem(object newsItem)
	{
		if (QuietReplay)
		{
			return;
		}
		if (s_core == null || newsItem == null)
		{
			return;
		}
		try
		{
			string text = ResolveNewsText(newsItem) ?? "News update";
			lock (s_newsBuffer)
			{
				s_newsBuffer.AddFirst(new NewsEntry
				{
					Text = text,
					Day = ((s_lastDay != int.MinValue) ? s_lastDay : 0),
					WallClock = DateTime.UtcNow
				});
				while (s_newsBuffer.Count > 200)
				{
					s_newsBuffer.RemoveLast();
				}
			}
			Notifications.Add(BufferKind.News, ((s_lastDay == int.MinValue) ? "" : ("Day " + s_lastDay + ": ")) + text);
			if (s_core.Config.AnnounceNewsTicker)
			{
				s_core.Output("News: " + text + ".", SpeechPriority.Ambient, "news-ticker");
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static string ResolveNewsText(object newsItem)
	{
		string text = null;
		try
		{
			Type type = newsItem.GetType();
			object obj = type.GetField("news", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(newsItem);
			if (obj == null)
			{
				text = "news field null";
			}
			else
			{
				object obj2 = type.GetProperty("disease", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(newsItem, null);
				object obj3 = type.GetProperty("country", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(newsItem, null);
				Type type2 = FindType("CLocalisationManager");
				if (type2 == null)
				{
					text = "CLocalisationManager not found";
				}
				else
				{
					MethodInfo methodInfo = null;
					MethodInfo[] methods = type2.GetMethods(BindingFlags.Static | BindingFlags.Public);
					foreach (MethodInfo methodInfo2 in methods)
					{
						if (!(methodInfo2.Name != "GetParameterisedText"))
						{
							ParameterInfo[] parameters = methodInfo2.GetParameters();
							if (parameters.Length == 3 && !parameters[1].ParameterType.IsArray)
							{
								methodInfo = methodInfo2;
								break;
							}
						}
					}
					if (!(methodInfo == null))
					{
						return PostProcess(methodInfo.Invoke(null, new object[3] { obj, obj2, obj3 }) as string, obj2, obj3, type2);
					}
					methods = type2.GetMethods(BindingFlags.Static | BindingFlags.Public);
					foreach (MethodInfo methodInfo3 in methods)
					{
						if (methodInfo3.Name != "GetParameterisedText")
						{
							continue;
						}
						ParameterInfo[] parameters2 = methodInfo3.GetParameters();
						if (parameters2.Length == 3)
						{
							methodInfo = methodInfo3;
							Array array = Array.CreateInstance(parameters2[1].ParameterType.GetElementType(), (obj2 != null) ? 1 : 0);
							if (obj2 != null)
							{
								array.SetValue(obj2, 0);
							}
							Array array2 = Array.CreateInstance(parameters2[2].ParameterType.GetElementType(), (obj3 != null) ? 1 : 0);
							if (obj3 != null)
							{
								array2.SetValue(obj3, 0);
							}
							return PostProcess(methodInfo.Invoke(null, new object[3] { obj, array, array2 }) as string, obj2, obj3, type2);
						}
					}
					text = "no GetParameterisedText overload found";
				}
			}
		}
		catch (Exception ex)
		{
			text = "exception: " + ex.Message;
		}
		PIALog.Info("ResolveNewsText failed: " + (text ?? "<unknown>"));
		return null;
	}

	private static string PostProcess(string text, object disease, object country, Type locType)
	{
		if (string.IsNullOrEmpty(text))
		{
			return null;
		}
		if (country != null && text.Contains("%C"))
		{
			string text2 = country.GetType().GetField("name", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(country) as string;
			if (!string.IsNullOrEmpty(text2))
			{
				string newValue = ResolveLocalisedText(locType, text2) ?? text2;
				text = text.Replace("%C", newValue);
			}
		}
		if (disease != null && text.Contains("%D"))
		{
			string text3 = disease.GetType().GetField("name", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(disease) as string;
			if (!string.IsNullOrEmpty(text3))
			{
				text = text.Replace("%D", text3);
			}
		}
		if (text.Contains("%E"))
		{
			text = text.Replace("%E", "");
		}
		return text;
	}

	public static string LocaliseGameKey(string key)
	{
		if (string.IsNullOrEmpty(key))
		{
			return null;
		}
		if (s_locCache.TryGetValue(key, out var value))
		{
			return value;
		}
		string text = null;
		try
		{
			text = ResolveLocalisedText(FindType("CLocalisationManager"), key);
		}
		catch
		{
			text = null;
		}
		s_locCache[key] = text;
		return text;
	}

	private static string ResolveLocalisedText(Type locType, string key)
	{
		try
		{
			MethodInfo[] methods = locType.GetMethods(BindingFlags.Static | BindingFlags.Public);
			foreach (MethodInfo methodInfo in methods)
			{
				if (methodInfo.Name != "GetText")
				{
					continue;
				}
				ParameterInfo[] parameters = methodInfo.GetParameters();
				if (parameters.Length >= 1 && parameters[0].ParameterType == typeof(string))
				{
					object[] array = new object[parameters.Length];
					array[0] = key;
					for (int j = 1; j < parameters.Length; j++)
					{
						array[j] = (parameters[j].ParameterType.IsValueType ? Activator.CreateInstance(parameters[j].ParameterType) : null);
					}
					return methodInfo.Invoke(null, array) as string;
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static Type FindType(string name)
	{
		if (s_findTypeCache.TryGetValue(name, out var value))
		{
			return value;
		}
		Type type = FindTypeUncached(name);
		s_findTypeCache[name] = type;
		return type;
	}

	private static Type FindTypeUncached(string name)
	{
		return PlagueIncAccess.Plugin.Binders.TypeCache.Resolve(name);
	}


	/// <summary>
	/// Pops everything that is only there to be collected. A worm plane, a horde or a nuclear
	/// strike starts aiming at the map instead, and only one can at a time, so it goes last.
	/// </summary>
	public static void PopBubbles()
	{
		try
		{
			if (AbilityTargeting.IsArmed)
			{
				AbilityTargeting.Describe();
				return;
			}
			int num = PopBonusBubbles();
			object map = GameRef.Static("CInterfaceManager", "instance");
			if (TryPopBubble(GameRef.Get(map, "mpUserBubble")))
			{
				num++;
			}
			string text = (num > 0) ? ("Popped " + GameRef.Count(num, "bubble") + ".") : null;
			foreach (object bubble in new List<object>(((GameRef.Get(map, "mpBonuses") as IEnumerable) ?? new object[0]).Cast<object>()))
			{
				if (IsAimed(bubble) && TryPopBubble(bubble) && AbilityTargeting.IsArmed)
				{
					AbilityTargeting.DescribeBubble(text);
					return;
				}
			}
			Say(text ?? "No bubbles to pop.", interrupt: true);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static bool IsAimed(object bubble)
	{
		string kind = GameRef.Get(bubble, "type")?.ToString();
		return kind == "NEURAX" || kind == "NECROA" || kind == "NUKE";
	}

	public static void ToggleAutoPopBubbles()
	{
		s_autoPopBubbles = !s_autoPopBubbles;
		try
		{
			if (s_autoPopBubbles)
			{
				PopBonusBubbles();
				int num = ReadPlayerDnaPoints();
				string text = ((num >= 0) ? (". " + num + " DNA") : "");
				s_core?.Speech?.Speak("Auto-collect bubbles on" + text, SpeechPriority.UI, null, interrupt: true);
			}
			else
			{
				s_core?.Speech?.Speak("Auto-collect bubbles off. Press F1 to pop.", SpeechPriority.UI, null, interrupt: true);
			}
			PIALog.Info("Auto-pop bubbles -> " + s_autoPopBubbles);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static int PopBonusBubbles()
	{
		int num = 0;
		object list = GameRef.Get(GameRef.Static("CInterfaceManager", "instance"), "mpBonuses");
		foreach (object bubble in new List<object>(((list as IEnumerable) ?? new object[0]).Cast<object>()))
		{
			if (!IsAimed(bubble) && TryPopBubble(bubble))
			{
				num++;
			}
		}
		return num;
	}

	private static void AutoCollectBubbles()
	{
		s_autoPopPending = false;
		try
		{
			PopBonusBubbles();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static int ReadPlayerDnaPoints()
	{
		try
		{
			object obj = TryGetLocalPlayerDisease();
			if (obj == null)
			{
				return -1;
			}
			PropertyInfo propertyInfo = obj.GetType().GetProperty("evoPoints", BindingFlags.Instance | BindingFlags.Public) ?? obj.GetType().GetProperty("evo_points", BindingFlags.Instance | BindingFlags.Public);
			return (propertyInfo != null) ? Convert.ToInt32(propertyInfo.GetValue(obj, null)) : (-1);
		}
		catch
		{
			return -1;
		}
	}

	private static bool TryPopBubble(object bubble)
	{
		if (bubble == null || (bubble is UnityEngine.Object unity && unity == null))
		{
			return false;
		}
		// The game takes no click on the map while the mouse rests on a button.
		System.Reflection.FieldInfo hovered = TypeCache.Resolve("UICamera")?.GetField("hoveredObject", BindingFlags.Static | BindingFlags.Public);
		object under = hovered?.GetValue(null);
		try
		{
			bool before = GameRef.Bool(bubble, "mbClicked");
			hovered?.SetValue(null, null);
			GameRef.Call(bubble, "OnMouseDown");
			return (!before && GameRef.Bool(bubble, "mbClicked")) || (IsAimed(bubble) && AbilityTargeting.IsArmed);
		}
		catch (Exception e)
		{
			PIALog.Warn("Bubble: " + (e.InnerException ?? e).Message);
			return false;
		}
		finally
		{
			hovered?.SetValue(null, under);
		}
	}

	public static void OnBonusIconSpawned(MonoBehaviour world, object bonusIcon)
	{
		if (QuietReplay)
		{
			return;
		}
		if (s_core == null || bonusIcon == null)
		{
			return;
		}
		try
		{
			if (s_autoPopBubbles && !IsAimed(bonusIcon))
			{
				if (!s_autoPopPending)
				{
					s_autoPopPending = true;
					RunAfterDelay(0.1f, AutoCollectBubbles);
				}
				return;
			}
			AccessibilityConfig config = s_core.Config;
			if (config != null && !config.AnnounceBubbles)
			{
				return;
			}
			Type type = bonusIcon.GetType();
			int num = 0;
			try
			{
				object obj = type.GetField("id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(bonusIcon);
				if (obj != null)
				{
					num = Convert.ToInt32(obj);
				}
			}
			catch
			{
			}
			if (num != 0)
			{
				lock (s_announcedBubbleIds)
				{
					if (s_announcedBubbleIds.Contains(num))
					{
						return;
					}
					s_announcedBubbleIds.Add(num);
					if (s_announcedBubbleIds.Count > 4096)
					{
						s_announcedBubbleIds.Clear();
					}
				}
			}
			object obj3 = type.GetField("disease", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(bonusIcon);
			object obj4 = TryGetLocalPlayerDisease();
			if (obj4 == null || obj3 == null || obj3 == obj4)
			{
				string text = SafeEnumName(type.GetField("type", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(bonusIcon));
				string text2 = ResolveCountryName(type.GetField("country", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(bonusIcon));
				if (string.IsNullOrEmpty(text2))
				{
					text2 = "an unknown country";
				}
				string text3 = FormatBubblePhrase(text, text2);
				if (text3 != null)
				{
					if (!IsAimed(bonusIcon) && s_popHints < 3)
					{
						s_popHints++;
						text3 += ", press F1 to pop";
					}
					DateTime utcNow = DateTime.UtcNow;
					_ = (utcNow - s_lastBubbleAnnounceAt).TotalMilliseconds;
					s_lastBubbleAnnounceAt = utcNow;
					string coalesceKey = "bubble:" + text2 + ":" + text;
					SpeechPriority priority = ((text == "NUKE") ? SpeechPriority.Critical : SpeechPriority.Gameplay);
					s_core.Output(text3, priority, coalesceKey);
					Notifications.Add(BufferKind.Bubbles, text3);
				}
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static int s_popHints;

	private static string FormatBubblePhrase(string typeName, string country)
	{
		return typeName switch
		{
			"DNA" => "DNA bubble in " + country, 
			"INFECT" => "Infection bubble in " + country, 
			"DEATH" => "Death bubble in " + country, 
			"NEURAX" => "Worm plane ready in " + country + ", press F1 to send it", 
			"NECROA" => "Zombie horde ready in " + country + ", press F1 to send it", 
			"APE_COLONY" => "Ape colony in " + country, 
			"CASTLE" => "Shadow plague castle in " + country, 
			"CRYSTAL" => "Power crystal in " + country, 
			"CURE" => (PlagueIncAccess.Windowless.WindowlessCountryScanner.IsCureGame() ? "Research bubble in " : PlagueIncAccess.Plugin.PopWords.Adjust("Cure bubble in ")) + country, 
			"DEADBUBBLE_FOR_CURE" => "Body recovered for cure research in " + country, 
			"DISEASE_ORIGIN_COUNTRY" => "Origin bubble appeared in " + country, 
			"DOUBLE_INFECTED_DNA" => "Shared DNA bubble in " + country, 
			"MEDICAL_SYSTEMS_OVERWHELMED" => "Hospitals overwhelmed in " + country,
			"NEXUS_FOUND" => "Nexus found in " + country, 
			"NEXUS_DNA" => "Nexus DNA bubble in " + country, 
			"NUKE" => "Nuclear missile ready in " + country + ", press F1 to choose its target", 
			"TUTORIAL" => null, 
			"AIRPORT_CLOSED" => null, 
			"PORT_CLOSED" => null, 
			"BORDER_CLOSED" => null, 
			_ => null, 
		};
	}

	private static object TryGetLocalPlayerDisease()
	{
		try
		{
			Type type = FindType("CGameManager");
			if (type == null)
			{
				return null;
			}
			object obj = type.GetField("game", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			return obj?.GetType().GetMethod("GetMyDisease", BindingFlags.Instance | BindingFlags.Public)?.Invoke(obj, null);
		}
		catch
		{
			return null;
		}
	}

	private static string ResolveCountryName(object country)
	{
		if (country == null)
		{
			return null;
		}
		try
		{
			string text = country.GetType().GetField("name", BindingFlags.Instance | BindingFlags.Public)?.GetValue(country) as string;
			if (string.IsNullOrEmpty(text))
			{
				return null;
			}
			Type type = FindType("CLocalisationManager");
			if (type == null)
			{
				return text;
			}
			string text2 = ResolveLocalisedText(type, text);
			return string.IsNullOrEmpty(text2) ? text : text2;
		}
		catch
		{
			return null;
		}
	}

	private static string SafeEnumName(object enumVal)
	{
		if (enumVal == null)
		{
			return null;
		}
		try
		{
			return enumVal.ToString();
		}
		catch
		{
			return null;
		}
	}

	public static void RefreshActiveBinder()
	{
		if (s_core == null)
		{
			return;
		}
		try
		{
			s_activeBinder?.Refresh();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	public static void OnTabSwitched(MonoBehaviour screen)
	{
		if (s_core == null)
		{
			return;
		}
		try
		{
			s_activeBinder?.Refresh();
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static int ReadIntField(object obj, string name)
	{
		if (obj == null)
		{
			return 0;
		}
		try
		{
			FieldInfo field = obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (field == null)
			{
				return 0;
			}
			return Convert.ToInt32(field.GetValue(obj));
		}
		catch
		{
			return 0;
		}
	}

	private static string ReadStringField(object obj, string name)
	{
		if (obj == null)
		{
			return null;
		}
		try
		{
			return obj.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(obj) as string;
		}
		catch
		{
			return null;
		}
	}

	public static void OnFocusGameItem(MonoBehaviour screen, MonoBehaviour focused)
	{
		if (s_core == null || focused == null)
		{
			return;
		}
		try
		{
			if (s_activeBinder == null || s_activeInstance != screen)
			{
				string text = ReadLabel(focused) ?? focused.GetType().Name;
				string text2 = (ReadBoolField(focused, "locked") ? ", locked" : "");
				s_core.Output(text + text2 + ".", SpeechPriority.UI, "focus-item");
			}
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static string JoinNonEmpty(params string[] parts)
	{
		StringBuilder stringBuilder = new StringBuilder();
		foreach (string value in parts)
		{
			if (!string.IsNullOrEmpty(value))
			{
				if (stringBuilder.Length > 0)
				{
					stringBuilder.Append((".!?".IndexOf(stringBuilder[stringBuilder.Length - 1]) >= 0) ? " " : ". ");
				}
				stringBuilder.Append(value.Trim());
			}
		}
		return stringBuilder.ToString();
	}

	private static string ReadLabel(MonoBehaviour mb)
	{
		try
		{
			Stack<Transform> stack = new Stack<Transform>();
			stack.Push(mb.transform);
			while (stack.Count > 0)
			{
				Transform transform = stack.Pop();
				if (!transform.gameObject.activeInHierarchy)
				{
					continue;
				}
				Component[] components = transform.GetComponents<Component>();
				foreach (Component component in components)
				{
					if (!(component == null) && !(component.GetType().Name != "UILabel"))
					{
						string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
						if (!string.IsNullOrEmpty(text))
						{
							return text.Trim();
						}
					}
				}
				for (int j = 0; j < transform.childCount; j++)
				{
					stack.Push(transform.GetChild(j));
				}
			}
		}
		catch
		{
		}
		return null;
	}

	private static bool ReadBoolField(MonoBehaviour mb, string name)
	{
		try
		{
			FieldInfo field = mb.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (field == null)
			{
				return false;
			}
			return Convert.ToBoolean(field.GetValue(mb));
		}
		catch
		{
			return false;
		}
	}

	public static void Output(string text, bool interrupt = false)
	{
		if (s_core == null)
		{
			return;
		}
		try
		{
			s_core.Output(text, (!interrupt) ? SpeechPriority.UI : SpeechPriority.Critical, null, interrupt);
		}
		catch (Exception e)
		{
			AccessibilityUtils.LogFatalError(e);
		}
	}

	private static string HumanizeScreenName(string name)
	{
		if (string.IsNullOrEmpty(name))
		{
			return name;
		}
		string text = name;
		if (text.StartsWith("C"))
		{
			text = text.Substring(1);
		}
		if (text.EndsWith("SubScreen"))
		{
			text = text.Substring(0, text.Length - "SubScreen".Length);
		}
		else if (text.EndsWith("Screen"))
		{
			text = text.Substring(0, text.Length - "Screen".Length);
		}
		StringBuilder stringBuilder = new StringBuilder(text.Length + 4);
		for (int i = 0; i < text.Length; i++)
		{
			char c = text[i];
			if (i > 0 && char.IsUpper(c) && !char.IsUpper(text[i - 1]))
			{
				stringBuilder.Append(' ');
			}
			stringBuilder.Append(c);
		}
		return stringBuilder.ToString();
	}

	private static string ReadVisibleLabels(Transform root)
	{
		if (root == null)
		{
			return null;
		}
		StringBuilder stringBuilder = new StringBuilder();
		Stack<Transform> stack = new Stack<Transform>();
		stack.Push(root);
		while (stack.Count > 0)
		{
			Transform transform = stack.Pop();
			if (!transform.gameObject.activeInHierarchy)
			{
				continue;
			}
			Component[] components = transform.GetComponents<Component>();
			foreach (Component component in components)
			{
				if (component == null || component.GetType().Name != "UILabel")
				{
					continue;
				}
				try
				{
					string text = component.GetType().GetProperty("text")?.GetValue(component, null) as string;
					if (string.IsNullOrEmpty(text))
					{
						continue;
					}
					text = text.Trim();
					if (text.Length >= 2)
					{
						if (stringBuilder.Length > 0)
						{
							stringBuilder.Append(". ");
						}
						stringBuilder.Append(text);
					}
				}
				catch
				{
				}
			}
			for (int j = 0; j < transform.childCount; j++)
			{
				stack.Push(transform.GetChild(j));
			}
		}
		if (stringBuilder.Length != 0)
		{
			return stringBuilder.ToString();
		}
		return null;
	}
}
